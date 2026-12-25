using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Linq;

namespace DSPCore.NebulaAdapter;

internal static class NebulaProtoIdHandshake
{
    // Nebula 通过 WebSocket Close Reason 发送 "guid;clientVersion;hostVersion"（RFC 6455 上限 123 字节）。
    // 使用 16 位十六进制 SHA-256 前缀确保总长度安全低于 123 字节，同时在 Export/Import 中继续比对完整快照。
    internal const int VersionDigestChars = 16;

    internal static string Version(string coreVersion, ProtoIdSnapshot snapshot)
    {
        string digest = snapshot.Digest.Length > VersionDigestChars
            ? snapshot.Digest.Substring(0, VersionDigestChars)
            : snapshot.Digest;
        var basis = FormattableString.Invariant($"{coreVersion}+ids{ProtoIdSnapshot.ProtocolVersion}.{digest}");
        var syncs = DspCore.Multiplayer.GetModSyncs();
        string prefix;
        int versionBytes = (123 - Encoding.UTF8.GetByteCount(DSPCoreNebulaAdapterPlugin.PluginGuid) - 2) / 2;
        int suffixBytes = syncs.Length == 0 ? 0 : 14;
        if (Encoding.UTF8.GetByteCount(basis) <= versionBytes - suffixBytes)
        {
            prefix = basis;
        }
        else
        {
            // 长版本的前缀仍保留 +ids 标记并绑定核心版本、协议和原型摘要，只把模组摘要留给检查策略。
            using var identity = SHA256.Create();
            var identityHash = identity.ComputeHash(Encoding.UTF8.GetBytes(basis));
            prefix = $"ids{ProtoIdSnapshot.ProtocolVersion}+ids{BitConverter.ToString(identityHash, 0, 6).Replace("-", "")}";
        }
        if (syncs.Length == 0) return prefix;
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Multiplayer.Write(w =>
        {
            w.Write(basis);
            foreach (var mod in syncs) { w.Write(mod.ModGuid); w.Write(mod.Version); }
        }));
        return prefix + ".m" + BitConverter.ToString(hash, 0, 6).Replace("-", "");
    }

    internal static bool Matches(string host, string client, string local)
    {
        if (host == local && client == local) return true;
        // Only a version policy can defer a mod digest mismatch to the full, per-mod validation.
        // Never defer a protocol, core, or proto digest mismatch.
        int marker = local.LastIndexOf(".m", StringComparison.Ordinal);
        if (marker < 0 || local.IndexOf("+ids", StringComparison.Ordinal) < 0 || (host != local && client != local)) return false;
        var other = host == local ? client : host;
        return other != null && other.Length == local.Length && other.StartsWith(local.Substring(0, marker + 2), StringComparison.Ordinal)
            && DspCore.Multiplayer.GetModSyncs().Any(mod => mod.CheckVersion != null);
    }

    internal static void Export(BinaryWriter writer, ProtoIdSnapshot snapshot)
    {
        using var data = new MemoryStream();
        using var block = new BinaryWriter(data);
        snapshot.Write(block);
        writer.Write((int)data.Length);
        writer.Write(data.GetBuffer(), 0, (int)data.Length);
        var syncs = DspCore.Multiplayer.GetModSyncs();
        if (syncs.Length == 0) return;
        var frame = Multiplayer.Write(w =>
        {
            w.Write(syncs.Length);
            foreach (var mod in syncs)
            {
                var bytes = mod.ExportJoinState == null ? Array.Empty<byte>() : Multiplayer.Write(mod.ExportJoinState);
                w.Write(mod.ModGuid);
                w.Write(mod.Version);
                w.Write(bytes.Length);
                w.Write(bytes);
                if (w.BaseStream.Length > ProtoIdSnapshot.MaxBytes) throw new InvalidDataException($"加入数据过大。Join settings too large at {mod.ModGuid}.");
            }
        });
        writer.Write(frame.Length);
        writer.Write(frame);
    }

    internal static void Import(BinaryReader reader, ProtoIdSnapshot local)
    {
        // Nebula 将多个模组的设置串在同一个流中。先切出本模组的数据再解码。
        int size = reader.ReadInt32();
        if (size is < 8 or > ProtoIdSnapshot.MaxBytes) throw new InvalidDataException($"Invalid DSPCore settings length {size}.");
        var bytes = reader.ReadBytes(size);
        if (bytes.Length != size) throw new EndOfStreamException("Incomplete DSPCore settings.");
        using var block = new BinaryReader(new MemoryStream(bytes, false));
        var remote = ProtoIdSnapshot.Read(block);
        if (block.BaseStream.Position != size) throw new InvalidDataException("Trailing bytes in DSPCore settings.");
        var comparison = local.Compare(remote);
        if (!comparison.Matches)
            throw new InvalidDataException($"主机与本机有 {comparison.Differences.Count} 项原型差异。\n" + string.Join("\n", comparison.Differences.Take(32)));
        var syncs = DspCore.Multiplayer.GetModSyncs();
        if (syncs.Length != 0) MultiplayerSessionRegistry.ImportAsClient(() => ImportMods(reader, syncs));
    }

    private static void ImportMods(BinaryReader reader, ModSyncDescriptor[] syncs)
    {
        int size = reader.ReadInt32();
        if (size is < 4 or > ProtoIdSnapshot.MaxBytes) throw new InvalidDataException($"Invalid join frame length {size}.");
        var frame = reader.ReadBytes(size);
        if (frame.Length != size) throw new EndOfStreamException("Incomplete join settings.");
        using var r = new BinaryReader(new MemoryStream(frame, false), new UTF8Encoding(false, true));
        int count = r.ReadInt32();
        if (count <= 0 || count > (size - 4) / 6) throw new InvalidDataException($"Invalid mod count {count}.");
        var epoch = MultiplayerRuntime.JoinEpoch;
        var remaining = syncs.ToDictionary(mod => mod.ModGuid, StringComparer.Ordinal);
        var imports = new List<(ModSyncDescriptor Mod, int Start, int Length)>();
        for (int i = 0; i < count; i++)
        {
            string guid = r.ReadString(), version = r.ReadString();
            if (!remaining.TryGetValue(guid, out var mod))
                throw new InvalidDataException($"本机缺少模组或主机重复声明。Missing or duplicate mod {guid} (host {version}).");
            remaining.Remove(guid);
            int length = r.ReadInt32();
            if (length < 0 || length > size - r.BaseStream.Position) throw new InvalidDataException($"Invalid payload for {guid}.");
            bool accepted;
            try { accepted = mod.CheckVersion?.Invoke(version, mod.Version) ?? version == mod.Version; }
            catch (Exception ex) { throw new InvalidDataException($"版本检查失败。Version check failed for {guid} (host {version}, local {mod.Version}).", ex); }
            if (!accepted) throw new InvalidDataException($"模组版本不匹配。Mod version mismatch for {guid} (主机 host {version}, 本机 local {mod.Version}).");
            imports.Add((mod, (int)r.BaseStream.Position, length));
            r.BaseStream.Position += length;
        }
        if (remaining.Count != 0) throw new InvalidDataException($"主机缺少模组。Missing on host: {string.Join(", ", remaining.Keys)}");
        if (r.BaseStream.Position != size) throw new InvalidDataException("Trailing join settings.");
        if (epoch != MultiplayerRuntime.JoinEpoch) throw new InvalidDataException("Session ended during version checks.");
        imports.Sort((left, right) => StringComparer.Ordinal.Compare(left.Mod.ModGuid, right.Mod.ModGuid));
        var started = new Stack<ModSyncDescriptor>();
        try
        {
            foreach (var entry in imports)
            {
                if (entry.Mod.ImportWhenWorldReady != null || entry.Mod.ImportJoinState == null) continue;
                started.Push(entry.Mod);
                using var slice = new BinaryReader(new MemoryStream(frame, entry.Start, entry.Length, false));
                try
                {
                    entry.Mod.ImportJoinState(slice);
                    if (epoch != MultiplayerRuntime.JoinEpoch) throw new InvalidDataException("Session ended during join import.");
                }
                catch (Exception ex)
                {
                    DspCore.Errors.ReportException(entry.Mod.ModGuid, ex);
                    throw new InvalidDataException($"加入设置导入失败。Join import failed for {entry.Mod.ModGuid}: {ex.Message}", ex);
                }
            }

            // Commit framework state only after every immediate callback succeeds.
            MultiplayerRuntime.CommitJoinStates(epoch, imports, frame);
        }
        catch
        {
            foreach (var mod in started)
            {
                try { mod.OnJoinAborted?.Invoke(); }
                catch (Exception error) { DspCore.Errors.ReportException(mod.ModGuid, error); }
            }
            throw;
        }
    }
}
