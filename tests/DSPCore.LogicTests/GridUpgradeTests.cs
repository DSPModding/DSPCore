using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void GridUpgradeTests()
    {
        Equal(1, PickerTabRouting.LootPage(0), "pick page 1");
        Equal(2, PickerTabRouting.LootPage(1), "pick page 2");
        Equal(3, PickerTabRouting.LootPage(-3), "negative custom tab");
        Equal(14, PickerTabRouting.Columns(), "vanilla minimum");
        LDB.items.dataArray = [new ItemProto { GridIndex = 1115 }];
        Equal(15, PickerTabRouting.Columns(), "wide item");
        LDB.recipes.dataArray = [new RecipeProto { GridIndex = 3217 }];
        Equal(17, PickerTabRouting.Columns(), "custom recipe page");
        var entries = new[]
        {
            new PickerLayoutEntry<string>(TabSlot.GridIndex(15, 1, 15), 1, "col15"),
            new PickerLayoutEntry<string>(TabSlot.GridIndex(15, 1, 16), 2, "col16"),
            new PickerLayoutEntry<string>(TabSlot.GridIndex(15, 2, 17), 3, "col17"),
            new PickerLayoutEntry<string>(TabSlot.GridIndex(15, 2, 17), 4, "duplicate")
        };
        var layout = PickerLayoutPlanner.Plan(entries, 14, 8);
        Equal(17, layout.Metrics.Columns, "dynamic picker columns reach 17");
        Equal(8, layout.Metrics.Rows, "dynamic picker rows");
        Equal(17 * 8, layout.Metrics.Capacity, "dynamic capacity covers 15..17 columns");
        int[] nativeCells = [15115, 15116, 15217];
        int[] slots = [14, 15, 33];
        for (int i = 0; i < nativeCells.Length; i++)
        {
            True(PickerTabRouting.TryResolveRecipeSelection(nativeCells[i], PickerTabRouting.Columns(), out var page, out var slot), "select displayed recipe");
            Equal(15, page, "two-digit custom page survives selection");
            Equal(slots[i], slot, "row stride follows the widest page");
            Equal(slot, layout.Entries[i].Slot, "selection focuses the drawn cell");
        }
        foreach (int invalid in new[] { 3100, 3017, 3218 })
            False(PickerTabRouting.TryResolveRecipeSelection(invalid, 17, out _, out _), "invalid cell cannot alias adjacent row");
        Equal(34, layout.Entries[3].Slot, "duplicate advances under 17 columns");
        True(PickerLayoutPlanner.TryGetCell(TabSlot.GridIndex(15, 2, 17), out var row, out var column), "grid cell 17 parsed");
        Equal(1, row, "row zero-based");
        Equal(16, column, "column zero-based at 17");
        True(PickerTabRouting.TryResolveRecipeSelection(1115, 15, out var widePage, out var wideSlot), "wide page 1 recipe resolves");
        Equal(1, widePage, "wide recipe page 1");
        Equal(14, wideSlot, "column 15 slot under 15 columns");
        True(PickerTabRouting.TryResolveRecipeSelection(3217, 17, out var customPage, out var customSlot), "wide custom recipe resolves");
        Equal(3, customPage, "wide custom recipe page");
        Equal(33, customSlot, "column 17 row 2 slot under 17 columns");
        True(!PickerTabRouting.TryResolveRecipeSelection(3217, 14, out _, out _), "column 17 rejected under 14 columns");
        True(PickerTabRouting.TryResolveRecipeSelection(2111, 14, out var vanillaPage, out var vanillaSlot), "vanilla page 2 recipe resolves");
        Equal(2, vanillaPage, "vanilla recipe page 2");
        Equal(10, vanillaSlot, "vanilla page 2 slot");
        True(!PickerTabRouting.TryResolveRecipeSelection(1915, 17, out _, out _), "ninth row rejected");
        True(!PickerTabRouting.TryResolveRecipeSelection(0, 17, out _, out _), "invalid grid rejected");
    }
}
