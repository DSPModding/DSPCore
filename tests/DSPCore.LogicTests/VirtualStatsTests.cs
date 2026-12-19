using System;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static GameStatData AttachStats()
    {
        var stats = new GameStatData { gameData = Stars(5) };
        stats.production.factoryStatPool = new FactoryProductionStat[8];
        stats.traffic.factoryTrafficPool = new AstroTrafficStat[8];
        stats.production.factoryStatPool[0] = new FactoryProductionStat { energyConsumption = 456 };
        VirtualStatsRuntime.Attach(stats);
        return stats;
    }

    private static void VirtualRemoval()
    {
        var stats = AttachStats();
        var first = new VirtualStatSourceDescriptor("dynamic:a", "dynamic", 0, "A");
        var middle = first with { SourceKey = "dynamic:b", StarIndex = 1, IncludeTraffic = true };
        var last = middle with { SourceKey = "dynamic:c", StarIndex = 2 };
        VirtualStats.Register(first with { ItemIds = [6006], GetStorageCount = _ => { VirtualStats.Unregister(first.SourceKey); return 1; } });
        VirtualStats.Register(middle);
        VirtualStats.Register(last);
        var pool = stats.production.factoryStatPool;
        var traffic = stats.traffic.factoryTrafficPool;
        var removed = pool[9];
        var removedTraffic = traffic[9];
        var moved = pool[10];
        var movedTraffic = traffic[10];
        True(VirtualStats.IsRegistered(middle.SourceKey), "declared");
        True(VirtualStats.TryGetVirtualAstroId(middle.SourceKey, out int oldId), "middle ID");
        True(VirtualStats.TryGetVirtualAstroId(last.SourceKey, out int movedId), "tail ID");
        int revision = VirtualStatsRuntime.Revision;
        True(VirtualStats.Unregister(middle.SourceKey), "remove middle");
        True(VirtualStatsRuntime.Revision > revision, "view invalidated");
        False(VirtualStats.Unregister(middle.SourceKey), "repeat removal");
        False(VirtualStats.IsRegistered(middle.SourceKey), "key released");
        False(VirtualStats.TryGetFactoryStat(middle.SourceKey, out _), "lookup released");
        False(VirtualStats.TryGetFactoryStatByVirtualAstroId(oldId, out _), "ID released");
        True(removed.Freed && removedTraffic.Freed, "both histories released");
        True(ReferenceEquals(pool[9], moved) && ReferenceEquals(traffic[9], movedTraffic), "both pools shifted");
        True(pool[10] == null && traffic[10] == null, "old tail cleared");
        Equal(9, VirtualStatsRuntime.ById[movedId].Slot, "slot follows surviving ID");
        Equal(9, VirtualStatsRuntime.Physical(stats.gameData.factoryCount + 1), "dense simulation range");
        Equal(456L, pool[0].energyConsumption, "physical factory untouched");
        VirtualStats.Register(middle with { IncludeTraffic = false });
        True(pool[10] != null && !ReferenceEquals(pool[10], removed) && traffic[10] == null, "fresh registration");
        True(VirtualStats.Unregister(last.SourceKey), "unregister moved source by new slot");
        True(traffic[9] == null && moved.Freed && movedTraffic.Freed, "nullable traffic shifted");
        VirtualStatsRuntime.Refresh();
        False(VirtualStats.IsRegistered(first.SourceKey), "storage callback can retire its own source");
        VirtualStats.Unregister(middle.SourceKey);
        Equal(0, VirtualStats.GetAll().Count, "empty declaration list");
        Equal(8, VirtualStatsRuntime.ExportLength(traffic), "empty virtual tail stays out of vanilla saves");
        Equal(11, VirtualStatsRuntime.ExportLength(new AstroTrafficStat[11]), "foreign pool retains its length");
        VirtualStatsRuntime.Detach(stats);
        stats = AttachStats();
        Equal(0, VirtualStatsRuntime.Active.Count, "removed sources stay absent in next save");
        Equal(8, stats.production.factoryStatPool.Length, "no old tail");
        VirtualStatsRuntime.Detach(stats);
    }

    private static void VirtualDeferredImport()
    {
        VirtualStatsRuntime.Initialize();
        var handler = DspCore.Saves.GetAll().Single(r => r.ModGuid == "DSPCore.VirtualStats").Handler;
        var source = new VirtualStatSourceDescriptor("later:hub", "later", 1, "Hub") { IncludeTraffic = true };
        var stats = AttachStats();
        VirtualStats.Register(source);
        stats.production.factoryStatPool[8].energyConsumption = 12345678901L;
        stats.traffic.factoryTrafficPool[8].count = 27;
        var bytes = Multiplayer.Write(handler.Export);
        VirtualStats.Unregister(source.SourceKey);
        VirtualStatsRuntime.Detach(stats);
        stats = AttachStats();
        Multiplayer.Read(bytes, handler.Import);
        False(VirtualStats.IsRegistered(source.SourceKey), "pending history does not declare a factory");
        VirtualStats.Register(source);
        Equal(12345678901L, stats.production.factoryStatPool[8].energyConsumption, "production restored after registration");
        Equal(27, stats.traffic.factoryTrafficPool[8].count, "traffic restored after registration");
        VirtualStats.Unregister(source.SourceKey);
        VirtualStats.Register(source);
        Equal(0L, stats.production.factoryStatPool[8].energyConsumption, "pending history consumed once");
        VirtualStats.Unregister(source.SourceKey);

        VirtualStats.Register(source with { StarIndex = 7 });
        True(VirtualStats.IsRegistered(source.SourceKey), "inactive source still registered");
        Multiplayer.Read(bytes, handler.Import);
        True(VirtualStats.Unregister(source.SourceKey), "remove inactive declaration and pending payload");
        VirtualStats.Register(source);
        Equal(0, stats.traffic.factoryTrafficPool[8].count, "unregister discarded pending traffic");
        VirtualStats.Unregister(source.SourceKey);

        Multiplayer.Read(bytes, handler.Import);
        handler.IntoOtherSave();
        VirtualStats.Register(source);
        Equal(0L, stats.production.factoryStatPool[8].energyConsumption, "missing block clears pending history");
        VirtualStats.Unregister(source.SourceKey);
        Multiplayer.Read(bytes, handler.Import);
        VirtualStatsRuntime.Detach(stats);
        stats = AttachStats();
        VirtualStats.Register(source);
        Equal(0, stats.traffic.factoryTrafficPool[8].count, "detached world's pending traffic discarded");
        VirtualStatsRuntime.Detach(stats);
        True(VirtualStats.Unregister(source.SourceKey), "unregister without owner");
    }

    private static void VirtualFactories()
    {
        var handler = new VirtualStatsRuntime();
        Equal(0, Multiplayer.Write(handler.Export).Length, "empty block");
        var source = new VirtualStatSourceDescriptor("v:science", "v", 2, "Science")
        {
            IncludeTraffic = true, ItemIds = [6006], GetStorageCount = _ => 5000000000L,
            GetReferenceSpeed = _ => 120.5, GetConsumeReferenceSpeed = _ => 30.25
        };
        VirtualStats.Register(source);
        Reject<ArgumentException>(() => VirtualStats.Register(source));
        VirtualStats.Register(new("v:outside", "v", 8, "Outside"));
        var stats = AttachStats();
        False(VirtualStats.TryGetFactoryStat("v:outside", out _), "inactive outside galaxy");
        True(VirtualStats.TryGetFactoryStat(source.SourceKey, out var stat), "active");
        True(ReferenceEquals(stat, stats.production.factoryStatPool[8]), "after capacity, not real count");
        Equal(456L, stats.production.factoryStatPool[0].energyConsumption, "physical slot retained");
        True(VirtualStats.TryGetTrafficStat(source.SourceKey, out var traffic), "optional traffic");
        True(ReferenceEquals(traffic, stats.traffic.factoryTrafficPool[8]), "aligned tail");
        True(VirtualStats.TryGetVirtualAstroId(source.SourceKey, out int id) && id % 100 != 0, "virtual planet ID");
        True(VirtualStats.TryGetFactoryStatByVirtualAstroId(id, out var byId) && ReferenceEquals(stat, byId), "by ID");
        VirtualStatsRuntime.Refresh();
        var item = stat.productPool[stat.productIndices[6006]];
        Equal(5000000000L, item.detailedStorageCounts[0], "64-bit detailed storage");
        Equal(120.5f, item.refProductSpeed, "production rate");
        Equal(30.25f, item.refConsumeSpeed, "consumption rate");
        stat.energyConsumption = 700;
        traffic.count = 11;
        var bytes = Multiplayer.Write(handler.Export);
        VirtualStatsRuntime.Detach(stats);
        True(stat.Freed && !VirtualStats.TryGetFactoryStatByVirtualAstroId(id, out _), "released");
        stats = AttachStats();
        Multiplayer.Read(bytes, handler.Import);
        Equal(700L, stats.production.factoryStatPool[8].energyConsumption, "history restored");
        Equal(11, stats.traffic.factoryTrafficPool[8].count, "traffic restored");
        Reject<InvalidDataException>(() => Multiplayer.Read(bytes[..^1], handler.Import));
        VirtualStatsRuntime.Detach(stats);
    }

    private static void VirtualPartition()
    {
        var stats = AttachStats();
        for (int i = 0; i < 31; i++) VirtualStats.Register(new("p:" + i, "p", 0, "Planet"));
        int count = VirtualStatsRuntime.Active.Count;
        Equal(count, VirtualStatsRuntime.ById.Keys.Distinct().Count(), "unique IDs");
        foreach (int workers in new[] { 1, 2, 4, 12 })
        {
            var visits = new int[8 + count];
            for (int thread = 0; thread < workers; thread++)
                for (int i = (thread + 3) % workers; i < 2 + count; i += workers) visits[VirtualStatsRuntime.Physical(i)]++;
            for (int i = 0; i < visits.Length; i++) Equal(i < 2 || i >= 8 ? 1 : 0, visits[i], "disjoint physical slots");
        }
        stats.gameData.factoryCount = 8;
        Equal(8, VirtualStatsRuntime.Physical(8), "full capacity");
        True(VirtualStats.TryGetVirtualAstroId("p:0", out int id), "registered after init");
        VirtualStats.TryGetFactoryStatByVirtualAstroId(id, out _);
        VirtualStats.TryGetFactoryStat("p:0", out _);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++)
        {
            VirtualStats.TryGetFactoryStatByVirtualAstroId(id, out _);
            VirtualStats.TryGetFactoryStat("p:0", out _);
            VirtualStatsRuntime.Physical(i);
        }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "allocation-free stat lookup");
        VirtualStatsRuntime.Detach(stats);
    }
}
