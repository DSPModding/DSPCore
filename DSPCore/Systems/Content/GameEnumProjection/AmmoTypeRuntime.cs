using System.Collections.Generic;

namespace DSPCore;

internal static class AmmoTypeRuntime
{
    private static readonly Dictionary<int, AmmoTypeDescriptor> ItemToAmmoType = new();

    public static void Apply()
    {
        ItemToAmmoType.Clear();
        foreach (var descriptor in DspCore.GameEnums.GetAmmoTypes())
        {
            DspCore.GameEnums.GetOrAssignAmmoTypeRuntimeId(descriptor.Id);
            if (descriptor.ItemIds == null)
            {
                continue;
            }

            var ammoValue = (EAmmoType)(descriptor.CustomEnumValue ?? GameEnums.CustomAmmoTypeValue);
            foreach (var itemId in descriptor.ItemIds)
            {
                var item = LDB.items.Select(itemId);
                if (item == null)
                {
                    DspCore.Logger?.LogWarning($"Ammo type {descriptor.Id} references missing item {itemId}.");
                    continue;
                }

                item.AmmoType = ammoValue;
                ItemToAmmoType[itemId] = descriptor;
            }
        }
    }

    public static bool TryGetAmmoType(int itemId, out AmmoTypeDescriptor descriptor)
    {
        return ItemToAmmoType.TryGetValue(itemId, out descriptor!);
    }
}
