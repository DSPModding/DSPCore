using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DSPCore;

/// <summary>记录一个生效的原型身份与连续编号段。Records an active identity and its contiguous ID range.</summary>
internal sealed record ProtoIdEntry
{
    internal ProtoIdEntry(ProtoKind Kind, string OwnerModGuid, string StableKey, int RuntimeId, int Count = 1, string Binding = "")
    {
        this.Kind = Kind;
        this.OwnerModGuid = OwnerModGuid;
        this.StableKey = StableKey;
        this.RuntimeId = RuntimeId;
        this.Count = Count;
        this.Binding = Binding;
    }

    /// <summary>原型类别。Gets the proto kind.</summary>
    public ProtoKind Kind { get; internal init; }

    /// <summary>所属模组的 GUID。Gets the owning mod GUID.</summary>
    public string OwnerModGuid { get; internal init; }

    /// <summary>模组内的稳定键。Gets the local stable key.</summary>
    public string StableKey { get; internal init; }

    /// <summary>当前编号段的首个编号。Gets the first runtime ID in the range.</summary>
    public int RuntimeId { get; internal init; }

    /// <summary>连续编号数量。Gets the length of the ID range.</summary>
    public int Count { get; internal init; }

    /// <summary>与身份绑定的资源路径。Gets the resource path bound to this identity.</summary>
    public string Binding { get; internal init; }

    internal (ProtoKind, string, string) Identity => (Kind, OwnerModGuid, StableKey);
}

/// <summary>提供按身份排序的只读原型快照。Provides an immutable snapshot sorted by identity.</summary>
internal sealed class ProtoIdSnapshot
{
    /// <summary>快照二进制协议版本。Identifies the binary snapshot protocol.</summary>
    public const int ProtocolVersion = 1;
    internal const int MaxBytes = 16 * 1024 * 1024;
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private readonly Dictionary<(ProtoKind, int), ProtoIdEntry> byId = new();
    private readonly Dictionary<(ProtoKind, string, string), ProtoIdEntry> byKey = new();

    /// <summary>获取生效的主身份列表。Gets the active canonical identities.</summary>
    public IReadOnlyList<ProtoIdEntry> Entries { get; }

    /// <summary>获取规范二进制内容的 SHA-256 摘要。Gets the SHA-256 digest of the canonical binary payload.</summary>
    public string Digest { get; }

