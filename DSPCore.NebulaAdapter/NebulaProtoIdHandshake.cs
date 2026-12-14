using System;
using System.IO;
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
        return FormattableString.Invariant($"{coreVersion}+ids{ProtoIdSnapshot.ProtocolVersion}.{digest}");
    }

    internal static bool Matches(string host, string client, string local) =>
        string.Equals(host, local, StringComparison.Ordinal) && string.Equals(client, local, StringComparison.Ordinal);

    internal static void Export(BinaryWriter writer, ProtoIdSnapshot snapshot)
    {
        using var data = new MemoryStream();
        using var block = new BinaryWriter(data);
        snapshot.Write(block);
        writer.Write((int)data.Length);
        writer.Write(data.GetBuffer(), 0, (int)data.Length);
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
    }
}
