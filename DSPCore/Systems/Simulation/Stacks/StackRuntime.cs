using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class StackRuntime
{
    private static readonly HashSet<ItemProto> Fighters = new();
    private static int[]? vanillaStackCounts;

    internal static void RegisterFighter(ItemProto item) => Fighters.Add(item);

    internal static void RefreshItemTables()
    {
        var items = LDB.items;
        var stacks = StorageComponent.itemStackCount;
        if (items == null || stacks == null) return;
        // LoadStatic may already have run before Data. Update only the entries actually owned by this pipeline.
        foreach (var entry in DspCore.ProtoRegistration.GetAll())
        {
            if (entry.Proto is not ItemProto item || item.ID is <= 0 or >= 12000 || !ReferenceEquals(items.Select(item.ID), item)) continue;
            int id = item.ID;
            if (id < stacks.Length && item.StackSize > 0) stacks[id] = item.StackSize;
            if (StorageComponent.itemIsFuel is { } fuel && id < fuel.Length) fuel[id] = item.HeatValue > 0;
            if (StorageComponent.itemIsAmmo is { } ammo && id < ammo.Length) ammo[id] = item.isAmmo;
            if (StorageComponent.itemIsBomb is { } bombs && id < bombs.Length) bombs[id] = item.isBomb;
            if (StorageComponent.itemIsFighter is { } fighters && id < fighters.Length) fighters[id] = item.isFighter;
        }
        ApplyFighters();
    }

    private static void ApplyFighters()
    {
        var flags = StorageComponent.itemIsFighter;
        if (flags == null || LDB.items == null) return;
        foreach (var item in Fighters)
        {
            int id = item.ID;
            if (id is > 0 and < 12000 && id < flags.Length && ReferenceEquals(LDB.items.Select(id), item)) flags[id] = true;
        }
    }
    private static volatile StackTables? tables;

    internal static void Initialize()
    {
        const string title = "dspcore.simulation.stack-policy";
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(title, "zh-CN", "堆叠修饰器聚合策略", DSPCorePlugin.PluginGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(title, "en-US", "Stack modifier aggregation", DSPCorePlugin.PluginGuid));
        var entry = Options.CorePage()
            .Section("Simulation").BindEnum("StackAggregationPolicy", StackAggregationPolicy.Additive, title)
            .DisplayName(title).ShowInSettings();
        Options.UpdateOptionMetadata(DSPCorePlugin.PluginGuid, entry.Section, entry.Key, d => d with { ApplyImmediately = true });
        DspCore.Stacks.Policy = entry.Value;
        entry.Changed += value =>
        {
            DspCore.Stacks.Policy = value;
            Stacks.Refresh();
        };
    }

    internal static void OnLoadStatic()
    {
        var source = StorageComponent.itemStackCount;
        // Vanilla calls LoadStatic from every StorageComponent constructor.
        if (source != null && !ReferenceEquals(vanillaStackCounts, source))
        {
            vanillaStackCounts = source;
            ApplyFighters();
            RefreshTables();
        }
    }

    internal static void Refresh()
    {
        RefreshTables();
        var game = GameMain.data;
        SynchronizeStorage(game?.mainPlayer?.package);
        SynchronizeDelivery(game?.mainPlayer?.deliveryPackage);
        if (game?.factories == null)
        {
            return;
        }

        for (var i = 0; i < game.factoryCount; i++)
        {
            var storage = game.factories[i]?.factoryStorage;
            if (storage?.storagePool == null) continue;
            for (var id = 1; id < storage.storageCursor; id++)
            {
                var component = storage.storagePool[id];
                if (component != null && component.id == id) SynchronizeStorage(component);
            }
        }
    }

    private static void RefreshTables()
    {
        var registry = DspCore.Stacks;
        registry.Evaluate();
        var source = StorageComponent.itemStackCount;
        if (source == null) return;
        if (!registry.HasModifiers)
        {
            tables = null;
            return;
        }

        var playerStackCounts = (int[])source.Clone();
        var storageStackCounts = (int[])source.Clone();
        var deliveryStackCounts = (int[])source.Clone();
        var items = LDB.items?.dataArray;
        if (items != null)
        {
            foreach (var proto in items)
            {
                if (proto == null || proto.ID <= 0 || proto.ID >= source.Length) continue;
                // Final proto edits may follow vanilla's one-time LoadStatic call.
                var (player, storage, delivery) = registry.ResolveCapacities(proto, proto.StackSize);
                playerStackCounts[proto.ID] = player;
                storageStackCounts[proto.ID] = storage;
                deliveryStackCounts[proto.ID] = delivery;
            }
        }

        tables = new StackTables(playerStackCounts, storageStackCounts, deliveryStackCounts);
    }

    internal static int[] GetPlayerStackCounts() => tables?.Player ?? StorageComponent.itemStackCount;
    internal static int[] GetBoxStackCounts() => tables?.Storage ?? StorageComponent.itemStackCount;
    internal static int[] GetDeliveryStackCounts() => tables?.Delivery ?? StorageComponent.itemStackCount;

    internal static int[] GetStackCountsForStorage(StorageComponent storage)
    {
        var current = tables;
        if (current == null) return StorageComponent.itemStackCount;
        if (storage.isPlayerInventory) return current.Player;
        return IsBox(storage) ? current.Storage : StorageComponent.itemStackCount;
    }

    private static bool IsBox(StorageComponent storage) => storage.type is EStorageType.Default or EStorageType.Filtered;

    internal static void SynchronizeStorage(StorageComponent? storage)
    {
        if (storage?.grids == null || !storage.isPlayerInventory && !IsBox(storage)) return;
        var counts = GetStackCountsForStorage(storage);
        if (counts == null) return;
        var grids = storage.grids;
        var changed = false;
        for (var i = 0; i < Math.Min(storage.size, grids.Length); i++)
        {
            ref var grid = ref grids[i];
            var id = grid.itemId > 0 ? grid.itemId : grid.filter;
            if (id <= 0 || id >= counts.Length || counts[id] == grid.stackSize) continue;
            grid.stackSize = counts[id];
            changed = true;
        }

        if (changed)
        {
            storage.ResetOptimizationFlags();
            storage.NotifyStorageChange();
        }
    }

    internal static void SynchronizeDelivery(DeliveryPackage? package)
    {
        if (package?.grids == null) return;
        for (var i = 0; i < package.grids.Length; i++)
        {
            SynchronizeDeliveryGrid(ref package.grids[i]);
        }
    }

    internal static void SynchronizeDeliveryGrid(ref DeliveryPackage.GRID grid)
    {
        var counts = tables?.Delivery ?? StorageComponent.itemStackCount;
        if (counts == null || grid.itemId <= 0 || grid.itemId >= counts.Length) return;
        // Vanilla multiplies by both the technology multiplier and 30 using int arithmetic.
        var maxByTechnology = Math.Max(1, StackRegistry.MaxStackCount / Math.Max(1, grid.stackSizeMultiplier));
        var bound = Math.Min(int.MaxValue / 30, maxByTechnology);
        grid.stackSize = Math.Min(bound, counts[grid.itemId]);
    }

    internal static int FreeSpace(int capacity, int count) => Math.Max(0, capacity - count);

    internal static void SetStorageCount(ref StorageComponent.GRID grid, int count) => grid.count = Math.Max(grid.count, count);
    internal static void SetDeliveryCount(ref DeliveryPackage.GRID grid, int count) => grid.count = Math.Max(grid.count, count);
    internal static int SumCapacity(int left, int right) => (int)Math.Min(int.MaxValue, (long)left + right);

    internal static bool TryRestoreOverflow(StorageComponent storage, int itemId, int count, int index, int inc)
    {
        if (!storage.isPlayerInventory && !IsBox(storage)) return false;
        if (storage.grids == null || (uint)index >= (uint)storage.grids.Length) return false;
        var counts = GetStackCountsForStorage(storage);
        if (counts == null || itemId <= 0 || itemId >= counts.Length || count <= 0) return false;
        ref var grid = ref storage.grids[index];
        var capacity = counts[itemId];
        if ((long)grid.count + count <= capacity || grid.itemId != 0 && grid.itemId != itemId) return false;

        // This is a return to the source grid after a partial transfer or a failed swap.
        grid.itemId = itemId;
        grid.stackSize = capacity;
        grid.count += count;
        grid.inc += inc;
        storage.ResetOptimizationFlags();
        storage.NotifyStorageChange();
        return true;
    }

    internal static bool CanSort(StorageComponent storage)
    {
        if (storage.grids == null || !storage.isPlayerInventory && !IsBox(storage)) return true;
        var capacities = GetStackCountsForStorage(storage);
        if (capacities == null) return false;
        var totals = new Dictionary<int, (long Count, long Inc)>();
        foreach (var grid in storage.grids)
        {
            if (grid.count <= 0) continue;
            var id = grid.itemId;
            if (id <= 0 || id >= capacities.Length || grid.count > capacities[id] || grid.count > grid.stackSize) return false;
            totals.TryGetValue(id, out var total);
            total = (total.Count + grid.count, total.Inc + grid.inc);
            if (total.Count > int.MaxValue || total.Inc > int.MaxValue) return false;
            totals[id] = total;
        }

        return true;
    }

    internal static void ResetForTests()
    {
        Fighters.Clear();
        vanillaStackCounts = null;
        tables = null;
    }

    private sealed record StackTables(int[] Player, int[] Storage, int[] Delivery);
}
