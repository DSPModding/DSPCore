using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 研究矩阵槽位与元数据等价关系的纯逻辑注册表。
/// Pure-logic registry for research matrix slots and metadata equivalence.
/// </summary>
internal sealed class MatrixRegistry
{
    internal const int VanillaCount = 6;
    internal const int MaxCount = 12;

    internal static readonly int[] VanillaItemIds = { 6001, 6002, 6003, 6004, 6005, 6006 };

    private sealed class State
    {
        internal readonly int[] ItemIds;
        internal readonly uint[] Colors;
        internal readonly Dictionary<int, int> IndexByItemId;
        internal readonly Dictionary<int, KeyValuePair<int, int>[]> Equivalents;
        internal readonly int Version;

        internal State(int[] itemIds, uint[] colors, Dictionary<int, int> indexByItemId,
            Dictionary<int, KeyValuePair<int, int>[]> equivalents, int version)
        {
            ItemIds = itemIds;
            Colors = colors;
            IndexByItemId = indexByItemId;
            Equivalents = equivalents;
            Version = version;
        }
    }

    private readonly object syncRoot = new object();
    private volatile State state;
    private readonly float?[] shaderStates = new float?[MaxCount];

    internal void SetShaderState(int index, int itemId, float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
        lock (syncRoot)
        {
            if (index < VanillaCount || GetItemId(index) != itemId) throw new InvalidOperationException("Expected an active custom matrix.");
            if (shaderStates[index] == value) return;
            if (shaderStates[index].HasValue) throw new InvalidOperationException($"Shader state already declared for matrix {itemId}.");
            shaderStates[index] = value;
            State current = state;
            state = new State(current.ItemIds, current.Colors, current.IndexByItemId, current.Equivalents, current.Version + 1);
        }
    }

    internal void ApplyShaderStates(float[] table, int count)
    {
        lock (syncRoot)
            for (int i = VanillaCount; i < count; i++) table[i + 1] = shaderStates[i] ?? table[VanillaCount];
    }

    internal MatrixRegistry()
    {
        state = CreateVanillaState(1);
    }

    private static State CreateVanillaState(int version)
    {
        var itemIds = new int[VanillaItemIds.Length];
        var colors = new uint[VanillaItemIds.Length];
        var indexByItemId = new Dictionary<int, int>(VanillaItemIds.Length);
        for (int i = 0; i < VanillaItemIds.Length; i++)
        {
            itemIds[i] = VanillaItemIds[i];
            colors[i] = 0xFFFFFFFFu;
            indexByItemId[VanillaItemIds[i]] = i;
        }
        return new State(itemIds, colors, indexByItemId, new Dictionary<int, KeyValuePair<int, int>[]>(), version);
    }

    internal int Version => state.Version;

    internal int Count => state.ItemIds.Length;

    internal bool HasCustom => state.ItemIds.Length > VanillaCount;

    internal void Reset()
    {
        lock (syncRoot)
        {
            Array.Clear(shaderStates, 0, shaderStates.Length);
            state = CreateVanillaState(state.Version + 1);
        }
    }

    internal int[] ItemIdsCopy() => (int[])state.ItemIds.Clone();

    internal int GetItemId(int index)
    {
        int[] itemIds = state.ItemIds;
        return index >= 0 && index < itemIds.Length ? itemIds[index] : 0;
    }

    internal uint GetColorRgba(int index)
    {
        State current = state;
        return index >= 0 && index < current.Colors.Length ? current.Colors[index] : 0xFFFFFFFFu;
    }

    internal bool TryGetIndex(int itemId, out int index) => state.IndexByItemId.TryGetValue(itemId, out index);

    internal bool IsCustomMatrix(int itemId) => state.IndexByItemId.TryGetValue(itemId, out int index) && index >= VanillaCount;

    internal MatrixRegistration Register(string ownerModGuid, int itemId, uint colorRgba)
    {
        if (itemId <= 0 || itemId >= 12000)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Matrix item id must be in 1..11999.");
        }

