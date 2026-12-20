using System;

public enum EStorageType { Default, Filtered, Fuel, Ammo, Bomb, Fighter, DeliveryFiltered }

public sealed class StorageComponent
{
    public struct GRID
    {
        public int itemId;
        public int filter;
        public int count;
        public int stackSize;
        public int inc;
    }

    public static int[] itemStackCount = null!;
    public static bool[] itemIsFuel = null!, itemIsAmmo = null!, itemIsBomb = null!, itemIsFighter = null!;
    public int id;
    public int size;
    public bool isPlayerInventory;
    public EStorageType type;
    public GRID[] grids = Array.Empty<GRID>();
    public int Notifications;

    public void ResetOptimizationFlags() { }
    public void NotifyStorageChange() => Notifications++;

    public int GetItemCount(int itemId)
    {
        int total = 0;
        for (int i = 0; i < Math.Min(size, grids.Length); i++)
        {
            if (grids[i].itemId == itemId) total += grids[i].count;
        }
        return total;
    }

    public int AddItemStacked(int itemId, int count, int inc, out int remainInc)
    {
        remainInc = inc;
        int remaining = count;
        int stack = itemStackCount != null && itemId < itemStackCount.Length ? itemStackCount[itemId] : 100;
        for (int i = 0; i < Math.Min(size, grids.Length) && remaining > 0; i++)
        {
            ref var g = ref grids[i];
            if (g.itemId != itemId && (g.itemId != 0 || (g.filter != 0 && g.filter != itemId))) continue;
            int cap = g.stackSize > 0 ? g.stackSize : stack > 0 ? stack : 100;
            int add = Math.Min(remaining, cap - g.count);
            if (add <= 0) continue;
            g.itemId = itemId;
            g.stackSize = cap;
            g.count += add;
            g.inc += DSPCore.RecipeSlotRuntime.SplitInc(ref remaining, ref remainInc, add);
        }
        return count - remaining;
    }

    public void TakeTailItems(ref int itemId, ref int count, out int inc)
    {
        int remaining = count;
        int taken = 0;
        int takenInc = 0;
        for (int i = Math.Min(size, grids.Length) - 1; i >= 0 && remaining > 0; i--)
        {
            if (grids[i].itemId != itemId || grids[i].count <= 0) continue;
            int take = Math.Min(remaining, grids[i].count);
            int deltaInc = grids[i].count > 0 ? (int)((long)grids[i].inc * take / grids[i].count) : 0;
            grids[i].count -= take;
            grids[i].inc -= deltaInc;
            if (grids[i].count == 0) { grids[i].itemId = 0; grids[i].inc = 0; }
            taken += take;
            takenInc += deltaInc;
            remaining -= take;
        }
        count = taken;
        inc = takenInc;
    }
}

public sealed class DeliveryPackage
{
    public struct GRID
    {
        public int itemId;
        public int count;
        public int stackSize;
        public int stackSizeMultiplier;
        public int inc;
    }

    public GRID[] grids = Array.Empty<GRID>();
    public bool unlocked;
    public int AddItem(int itemId, int count, int inc, out int remainInc)
    {
        remainInc = inc;
        for (int i = 0; i < grids.Length; i++)
        {
            ref var grid = ref grids[i];
            if (grid.itemId != itemId || grid.count >= grid.stackSize) continue;
            int add = Math.Min(count, grid.stackSize - grid.count);
            grid.inc += DSPCore.RecipeSlotRuntime.SplitInc(ref count, ref remainInc, add);
            grid.count += add;
            return add;
        }
        return 0;
    }
}

public sealed class FactoryStorage
{
    public StorageComponent[] storagePool = Array.Empty<StorageComponent>();
    public int storageCursor;
}

public sealed class Player
{
    public DSPCore.VectorLF3 uPosition;
    public StorageComponent? package;
    public DeliveryPackage? deliveryPackage;
    public long sandCount;

    public void NotifyPackageAddItem(int itemId, int count, int inc) { }
    public void NotifyDeliveryPackageAddItem(int itemId, int count, int inc) { }
    public int TryAddItemToPackage(int itemId, int count, int inc, bool throwTrash)
    {
        if (itemId == 1099) { sandCount += count; return 0; }
        return package?.AddItemStacked(itemId, count, inc, out _) ?? 0;
    }
}

public struct Cargo
{
    public const int incFastDivisionDenominator = 40;
    public static int[] incTable = null!;
    public static double[] incTableMilli = null!;
    public static int[] incFastDivisionNumerator = null!;
    public static int[] accTable = null!;
    public static double[] accTableMilli = null!;
    public static int[] powerTable = null!;
    public static double[] powerTableRatio = null!;

    static Cargo() => Reset();

    public static void Reset()
    {
        incTable = new[] { 0, 125, 200, 225, 250, 275, 300, 325, 350, 375, 400 };
        incTableMilli = new[] { 0, .125, .2, .225, .25, .275, .3, .325, .35, .375, .4 };
        incFastDivisionNumerator = new[] { 40, 45, 48, 49, 50, 51, 52, 53, 54, 55, 56 };
        accTable = new[] { 0, 250, 500, 750, 1000, 1250, 1500, 1750, 2000, 2250, 2500 };
        accTableMilli = new[] { 0, .25, .5, .75, 1, 1.25, 1.5, 1.75, 2, 2.25, 2.5 };
        powerTable = new[] { 0, 300, 700, 1100, 1500, 1900, 2300, 2700, 3100, 3500, 3900 };
        powerTableRatio = new[] { 1, 1.3, 1.7, 2.1, 2.5, 2.9, 3.3, 3.7, 4.1, 4.5, 4.9 };
    }
}
