using System.Collections.Generic;

namespace DSPCore;

internal static class ItemTypeRuntime
{
    private static readonly Dictionary<int, ItemTypeDescriptor> ItemToType = new();

    private static readonly Dictionary<ItemProto, EItemType> OriginalTypes = new();

    public static void Apply()
    {
        foreach (var pair in OriginalTypes)
            if (ItemToType.TryGetValue(pair.Key.ID, out var prior) &&
                (int)pair.Key.Type == (prior.CustomEnumValue ?? GameEnums.CustomItemTypeValue)) pair.Key.Type = pair.Value;
        OriginalTypes.Clear();
        ItemToType.Clear();
        foreach (var descriptor in DspCore.GameEnums.GetItemTypes())
        {
            DspCore.GameEnums.GetOrAssignItemTypeRuntimeId(descriptor.Id);
            if (descriptor.ItemIds == null)
            {
                continue;
            }

            var itemType = (EItemType)(descriptor.CustomEnumValue ?? GameEnums.CustomItemTypeValue);
            foreach (var itemId in descriptor.ItemIds)
            {
                var item = itemId is > 0 and < 12000 ? LDB.items.Select(itemId) : null;
                if (item == null)
                {
                    DspCore.Logger?.LogWarning($"Item type {descriptor.Id} references missing item {itemId}.");
                    continue;
                }

                if (!OriginalTypes.ContainsKey(item)) OriginalTypes.Add(item, item.Type);
                item.Type = itemType;
                ItemToType[itemId] = descriptor;
            }
        }
    }

    public static bool TryGetItemType(int itemId, out ItemTypeDescriptor descriptor)
    {
        if (ItemToType.TryGetValue(itemId, out descriptor!) && LDB.items?.Select(itemId) is { } item &&
            OriginalTypes.ContainsKey(item) && (int)item.Type == (descriptor.CustomEnumValue ?? GameEnums.CustomItemTypeValue)) return true;
        if (itemId is > 0 and < 12000 && LDB.items?.Select(itemId) is { } direct &&
            (int)direct.Type != GameEnums.CustomItemTypeValue &&
            DspCore.GameEnums.TryGetItemTypeByValue((int)direct.Type, out descriptor!)) return true;
        descriptor = null!;
        return false;
    }
}
