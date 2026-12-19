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

    private readonly List<int> itemIds = new List<int>(MaxCount);
    private readonly List<uint> colors = new List<uint>(MaxCount);
    private readonly Dictionary<int, int> indexByItemId = new Dictionary<int, int>(MaxCount);
    private readonly Dictionary<int, List<KeyValuePair<int, int>>> equivalents = new Dictionary<int, List<KeyValuePair<int, int>>>();
    private int version = 1;

    internal MatrixRegistry()
    {
        Reset();
    }

    internal int Version => version;

    internal int Count => itemIds.Count;

    internal bool HasCustom => itemIds.Count > VanillaCount;

    internal void Reset()
    {
        itemIds.Clear();
        colors.Clear();
        indexByItemId.Clear();
        equivalents.Clear();
        for (int i = 0; i < VanillaItemIds.Length; i++)
        {
            itemIds.Add(VanillaItemIds[i]);
            colors.Add(0xFFFFFFFFu);
            indexByItemId[VanillaItemIds[i]] = i;
        }
        version++;
    }

    internal int[] ItemIdsCopy() => itemIds.ToArray();

    internal int GetItemId(int index) => index >= 0 && index < itemIds.Count ? itemIds[index] : 0;

    internal uint GetColorRgba(int index) => index >= 0 && index < colors.Count ? colors[index] : 0xFFFFFFFFu;

    internal bool TryGetIndex(int itemId, out int index) => indexByItemId.TryGetValue(itemId, out index);

    internal bool IsCustomMatrix(int itemId) => indexByItemId.TryGetValue(itemId, out int index) && index >= VanillaCount;

    internal MatrixRegistration Register(string ownerModGuid, int itemId, uint colorRgba)
    {
        if (itemId <= 0 || itemId >= 12000)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Matrix item id must be in 1..11999.");
        }

        if (indexByItemId.TryGetValue(itemId, out int existing))
        {
            return new MatrixRegistration(this, ownerModGuid, itemId, existing, colors[existing]);
        }

        if (itemIds.Count >= MaxCount)
        {
            throw new InvalidOperationException($"Matrix count cannot exceed {MaxCount}.");
        }

        int index = itemIds.Count;
        itemIds.Add(itemId);
        colors.Add(colorRgba);
        indexByItemId[itemId] = index;
        version++;
        return new MatrixRegistration(this, ownerModGuid, itemId, index, colorRgba);
    }

    internal void SetMetadataEquivalent(int itemId, int baseItemId, int ratio)
    {
        if (!indexByItemId.TryGetValue(itemId, out int index) || index < VanillaCount)
        {
            throw new InvalidOperationException("Only registered custom matrices can declare metadata equivalents.");
        }

        if (!indexByItemId.ContainsKey(baseItemId))
        {
            throw new ArgumentException($"Base item {baseItemId} is not a registered matrix.", nameof(baseItemId));
        }

        if (ratio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "Ratio must be positive.");
        }

        if (!equivalents.TryGetValue(itemId, out List<KeyValuePair<int, int>>? list))
        {
            list = new List<KeyValuePair<int, int>>(2);
            equivalents[itemId] = list;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Key != baseItemId) continue;
            list[i] = new KeyValuePair<int, int>(baseItemId, ratio);
            version++;
            return;
        }

        list.Add(new KeyValuePair<int, int>(baseItemId, ratio));
        version++;
    }

    internal bool TryGetMetadataEquivalents(int itemId, out int[] baseItemIds, out int[] ratios)
    {
        if (equivalents.TryGetValue(itemId, out List<KeyValuePair<int, int>>? list) && list.Count > 0)
        {
            baseItemIds = new int[list.Count];
            ratios = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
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
        if (indexByItemId.Count > VanillaCount && indexByItemId.TryGetValue(itemId, out int index)) return index;
        return itemId - baseItemId;
    }

    internal int ShaderDelta(int itemId, int baseItemId)
    {
        if (indexByItemId.Count > VanillaCount && indexByItemId.TryGetValue(itemId, out int index)) return index >= 5 ? 5 : index;
        return itemId - baseItemId;
    }

    internal int NormalizeInsertItemId(int itemId)
    {
        if (indexByItemId.Count > VanillaCount && indexByItemId.TryGetValue(itemId, out int index)) return VanillaItemIds[0] + index;
        // A sparse slot must never admit an unregistered item such as 6007.
        return HasCustom ? 0 : itemId;
    }

    internal int EffectCubeIndex(int itemId, int baseItemId, int cubeSlotCount)
    {
        if (indexByItemId.Count > VanillaCount && indexByItemId.TryGetValue(itemId, out int index))
        {
            if (index < cubeSlotCount) return index;
            if (equivalents.TryGetValue(itemId, out List<KeyValuePair<int, int>>? list))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (indexByItemId.TryGetValue(list[i].Key, out int baseIndex) && baseIndex < cubeSlotCount) return baseIndex;
                }
            }
            return 0;
        }
        return itemId - baseItemId;
    }

    internal bool TryBuildPropertyOverrideItems(int[]? techItems, int[]? itemPoints, long hashNeeded, out int[] ids, out int[] counts)
    {
        ids = Array.Empty<int>();
        counts = Array.Empty<int>();
        int length = techItems == null ? 0 : techItems.Length;
        bool hasCustom = false;
        for (int i = 0; i < length; i++)
        {
            if (indexByItemId.TryGetValue(techItems![i], out int index) && index >= VanillaCount)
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
            if (indexByItemId.TryGetValue(item, out int index) && index >= VanillaCount
                && equivalents.TryGetValue(item, out List<KeyValuePair<int, int>>? list) && list.Count > 0)
            {
                for (int k = 0; k < list.Count; k++) Accumulate(idList, countList, list[k].Key, (long)amount * list[k].Value);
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
