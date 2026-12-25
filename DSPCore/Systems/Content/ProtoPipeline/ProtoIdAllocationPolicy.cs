using System;
using System.Text;

namespace DSPCore;

internal interface IProtoIdAssignmentPolicy
{
    int Assign(ProtoKind kind, string owner, string key, int count, Func<int, bool> available);
}

internal sealed class ProtoIdAllocationPolicy : IProtoIdAssignmentPolicy
{
    internal const int MaxEncodedSignalId = 59999;

    internal static int Maximum(ProtoKind kind) => kind switch
    {
        ProtoKind.Model => ModelProto.MAX_ARRAY_SIZE - 1,
        ProtoKind.Signal => 999,
        ProtoKind.Vein => VeinRegistry.MaxVeinId,
        ProtoKind.Item or ProtoKind.Recipe or ProtoKind.Tech or ProtoKind.Tutorial => 11999,
        _ => 0
    };

    // 原版使用 500 + signType 生成警报，其他内置信号由 LDB 占用表排除。
    internal static bool Reserved(ProtoKind kind, int id) =>
        kind == ProtoKind.Item && id < 1000 ||
        kind == ProtoKind.Vein && id < VeinRegistry.VanillaVeinTypeCount ||
        kind == ProtoKind.Signal &&
        (id is >= 500 and <= 519 or 402 or >= 701 and <= 704 or 801 or 802);

    public int Assign(ProtoKind kind, string owner, string key, int count, Func<int, bool> available)
    {
        if (kind == ProtoKind.Vein)
        {
            for (int slot = VeinRegistry.VanillaVeinTypeCount; slot <= VeinRegistry.MaxVeinId; slot++)
                if (available(slot)) return slot;
            throw new InvalidOperationException($"No free vein slot for {owner}:{key}.");
        }
        ulong hash = Hash(kind, owner, key);
        int Probe(int min, int max)
        {
            int size = max - min + 1;
            int first = (int)(hash % (ulong)size);
            for (int i = 0; i < size; i++)
            {
                int id = min + (first + i) % size;
                if (available(id)) return id;
            }
            return 0;
        }

        int id = kind switch
        {
            ProtoKind.Model => count <= 500 ? Probe(1000, 1500 - count) : 0,
            ProtoKind.Recipe => Probe(9000, 9999),
            ProtoKind.Signal => Probe(1, 999),
            _ => Probe(9000, 11999)
        };
        if (id == 0 && kind == ProtoKind.Model)
        {
            if (count <= 548) id = Probe(1500, 2048 - count);
            if (id == 0 && count > 1 && count <= 1048) id = Probe(Math.Max(1000, 1501 - count), Math.Min(1499, 2048 - count));
        }
        if (id == 0 && kind == ProtoKind.Recipe) id = Probe(10000, 11999);
        if (id == 0) throw new InvalidOperationException($"No free {kind} range of {count} slots for {owner}:{key}.");
        return id;
    }

    internal static ulong Hash(ProtoKind kind, string owner, string key)
    {
        ulong hash = 14695981039346656037UL;
        void Add(byte value) => hash = unchecked((hash ^ value) * 1099511628211UL);
        Add((byte)kind);
        foreach (string text in new[] { owner, key })
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            for (int shift = 0; shift < 32; shift += 8) Add((byte)(bytes.Length >> shift));
            foreach (byte value in bytes) Add(value);
        }
        return hash;
    }
}
