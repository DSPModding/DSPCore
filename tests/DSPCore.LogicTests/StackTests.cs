using System;
using System.Linq;
using DSPCore;

namespace DSPCore.LogicTests;

internal static class StackTests
{
    internal static void Run()
    {
        const int itemId = 1001;
        var item = new ItemProto { ID = itemId, StackSize = 100 };
        LDB.items.dataArray = new[] { item, new ItemProto { ID = 1002, StackSize = 50 } };
        StorageComponent.itemStackCount = new int[12000];
        StorageComponent.itemStackCount[itemId] = 100;
        StorageComponent.itemStackCount[1002] = 1000;
        StorageComponent.itemIsFuel = new bool[12000];
        StorageComponent.itemIsAmmo = new bool[12000];
        StorageComponent.itemIsBomb = new bool[12000];
        StorageComponent.itemIsFighter = new bool[12000];
        StorageComponent.itemIsAmmo[itemId] = true;
        var fighter = new ItemProto { StackSize = 50, HeatValue = 1, isBomb = true }.AsStorageFighter();
        fighter.ID = 1002;
        LDB.items.dataArray[1] = fighter;
        new ItemProto { ID = itemId }.AsStorageFighter();
        DspCore.ProtoRegistration.RegisterItem(fighter, "test.storage");
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(50, StorageComponent.itemStackCount[1002]);
        Equal(true, StorageComponent.itemIsFuel[1002] && StorageComponent.itemIsBomb[1002]);
        Equal(true, StorageComponent.itemIsAmmo[itemId]);
        Equal(false, StorageComponent.itemIsFighter[itemId]);
        Equal(true, StorageComponent.itemIsFighter[1002]);
        var box = new StorageComponent { id = 1, size = 1, grids = new[] { new StorageComponent.GRID { itemId = itemId, count = 400, inc = 700, stackSize = 500 } } };
        var inventory = new StorageComponent { isPlayerInventory = true, size = 1, grids = new[] { new StorageComponent.GRID { filter = itemId } } };
        var delivery = new DeliveryPackage { grids = new[] { new DeliveryPackage.GRID { itemId = itemId, count = 600, inc = 800, stackSizeMultiplier = 2 } } };
        GameMain.data = new GameData
        {
            mainPlayer = new Player { package = inventory, deliveryPackage = delivery },
            factories = new[] { new PlanetFactory { factoryStorage = new FactoryStorage { storageCursor = 2, storagePool = new[] { null!, box } } } },
            factoryCount = 1
        };

        // A save made with larger stacks is loaded after the last stack modifier was removed.
        Stacks.Refresh();
        Equal(100, box.grids[0].stackSize);
        CheckContents();
        Equal(false, StackRuntime.CanSort(box));
        box.grids[0].count = 80;
        box.grids[0].inc = 140;
        Equal(true, StackRuntime.CanSort(box));
        Equal(true, StackRuntime.TryRestoreOverflow(box, itemId, 320, 0, 560));
        CheckContents();
        var priorNotifications = box.Notifications;

        OptionRuntime.BindForTests();
        StackRuntime.Initialize();
        var enabled = true;
        DspCore.Stacks.Register("flat", "mod.a", StackScope.All, StackModifierKind.FlatAdd, 10, itemId);
        DspCore.Stacks.Register("bonus", "mod.b", StackScope.All, StackModifierKind.AddBonus, .5, itemId, item.Type);
        DspCore.Stacks.Register("bonus", "mod.a", StackScope.All, StackModifierKind.AddBonus, .25, predicate: proto => proto.ID == itemId);
        DspCore.Stacks.Register("factor", "mod.a", StackScope.PlayerInventory, StackModifierKind.Multiply, 2, itemId);
        DspCore.Stacks.Register("factor", "mod.b", StackScope.PlayerInventory, StackModifierKind.Multiply, 1.5, itemId, isEnabled: () => enabled);
        DspCore.Stacks.Register("delivery", "mod.a", StackScope.DeliveryPackage, StackModifierKind.FlatAdd, 90, itemId);
        StorageComponent.itemStackCount = (int[])StorageComponent.itemStackCount.Clone();
        StorageComponent.itemIsFighter = new bool[12000];
        StackRuntime.OnLoadStatic();
        Equal(true, StorageComponent.itemIsFighter[1002]);
        StorageComponent.itemIsFighter[1002] = false;
        StackRuntime.OnLoadStatic();
        Equal(false, StorageComponent.itemIsFighter[1002]);
        Equal(578, StackRuntime.GetPlayerStackCounts()[itemId]);
        Stacks.Refresh();
        Equal(578, inventory.grids[0].stackSize);
        Equal(193, box.grids[0].stackSize);
        Equal(350, delivery.grids[0].stackSize);
        Equal(100, StorageComponent.itemStackCount[itemId]);
        Equal(100, StackRuntime.GetStackCountsForStorage(new StorageComponent { type = EStorageType.Fuel })[itemId]);
        Equal(50, StackRuntime.GetPlayerStackCounts()[1002]);
        CheckContents();
        Equal(priorNotifications + 1, box.Notifications);
        Equal(false, StackRuntime.CanSort(box));
        Equal(0, StackRuntime.FreeSpace(box.grids[0].stackSize, box.grids[0].count));
        StackRuntime.GetStackCountsForStorage(inventory);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) StackRuntime.GetStackCountsForStorage(inventory);
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocated);
        StackRuntime.SetStorageCount(ref box.grids[0], box.grids[0].stackSize);
        StackRuntime.SetDeliveryCount(ref delivery.grids[0], delivery.grids[0].stackSize);
        void CheckContents()
        {
            Equal(400, box.grids[0].count);
            Equal(700, box.grids[0].inc);
            Equal(600, delivery.grids[0].count);
            Equal(800, delivery.grids[0].inc);
            Equal(100, StorageComponent.itemStackCount[itemId]);
            Equal(inventory.grids[0].stackSize, StackRuntime.GetStackCountsForStorage(inventory)[itemId]);
            Equal(box.grids[0].stackSize, StackRuntime.GetStackCountsForStorage(box)[itemId]);
        }
        CheckContents();
        OptionRuntime.SetString("Simulation", "StackAggregationPolicy", "MaxOnly");
        Equal(330, inventory.grids[0].stackSize);
        Equal(165, box.grids[0].stackSize);
        CheckContents();
        OptionRuntime.SetString("Simulation", "StackAggregationPolicy", "Multiplicative");
        Equal(619, inventory.grids[0].stackSize);
        Equal(206, box.grids[0].stackSize);
        enabled = false;
        Stacks.Refresh();
        Equal(413, inventory.grids[0].stackSize);
        CheckContents();
        Equal(true, DspCore.Stacks.Describe().Any(line => line.Contains("mod.b/factor") && line.Contains("disabled")));

        DspCore.Stacks.Register("huge", "mod.a", StackScope.All, StackModifierKind.Multiply, double.MaxValue);
        Stacks.Refresh();
        Equal(100_000_000, inventory.grids[0].stackSize);
        Equal(50_000_000, delivery.grids[0].stackSize);
        Equal(true, StackRuntime.CanSort(box));
        CheckContents();
        Equal(int.MaxValue, StackRuntime.SumCapacity(int.MaxValue, 1));
        DspCore.Stacks.Register("huge", "mod.a", StackScope.All, StackModifierKind.Multiply, 0);
        Stacks.Refresh();
        Equal(1, box.grids[0].stackSize);
        CheckContents();
        Equal(false, StackRuntime.CanSort(box));
        box.grids[0].count = 0;
        box.grids[0].inc = 0;
        Equal(true, StackRuntime.TryRestoreOverflow(box, itemId, 400, 0, 700));
        Equal(1, box.grids[0].stackSize);
        Equal(400, box.grids[0].count);
        Equal(700, box.grids[0].inc);
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new InvalidOperationException($"Stack test expected {expected}, got {actual}.");
    }
}