    /// <summary>验证身份唯一性、编号范围和重叠后生成快照。Builds a snapshot after validating identities, ranges and overlap.</summary>
    public ProtoIdSnapshot(IEnumerable<ProtoIdEntry> entries)
    {
        if (entries == null) throw new ArgumentNullException(nameof(entries));
        var ordered = entries.ToArray();
        if (ordered.Any(e => e == null)) throw new InvalidDataException("Proto snapshot cannot contain null identities.");
        Entries = Array.AsReadOnly(ordered.OrderBy(e => e.Kind).ThenBy(e => e.OwnerModGuid, StringComparer.Ordinal)
            .ThenBy(e => e.StableKey, StringComparer.Ordinal).ToArray());
        foreach (var e in Entries)
        {
            CheckName(e.OwnerModGuid);
            CheckName(e.StableKey);
            if (e.Kind == ProtoKind.Vein && e.RuntimeId < VeinRegistry.VanillaVeinTypeCount)
                throw new InvalidDataException($"Invalid custom vein ID {e.RuntimeId}.");
            if (e.Binding == null || e.Count < 1 || (e.Kind != ProtoKind.Model && e.Count != 1) || e.RuntimeId <= 0 ||
                e.RuntimeId > ProtoIdAllocationPolicy.Maximum(e.Kind) - e.Count + 1 || byKey.ContainsKey(e.Identity))
                throw new InvalidDataException($"Invalid or duplicate {e.Kind} identity {e.OwnerModGuid}:{e.StableKey} at {e.RuntimeId}.");
            byKey.Add(e.Identity, e);
            for (int i = 0; i < e.Count; i++)
            {
                var slot = (e.Kind, e.RuntimeId + i);
                if (byId.ContainsKey(slot)) throw new InvalidDataException($"Overlapping {slot} in proto snapshot.");
                byId.Add(slot, e);
            }
        }
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data, Utf8, true);
        Write(writer);
        if (data.Length > MaxBytes) throw new InvalidDataException("Proto snapshot exceeds 16 MiB.");
        using var sha = SHA256.Create();
        Digest = BitConverter.ToString(sha.ComputeHash(data.GetBuffer(), 0, (int)data.Length)).Replace("-", "");
    }

    internal static void CheckBinding(string binding)
    {
        if (binding == null || Utf8.GetByteCount(binding) > 1024)
            throw new InvalidDataException("Expected a proto binding of at most 1024 UTF-8 bytes.");
    }

    internal static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.IndexOfAny(new[] { '\t', '\r', '\n', '\0' }) >= 0 || Utf8.GetByteCount(name) > 1024)
            throw new InvalidDataException("Expected a nonempty proto name of at most 1024 UTF-8 bytes without tabs or line breaks.");
    }

    internal ProtoIdEntry? Find(ProtoKind kind, int id) => byId.TryGetValue((kind, id), out var entry) ? entry : null;
    internal ProtoIdEntry? Find((ProtoKind, string, string) key) => byKey.TryGetValue(key, out var entry) ? entry : null;

    /// <summary>写出规范的快照数据。Writes the canonical snapshot payload.</summary>
    public void Write(BinaryWriter writer)
    {
        if (writer == null) throw new ArgumentNullException(nameof(writer));
        void Text(string value)
        {
            var bytes = Utf8.GetBytes(value);
            if (bytes.Length > 1024) throw new InvalidDataException("Proto snapshot string too long.");
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }
        writer.Write(ProtocolVersion);
        writer.Write(Entries.Count);
        foreach (var e in Entries)
        {
            writer.Write((byte)e.Kind);
            writer.Write(e.RuntimeId);
            writer.Write(e.Count);
            Text(e.OwnerModGuid);
            Text(e.StableKey);
            Text(e.Binding);
        }
    }

    /// <summary>读取并验证一个快照。Reads and validates one snapshot.</summary>
    internal static ProtoIdSnapshot Read(BinaryReader reader)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        int remaining = MaxBytes - 8;
        string Text()
        {
            int size = reader.ReadUInt16();
            remaining -= 2 + size;
            if (size > 1024 || remaining < 0) throw new InvalidDataException("Invalid snapshot size.");
            var bytes = reader.ReadBytes(size);
            if (bytes.Length != size) throw new EndOfStreamException();
            return Utf8.GetString(bytes);
        }
        if (reader.ReadInt32() != ProtocolVersion) throw new InvalidDataException("Unsupported proto snapshot protocol.");
        int count = reader.ReadInt32();
        const int maxEntries = 51042 + VeinRegistry.MaxVeinId - VeinRegistry.VanillaVeinTypeCount + 1;
        if (count < 0 || count > maxEntries) throw new InvalidDataException("Invalid proto count.");
        var entries = new ProtoIdEntry[count];
        for (int i = 0; i < count; i++)
        {
            remaining -= 9;
            var kind = (ProtoKind)reader.ReadByte();
            int id = reader.ReadInt32();
            int length = reader.ReadInt32();
            entries[i] = new ProtoIdEntry(kind, Text(), Text(), id, length, Text());
        }
        return new ProtoIdSnapshot(entries);
    }

    /// <summary>逐项比较本地和远端身份。Compares local and remote identities entry by entry.</summary>
    public ProtoIdComparison Compare(ProtoIdSnapshot remote) =>
        remote == null ? throw new ArgumentNullException(nameof(remote)) : new(this, remote);
}

/// <summary>列出身份缺失、编号和绑定差异。Lists missing identities, ID differences and binding changes.</summary>
internal sealed class ProtoIdComparison
{
    /// <summary>双方是否完全一致。Indicates whether both snapshots match exactly.</summary>
    public bool Matches => Differences.Count == 0;
    /// <summary>获取按主身份生成的差异说明。Gets differences grouped by canonical identity.</summary>
    public IReadOnlyList<string> Differences { get; }

    internal ProtoIdComparison(ProtoIdSnapshot local, ProtoIdSnapshot remote)
    {
        var differences = new List<string>();
        foreach (var entry in local.Entries.Concat(remote.Entries.Where(e => local.Find(e.Identity) == null)))
        {
            var left = local.Find(entry.Identity);
            var right = remote.Find(entry.Identity);
            if (left == right) continue;
            static string Format(ProtoIdEntry? e) => e == null ? "缺失" : $"{e.RuntimeId} × {e.Count} {e.Binding}".TrimEnd();
            differences.Add($"{entry.Kind} {entry.OwnerModGuid}:{entry.StableKey} 本地 {Format(left)}，远端 {Format(right)}");
        }
        Differences = differences.AsReadOnly();
    }
}
