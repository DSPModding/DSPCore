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
            new PickerLayoutEntry<string>(GridIndexes.From(15, 1, 15), 1, "col15"),
            new PickerLayoutEntry<string>(GridIndexes.From(15, 1, 16), 2, "col16"),
            new PickerLayoutEntry<string>(GridIndexes.From(15, 2, 17), 3, "col17"),
            new PickerLayoutEntry<string>(GridIndexes.From(15, 2, 17), 4, "duplicate")
        };
        var layout = PickerLayoutPlanner.Plan(entries, 14, 8);
        Equal(17, layout.Metrics.Columns, "dynamic picker columns reach 17");
        Equal(8, layout.Metrics.Rows, "dynamic picker rows");
        Equal(17 * 8, layout.Metrics.Capacity, "dynamic capacity covers 15..17 columns");
        Equal(14, layout.Entries[0].Slot, "column 15 slot under 17 columns");
        Equal(15, layout.Entries[1].Slot, "column 16 slot under 17 columns");
        Equal(33, layout.Entries[2].Slot, "column 17 slot on row 2 under 17 columns");
        Equal(34, layout.Entries[3].Slot, "duplicate advances under 17 columns");
        True(PickerLayoutPlanner.TryGetCell(GridIndexes.From(15, 2, 17), out var row, out var column), "grid cell 17 parsed");
        Equal(1, row, "row zero-based");
        Equal(16, column, "column zero-based at 17");
    }
}
