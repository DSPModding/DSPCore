using System;

namespace DSPCore;

internal static class StackCapacityScenarioExample
{
    internal static void Register(ModContext mod, Func<bool> hasInventoryResearch)
    {
        const int ironIngotId = 1101;
        mod.StackModifier("inventory-research", StackScope.PlayerInventory, StackModifierKind.AddBonus, 1.0,
            itemId: ironIngotId, isEnabled: hasInventoryResearch);
        mod.StackModifier("delivery-capacity", StackScope.DeliveryPackage, StackModifierKind.Multiply, 1.5,
            itemId: ironIngotId);
    }

    internal static void RefreshAfterResearch() => Stacks.Refresh();
}
