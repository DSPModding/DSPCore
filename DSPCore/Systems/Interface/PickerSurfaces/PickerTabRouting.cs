namespace DSPCore;

internal static class PickerTabRouting
{
    // Signal type 1 is the standalone grid and types 4–8 are other vanilla pages.
    internal static int SignalType(int tabSlot) => tabSlot < TabSlot.FirstCustomValue ? tabSlot + 1 : tabSlot + 6;

    internal static int LootPage(int type) => type < 0 ? -type : type + 1;

    internal static int Columns()
    {
        int columns = 14;
        if (LDB.items?.dataArray != null)
            foreach (var item in LDB.items.dataArray) Include(item?.GridIndex ?? 0);
        if (LDB.recipes?.dataArray != null)
            foreach (var recipe in LDB.recipes.dataArray) Include(recipe?.GridIndex ?? 0);
        return columns;

        void Include(int grid)
        {
            if (PickerLayoutPlanner.TryGetCell(grid, out _, out var column) && column < 17 && column >= columns)
                columns = column + 1;
        }
    }

    internal static bool TryResolveRecipeSelection(int gridIndex, int columns, out int page, out int index)
    {
        page = gridIndex / 1000;
        index = -1;
        if (columns < 1 || !PickerLayoutPlanner.TryGetCell(gridIndex, out var row, out var column) || row >= 8 || column >= columns)
        {
            return false;
        }

        index = row * columns + column;
        return true;
    }
}
