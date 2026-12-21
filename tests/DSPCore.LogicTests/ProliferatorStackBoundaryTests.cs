using System;
using System.Linq;
using DSPCore;

namespace DSPCore.LogicTests;

internal static class ProliferatorStackBoundaryTests
{
    internal static void Run()
    {
        DspCore.ResetForTests();
        try
        {
            ProliferatorValidationDescribeAndHalfStep();
            StackRestoresDisabledAndRemovedContainers();
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }

    private static void ProliferatorValidationDescribeAndHalfStep()
    {
        DspCore.ResetForTests();
        OptionRuntime.BindForTests();
        ProliferatorRuntime.Initialize();
        DspCore.Proliferators.Policy = ProliferatorAggregationPolicy.Multiplicative;
        var enabled = true;
        DspCore.Proliferators.Register("half-step", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, -.1, 1, isEnabled: () => enabled);
        DspCore.Proliferators.Register("floor", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, -1, 2);
        DspCore.Proliferators.Register("zero-scale", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.Multiply, 0, 3);
        DspCore.Proliferators.Register("half-up", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, .05, 4);
        DspCore.Proliferators.Register("neg-base", "mod.a", ProliferatorMetric.SpeedUp, ProliferatorModifierKind.SetLevelBase, .5, 2);

        var pending = DspCore.Proliferators.Describe();
        True(pending.Any(line => line.Contains("Proliferator aggregation: Multiplicative")), "pending describe includes policy");
        True(pending.Any(line => line.Contains("mod.a/half-step") && line.Contains("pending refresh")), "pending describe lists unrefreshed modifier");

        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Proliferators.Register("neg-base", "mod.a", ProliferatorMetric.SpeedUp, ProliferatorModifierKind.SetLevelBase, -.001, 2),
            "negative SetLevelBase is rejected before replacing");
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Proliferators.Register("reject-bonus", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, -1.0001, 5),
            "AddBonus below -1 is rejected");
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Proliferators.Register("reject-scale", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.Multiply, -.0001, 5),
            "negative Multiply is rejected");
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Proliferators.Register("reject-nan", "mod.a", ProliferatorMetric.PowerUsage, ProliferatorModifierKind.AddBonus, double.NaN, 5),
            "NaN is rejected");
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Proliferators.Register("reject-inf", "mod.a", ProliferatorMetric.PowerUsage, ProliferatorModifierKind.Multiply, double.PositiveInfinity, 5),
            "Infinity is rejected");
        True(!DspCore.Proliferators.Describe().Any(line => line.Contains("reject-")), "failed declarations are not listed");

        Proliferators.Refresh();
        Equal(41, Cargo.incFastDivisionNumerator[1], "multiplicative negative bonus snaps half step upward");
        Equal(25, Cargo.incTable[1], "half step persists as 1/40 table step");
        Equal(.025, Cargo.incTableMilli[1], "milli matches quantized table");
        Equal(40, Cargo.incFastDivisionNumerator[0], "negative bonus floor clamps at zero");
        Equal(0, Cargo.incTable[0], "clamped negative bonus has no product step");
        Equal(40, Cargo.incFastDivisionNumerator[2], "AddBonus -1 reaches zero extra product");
        Equal(0, Cargo.incTable[2], "AddBonus -1 produces no extra product table value");
        Equal(40, Cargo.incFastDivisionNumerator[3], "Multiply 0 zeroes extra product");
        Equal(53, Cargo.incFastDivisionNumerator[4], "positive half step rounds away from zero");
        Equal(325, Cargo.incTable[4], "positive half step keeps 25 per step");
        Equal(500, Cargo.accTable[2], "rejected negative base leaves existing speed base");
        Equal(.5, Cargo.accTableMilli[2], "speed milli follows integer table");
        True(DspCore.Proliferators.Describe().Any(line => line.Contains("mod.a/half-step") && line.Contains("enabled")), "refreshed describe reports enabled state");
        for (var i = 0; i < 11; i++)
        {
            Equal((Cargo.incFastDivisionNumerator[i] - 40) * 25, Cargo.incTable[i], "extra product numerator and table agree");
            Equal(Cargo.incTable[i] / 1000.0, Cargo.incTableMilli[i], "extra product milli agrees");
            Equal(Cargo.accTable[i] / 1000.0, Cargo.accTableMilli[i], "speed milli agrees");
            Equal(1 + Cargo.powerTable[i] / 1000.0, Cargo.powerTableRatio[i], "power ratio agrees");
        }

        enabled = false;
        Proliferators.Refresh();
        Equal(125, Cargo.incTable[1], "disabling just the negative modifier restores its baseline");
        Equal(325, Cargo.incTable[4], "other levels stay on the multiplicative policy");
        DspCore.Proliferators.Policy = ProliferatorAggregationPolicy.Additive;
        Proliferators.Refresh();
        Equal(45, Cargo.incFastDivisionNumerator[1], "disabled modifier restores baseline numerator");
        Equal(125, Cargo.incTable[1], "disabled modifier restores baseline table");
        Equal(52, Cargo.incFastDivisionNumerator[4], "additive policy adds percentage points before quantization");
        Equal(300, Cargo.incTable[4], "additive policy skips multiplicative compounding");
        True(DspCore.Proliferators.Describe().Any(line => line.Contains("mod.a/half-step") && line.Contains("disabled")), "refreshed describe reports disabled state");
        Equal(false, DspCore.Proliferators.Describe().Any(line => line.Contains("overrides")), "no stale conflict remains");
    }

    private static void StackRestoresDisabledAndRemovedContainers()
    {
        const int itemId = 1001;
        const int filteredId = 1002;
        DspCore.ResetForTests();
        OptionRuntime.BindForTests();
        StackRuntime.Initialize();
        LDB.items.dataArray = new[]
        {
            new ItemProto { ID = itemId, StackSize = 100 },
            new ItemProto { ID = filteredId, StackSize = 50 }
        };
        StorageComponent.itemStackCount = new int[12000];
        StorageComponent.itemStackCount[itemId] = 100;
        StorageComponent.itemStackCount[filteredId] = 50;
        var inventory = new StorageComponent
        {
            isPlayerInventory = true,
            size = 2,
            grids = new[]
            {
                new StorageComponent.GRID { itemId = itemId, count = 150, stackSize = 800, inc = 333 },
                new StorageComponent.GRID { itemId = 0, filter = filteredId, count = 0, stackSize = 900, inc = 0 }
            }
        };
        var box = new StorageComponent
        {
            id = 1,
            type = EStorageType.Default,
            size = 1,
            grids = new[] { new StorageComponent.GRID { itemId = itemId, count = 450, stackSize = 1000, inc = 700 } }
        };
        var fuel = new StorageComponent
        {
            id = 2,
            type = EStorageType.Fuel,
            size = 1,
            grids = new[] { new StorageComponent.GRID { itemId = itemId, count = 450, stackSize = 1000, inc = 700 } }
        };
        var delivery = new DeliveryPackage
        {
            grids = new[]
            {
                new DeliveryPackage.GRID { itemId = itemId, count = 600, stackSize = 350, stackSizeMultiplier = 2, inc = 800 },
                new DeliveryPackage.GRID { itemId = 0, count = 0, stackSize = 999, stackSizeMultiplier = 2, inc = 0 }
            }
        };
        GameMain.data = new GameData
        {
            mainPlayer = new Player { package = inventory, deliveryPackage = delivery },
            factories = new[]
            {
                new PlanetFactory
                {
                    factoryStorage = new FactoryStorage
                    {
                        storageCursor = 3,
                        storagePool = new[] { null!, box, fuel }
                    }
                }
            },
            factoryCount = 1
        };

        // No declarations after a restart: stale capacities in managed containers return to baseline.
        StackRuntime.Refresh();
        Equal(100, inventory.grids[0].stackSize, "inventory restores baseline without declarations");
        Equal(150, inventory.grids[0].count, "inventory keeps item count on restore");
        Equal(333, inventory.grids[0].inc, "inventory keeps proliferation points on restore");
        Equal(50, inventory.grids[1].stackSize, "empty filtered slot restores baseline");
        Equal(100, box.grids[0].stackSize, "box restores baseline without declarations");
        Equal(450, box.grids[0].count, "box keeps item count on restore");
        Equal(700, box.grids[0].inc, "box keeps proliferation points on restore");
        Equal(100, delivery.grids[0].stackSize, "delivery restores baseline without declarations");
        Equal(600, delivery.grids[0].count, "delivery keeps count on restore");
        Equal(800, delivery.grids[0].inc, "delivery keeps proliferation points on restore");
        Equal(999, delivery.grids[1].stackSize, "empty delivery slot is not rewritten");
        Equal(1000, fuel.grids[0].stackSize, "third-party storage type keeps its capacity");
        Equal(450, fuel.grids[0].count, "third-party storage type keeps count");
        Equal(700, fuel.grids[0].inc, "third-party storage type keeps proliferation points");
        StorageComponent.itemStackCount[filteredId] = 75;
        inventory.grids[1].stackSize = 900;
        StackRuntime.Refresh();
        Equal(75, inventory.grids[1].stackSize, "no-declaration restore reads current baseline table");
        StorageComponent.itemStackCount[filteredId] = 50;
        StackRuntime.Refresh();
        Equal(50, inventory.grids[1].stackSize, "no-declaration restore follows changed baseline");

        var enabled = true;
        DspCore.Stacks.Register("all", "mod.a", StackScope.All, StackModifierKind.FlatAdd, 100, itemId: itemId, isEnabled: () => enabled);
        bool playerEnabled = true;
        DspCore.Stacks.Register("player", "mod.b", StackScope.PlayerInventory, StackModifierKind.Multiply, 2, itemId: itemId, isEnabled: () => playerEnabled);
        True(DspCore.Stacks.Describe().Any(line => line.Contains("mod.a/all") && line.Contains("pending refresh")), "stack pending state is listed before refresh");
        StackRuntime.Refresh();
        Equal(400, inventory.grids[0].stackSize, "player modifiers apply");
        Equal(200, box.grids[0].stackSize, "storage modifiers apply");
        Equal(200, delivery.grids[0].stackSize, "delivery modifiers apply");
        void CheckStock()
        {
            Equal((150, 333), ((int)inventory.grids[0].count, (int)inventory.grids[0].inc), "inventory items and points survive policy changes");
            Equal((450, 700), ((int)box.grids[0].count, (int)box.grids[0].inc), "warehouse items and points survive policy changes");
            Equal((600, 800), ((int)delivery.grids[0].count, (int)delivery.grids[0].inc), "delivery items and points survive policy changes");
        }
        CheckStock();
        enabled = false;
        StackRuntime.Refresh();
        Equal(200, inventory.grids[0].stackSize, "player multiplier continues from the vanilla baseline after the other owner disables");
        Equal(100, box.grids[0].stackSize, "inventory-only modifier cannot keep old box capacity alive");
        Equal(100, delivery.grids[0].stackSize, "delivery capacity follows the removed global modifier");
        Equal(50, StackRuntime.FreeSpace(inventory.grids[0].stackSize, inventory.grids[0].count), "only genuinely free slots can be filled");
        CheckStock();
        playerEnabled = false;
        StackRuntime.Refresh();
        Equal(0, StackRuntime.FreeSpace(inventory.grids[0].stackSize, inventory.grids[0].count), "overflow has no usable free space");
        Equal(100, inventory.grids[0].stackSize, "all disabled restores inventory baseline");
        Equal(50, inventory.grids[1].stackSize, "all disabled keeps base table item capacity");
        Equal(100, box.grids[0].stackSize, "all disabled restores box baseline");
        Equal(100, delivery.grids[0].stackSize, "all disabled restores delivery baseline");
        CheckStock();
        Equal(1000, fuel.grids[0].stackSize, "disabled restore leaves third-party storage alone");
        True(DspCore.Stacks.Describe().Any(line => line.Contains("mod.a/all") && line.Contains("disabled")), "stack disabled state is described");

        box.grids[0].stackSize = 999;
        StackRuntime.SynchronizeStorage(box);
        Equal(100, box.grids[0].stackSize, "direct storage synchronization restores stale capacity");
        Equal(450, box.grids[0].count, "direct storage synchronization keeps count");
        Equal(700, box.grids[0].inc, "direct storage synchronization keeps points");
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!Equals(expected, actual)) throw new InvalidOperationException($"{message}: expected {expected}, got {actual}.");
    }

    private static void True(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Throws<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }

        throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}.");
    }
}