        lock (syncRoot)
        {
            State current = state;
            if (current.IndexByItemId.TryGetValue(itemId, out int existing))
            {
                uint existingColor = current.Colors[existing];
                if (existingColor != colorRgba)
                {
                    throw new InvalidOperationException($"Matrix item {itemId} is already registered with a different color.");
                }
                return new MatrixRegistration(this, ownerModGuid, itemId, existing, existingColor);
            }

            if (current.ItemIds.Length >= MaxCount)
            {
                throw new InvalidOperationException($"Matrix count cannot exceed {MaxCount}.");
            }

            int index = current.ItemIds.Length;
            var itemIds = new int[index + 1];
            var colors = new uint[index + 1];
            Array.Copy(current.ItemIds, itemIds, index);
            Array.Copy(current.Colors, colors, index);
            itemIds[index] = itemId;
            colors[index] = colorRgba;

            var indexByItemId = new Dictionary<int, int>(current.IndexByItemId);
            indexByItemId[itemId] = index;
            state = new State(itemIds, colors, indexByItemId, current.Equivalents, current.Version + 1);
            return new MatrixRegistration(this, ownerModGuid, itemId, index, colorRgba);
        }
    }

    internal void SetMetadataEquivalent(int itemId, int baseItemId, int ratio)
    {
        lock (syncRoot)
        {
            State current = state;
            if (!current.IndexByItemId.TryGetValue(itemId, out int index) || index < VanillaCount)
            {
                throw new InvalidOperationException("Only registered custom matrices can declare metadata equivalents.");
            }

            if (!current.IndexByItemId.TryGetValue(baseItemId, out int baseIndex) || baseIndex >= VanillaCount)
            {
                throw new ArgumentException($"Base item {baseItemId} must be a registered vanilla matrix.", nameof(baseItemId));
            }

            if (ratio <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "Ratio must be positive.");
            }

            KeyValuePair<int, int>[] list = current.Equivalents.TryGetValue(itemId, out KeyValuePair<int, int>[]? existing)
                ? existing
                : Array.Empty<KeyValuePair<int, int>>();
            int found = -1;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].Key != baseItemId) continue;
                found = i;
                break;
            }

            KeyValuePair<int, int>[] nextList;
            if (found >= 0)
            {
                nextList = (KeyValuePair<int, int>[])list.Clone();
                nextList[found] = new KeyValuePair<int, int>(baseItemId, ratio);
            }
            else
            {
                nextList = new KeyValuePair<int, int>[list.Length + 1];
                Array.Copy(list, nextList, list.Length);
                nextList[list.Length] = new KeyValuePair<int, int>(baseItemId, ratio);
            }

            var equivalents = new Dictionary<int, KeyValuePair<int, int>[]>(current.Equivalents);
            equivalents[itemId] = nextList;
            state = new State(current.ItemIds, current.Colors, current.IndexByItemId, equivalents, current.Version + 1);
        }
    }

    internal bool TryGetMetadataEquivalents(int itemId, out int[] baseItemIds, out int[] ratios)
    {
        State current = state;
        if (current.Equivalents.TryGetValue(itemId, out KeyValuePair<int, int>[]? list) && list.Length > 0)
        {
            baseItemIds = new int[list.Length];
            ratios = new int[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                baseItemIds[i] = list[i].Key;
                ratios[i] = list[i].Value;
            }
            return true;
        }

        baseItemIds = Array.Empty<int>();
        ratios = Array.Empty<int>();
        return false;
    }

    internal int IndexOrDelta(int itemId, int baseItemId)
    {
        State current = state;
        if (current.ItemIds.Length > VanillaCount && current.IndexByItemId.TryGetValue(itemId, out int index)) return index;
        return itemId - baseItemId;
    }

    internal int ShaderDelta(int itemId, int baseItemId)
    {
        State current = state;
        if (current.ItemIds.Length > VanillaCount && current.IndexByItemId.TryGetValue(itemId, out int index)) return index >= 5 ? 5 : index;
        return itemId - baseItemId;
    }

    internal int NormalizeInsertItemId(int itemId)
    {
        State current = state;
        if (current.ItemIds.Length > VanillaCount && current.IndexByItemId.TryGetValue(itemId, out int index)) return VanillaItemIds[0] + index;
        // A sparse slot must never admit an unregistered item such as 6007.
        return current.ItemIds.Length > VanillaCount ? 0 : itemId;
    }

    internal int EffectCubeIndex(int itemId, int baseItemId, int cubeSlotCount)
    {
        State current = state;
        if (current.ItemIds.Length > VanillaCount && current.IndexByItemId.TryGetValue(itemId, out int index))
        {
            if (index < cubeSlotCount) return index;
            if (current.Equivalents.TryGetValue(itemId, out KeyValuePair<int, int>[]? list))
            {
                for (int i = 0; i < list.Length; i++)
                {
                    if (current.IndexByItemId.TryGetValue(list[i].Key, out int baseIndex) && baseIndex < cubeSlotCount) return baseIndex;
                }
            }
            return 0;
        }
        return itemId - baseItemId;
    }

    internal bool TryBuildPropertyOverrideItems(int[]? techItems, int[]? itemPoints, long hashNeeded, out int[] ids, out int[] counts)
    {
        State current = state;
        ids = Array.Empty<int>();
        counts = Array.Empty<int>();
        int length = techItems == null ? 0 : techItems.Length;
        bool hasCustom = false;
        for (int i = 0; i < length; i++)
        {
            if (current.IndexByItemId.TryGetValue(techItems![i], out int index) && index >= VanillaCount)
            {
                hasCustom = true;
                break;
            }
        }

        if (!hasCustom) return false;

        var idList = new List<int>(length + 4);
        var countList = new List<int>(length + 4);
        for (int i = 0; i < length; i++)
        {
            int item = techItems![i];
            int points = itemPoints != null && i < itemPoints.Length ? itemPoints[i] : 0;
            // IDCNT stores an Int32. Bound the hash before multiplying even for very high tech levels.
            int amount = points <= 0 || hashNeeded <= 0 ? 0 : hashNeeded > int.MaxValue * 3600L / points
                ? int.MaxValue : (int)(hashNeeded * points / 3600);
            if (current.IndexByItemId.TryGetValue(item, out int index) && index >= VanillaCount
                && current.Equivalents.TryGetValue(item, out KeyValuePair<int, int>[]? list) && list.Length > 0)
            {
                for (int k = 0; k < list.Length; k++) Accumulate(idList, countList, list[k].Key, (long)amount * list[k].Value);
                continue;
            }
            Accumulate(idList, countList, item, amount);
        }

        ids = idList.ToArray();
        counts = countList.ToArray();
        return true;
    }

    private static void Accumulate(List<int> ids, List<int> counts, int itemId, long amount)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (ids[i] != itemId) continue;
            counts[i] = (int)Math.Min(int.MaxValue, counts[i] + amount);
            return;
        }
        ids.Add(itemId);
        counts.Add((int)Math.Min(int.MaxValue, amount));
    }
}
