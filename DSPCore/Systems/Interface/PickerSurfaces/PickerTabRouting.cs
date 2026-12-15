namespace DSPCore;

internal static class PickerTabRouting
{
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
}
