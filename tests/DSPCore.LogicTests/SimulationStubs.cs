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
    public int id;
    public int size;
    public bool isPlayerInventory;
    public EStorageType type;
    public GRID[] grids = Array.Empty<GRID>();
    public int Notifications;

    public void ResetOptimizationFlags() { }
    public void NotifyStorageChange() => Notifications++;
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
