using System;

namespace DSPCore;

internal static class StackCapacityScenarioExample
{
    internal static void Register(ModContext mod, Func<bool> hasInventoryResearch)
    {
        const int ironIngotId = 1101;
        mod.RegisterStackModifier("inventory-research", StackScope.PlayerInventory, (StackModifierKind.AddBonus, 1.0), options =>
        {
            options.ItemId = ironIngotId;
            options.IsEnabled = hasInventoryResearch;
        });
        mod.RegisterStackModifier("delivery-capacity", StackScope.DeliveryPackage, (StackModifierKind.Multiply, 1.5),
            options => options.ItemId = ironIngotId);
    }

    internal static void RefreshAfterResearch(ModContext mod) => mod.RefreshStacks();
}
