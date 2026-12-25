namespace DSPCore;

internal static class PickerTabRouting
{
    // Signal type 1 is the standalone grid and types 4–8 are other vanilla pages.
    internal static int SignalType(int tabSlot) => tabSlot < TabSlot.FirstCustomValue ? tabSlot + 1 : tabSlot + 6;

    internal static int LootPage(int type) => type < 0 ? -type : type + 1;

    internal const int MaxColumns = 99;
    internal const int MaxRows = 9;

    internal static bool ValidSignalIndex(int id, int length) => id is > 0 and < 60000 && id < length;

    internal static int Columns() => MeasureGrid().Columns;

    internal static PickerGridMetrics MeasureGrid()
    {
        int rows = 8;
        int columns = 14;
        if (LDB.items?.dataArray != null)
            foreach (var item in LDB.items.dataArray) Include(item?.GridIndex ?? 0);
        if (LDB.recipes?.dataArray != null)
            foreach (var recipe in LDB.recipes.dataArray) Include(recipe?.GridIndex ?? 0);
        return new PickerGridMetrics(columns, rows);

        void Include(int grid)
        {
            if (!PickerLayoutPlanner.TryGetCell(grid, out var row, out var column)) return;
            if (column >= columns) columns = column + 1;
            if (row >= rows) rows = row + 1;
        }
    }

    internal static bool TryResolveRecipeSelection(int gridIndex, int columns, out int page, out int index) =>
        TryResolveRecipeSelection(gridIndex, columns, MeasureGrid().Rows, out page, out index);

    internal static bool TryResolveRecipeSelection(int gridIndex, int columns, int rows, out int page, out int index)
    {
        page = gridIndex / 1000;
        index = -1;
        if (columns is < 1 or > MaxColumns || rows is < 1 or > MaxRows || !PickerLayoutPlanner.TryGetCell(gridIndex, out var row, out var column) || row >= rows || column >= columns)
        {
            return false;
        }

        index = row * columns + column;
        return true;
    }
}
