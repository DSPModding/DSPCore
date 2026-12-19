using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

internal static class RemapCollections
{
    internal static void Values(int[]? ids, Func<int, int> map)
    {
        if (ids == null) return;
        for (int i = 0; i < ids.Length; i++) ids[i] = map(ids[i]);
    }

    internal static HashSet<int> Set(HashSet<int> values, Func<int, int> map)
    {
        var result = new HashSet<int>();
        foreach (int value in values)
            if (!result.Add(map(value))) throw new InvalidDataException($"Conflicting set entry {value}.");
        return result;
    }

    internal static Dictionary<TKey, TValue> Keys<TKey, TValue>(Dictionary<TKey, TValue> values, Func<TKey, TKey> map) where TKey : notnull
    {
        var result = new Dictionary<TKey, TValue>(values.Count, values.Comparer);
        foreach (var pair in values) result.Add(map(pair.Key), pair.Value);
        return result;
    }

    internal static T[] Indexed<T>(T[] source, int capacity, Func<int, int> map)
    {
        var result = new T[Math.Max(capacity, source.Length)];
        var empty = EqualityComparer<T>.Default;
        for (int i = 0; i < source.Length; i++)
        {
            if (empty.Equals(source[i], default!)) continue;
            int target = map(i);
            if ((uint)target >= (uint)result.Length || !empty.Equals(result[target], default!))
                throw new InvalidDataException($"Invalid or conflicting statistical slot {i} → {target}.");
            result[target] = source[i];
        }
        return result;
    }

    internal static long DropKey(long key, ProtoIdRemapTable map) =>
        (key & ~0xffffffffL) | (uint)map.MapItem(unchecked((int)key));

    internal static (HashSet<int> Keys, Dictionary<int, T> Values) Features<T>(HashSet<int> keys,
        Dictionary<int, T> values, ProtoIdRemapTable map)
    {
        var sources = new HashSet<int>(keys);
        sources.UnionWith(values.Keys);
        var moves = new Dictionary<int, int>();
        var incoming = new Dictionary<int, int>();
        var blocked = new Queue<int>();
        foreach (int source in sources)
        {
            int target = Feature(source, map);
            if (target == source) blocked.Enqueue(source);
            else if (incoming.TryGetValue(target, out int previous))
            {
                blocked.Enqueue(previous);
                blocked.Enqueue(source);
            }
            else incoming.Add(target, source);
            moves.Add(source, target);
        }

        // A retained key also blocks the move into that slot, all the way up the chain.
        while (blocked.Count > 0)
        {
            int key = blocked.Dequeue();
            moves[key] = key;
            if (incoming.TryGetValue(key, out int predecessor))
            {
                incoming.Remove(key);
                blocked.Enqueue(predecessor);
            }
        }
        int Resolve(int key) => moves[key];
        return (Set(keys, Resolve), Keys(values, Resolve));
    }

    internal static int Feature(int key, ProtoIdRemapTable map)
    {
        // GameHistoryData.MarkItemBuilt 直接以裸 itemId 记录已建造建筑。仅转换存档快照中受管的物品编号。
        if (key is > 0 and < 12000 && map.Saved.Find(ProtoKind.Item, key) != null)
            return map.MapItem(key);
        // 2150000..2151999 同时可表示手搓配方和采集物品。来源或目标有歧义时保留原计数键。
        if (key is >= 2150000 and < 2152000 && map.Saved.Find(ProtoKind.Recipe, key - 2140000) != null)
            return Ambiguous(key);
        if (key is > 2140000 and < 2150000)
        {
            int recipe = map.MapRecipe(key - 2140000);
            return recipe >= 10000 ? Ambiguous(key) : 2140000 + recipe;
        }
        int offset = key switch
        {
            > 1600000 and < 1612000 => 1600000,
            > 2100000 and < 2112000 => 2100000,
            > 2150000 and < 2162000 => 2150000,
            > 2200000 and < 2212000 => 2200000,
            > 2250000 and < 2262000 => 2250000,
            _ => 0
        };
        if (offset == 0) return key;
        int item = map.MapItem(key - offset);
        if (offset == 2150000 && item < 2000 && map.Current.Find(ProtoKind.Recipe, 10000 + item) != null)
            return Ambiguous(key);
        return offset + item;
    }

    private static int Ambiguous(int key)
    {
        DspCore.Diagnostics.Warn("DSPCore", "proto.stableId.ambiguousFeature", "手搓与采集统计编号重叠，保留原键。", key.ToString());
        return key;
    }
}
