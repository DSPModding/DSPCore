using System;
using System.Collections.Generic;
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
        VirtualStatsRuntime.Register(first with { ItemIds = [6006], GetStorageCount = _ => { VirtualStatsRuntime.Unregister(first.SourceKey); return 1; } });
        VirtualStatsRuntime.Register(middle);
        VirtualStatsRuntime.Register(last);
        var pool = stats.production.factoryStatPool;
        var traffic = stats.traffic.factoryTrafficPool;
        var removed = pool[9];
        var removedTraffic = traffic[9];
        var moved = pool[10];
        var movedTraffic = traffic[10];
        moved.energyConsumption = 781;
        movedTraffic.count = 37;
        True(VirtualStats.IsRegistered(middle.SourceKey), "declared");
        True(VirtualStats.TryGetVirtualAstroId(middle.SourceKey, out int oldId), "middle ID");
        True(VirtualStats.TryGetVirtualAstroId(last.SourceKey, out int movedId), "tail ID");
        int revision = VirtualStatsRuntime.Revision;
        True(VirtualStatsRuntime.Unregister(middle.SourceKey), "remove middle");
        True(VirtualStatsRuntime.Revision > revision, "view invalidated");
        False(VirtualStatsRuntime.Unregister(middle.SourceKey), "repeat removal");
        False(VirtualStats.IsRegistered(middle.SourceKey), "key released");
        False(VirtualStats.TryGetFactoryStat(middle.SourceKey, out _), "lookup released");
        False(VirtualStats.TryGetFactoryStatByVirtualAstroId(oldId, out _), "ID released");
        True(removed.Freed && removedTraffic.Freed, "both histories released");
        True(ReferenceEquals(pool[9], moved) && ReferenceEquals(traffic[9], movedTraffic), "both pools shifted");
        True(pool[10] == null && traffic[10] == null, "old tail cleared");
        True(VirtualStats.TryGetFactoryStatByVirtualAstroId(movedId, out var survivor) && survivor.energyConsumption == 781,
            "star lookup still reaches the surviving history after compaction");
        True(VirtualStats.TryGetTrafficStat(last.SourceKey, out var counts) && counts.count == 37, "traffic follows the same source");
        Equal(9, VirtualStatsRuntime.ById[movedId].Slot, "slot follows surviving ID");
        Equal(9, VirtualStatsRuntime.Physical(stats.gameData.factoryCount + 1), "dense simulation range");
        Equal(456L, pool[0].energyConsumption, "physical factory untouched");
        VirtualStatsRuntime.Register(middle with { IncludeTraffic = false });
        True(pool[10] != null && !ReferenceEquals(pool[10], removed) && traffic[10] == null, "fresh registration");
        True(VirtualStatsRuntime.Unregister(last.SourceKey), "unregister moved source by new slot");
        True(traffic[9] == null && moved.Freed && movedTraffic.Freed, "nullable traffic shifted");
        VirtualStatsRuntime.Refresh();
        False(VirtualStats.IsRegistered(first.SourceKey), "storage callback can retire its own source");
        VirtualStatsRuntime.Unregister(middle.SourceKey);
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
        VirtualStatsRuntime.Register(source);
        stats.production.factoryStatPool[8].energyConsumption = 12345678901L;
        stats.traffic.factoryTrafficPool[8].count = 27;
        var bytes = Multiplayer.Write(handler.Export);
        VirtualStatsRuntime.Unregister(source.SourceKey);
        VirtualStatsRuntime.Detach(stats);
        stats = AttachStats();
        Multiplayer.Read(bytes, handler.Import);
        False(VirtualStats.IsRegistered(source.SourceKey), "pending history does not declare a factory");
        var earlier = new VirtualStatSourceDescriptor("peer:hub", "peer", 1, "Other") { IncludeTraffic = true };
        VirtualStatsRuntime.Register(earlier);
        stats.production.factoryStatPool[8].energyConsumption = 92;
        stats.traffic.factoryTrafficPool[8].count = 13;
        VirtualStatsRuntime.Register(source);
        Equal(12345678901L, stats.production.factoryStatPool[9].energyConsumption, "saved energy follows the source key to a different slot");
        Equal(27, stats.traffic.factoryTrafficPool[9].count, "deferred traffic follows the source too");
        Equal(92L, stats.production.factoryStatPool[8].energyConsumption, "same local key and star cannot steal another mod's history");
        Equal(13, stats.traffic.factoryTrafficPool[8].count, "other owner keeps its traffic");
        VirtualStatsRuntime.Unregister(earlier.SourceKey);
        Equal(12345678901L, stats.production.factoryStatPool[8].energyConsumption, "production restored after compaction");
        Equal(27, stats.traffic.factoryTrafficPool[8].count, "traffic restored after compaction");
        VirtualStatsRuntime.Unregister(source.SourceKey);
        VirtualStatsRuntime.Register(source);
        Equal(0L, stats.production.factoryStatPool[8].energyConsumption, "pending history consumed once");
        VirtualStatsRuntime.Unregister(source.SourceKey);

        VirtualStatsRuntime.Register(source with { StarIndex = 7 });
        True(VirtualStats.IsRegistered(source.SourceKey), "inactive source still registered");
        Multiplayer.Read(bytes, handler.Import);
        True(VirtualStatsRuntime.Unregister(source.SourceKey), "remove inactive declaration and pending payload");
        VirtualStatsRuntime.Register(source);
        Equal(0, stats.traffic.factoryTrafficPool[8].count, "unregister discarded pending traffic");
        VirtualStatsRuntime.Unregister(source.SourceKey);

        Multiplayer.Read(bytes, handler.Import);
        handler.IntoOtherSave();
        VirtualStatsRuntime.Register(source);
        Equal(0L, stats.production.factoryStatPool[8].energyConsumption, "missing block clears pending history");
        VirtualStatsRuntime.Unregister(source.SourceKey);
        Multiplayer.Read(bytes, handler.Import);
        VirtualStatsRuntime.Detach(stats);
        stats = AttachStats();
        VirtualStatsRuntime.Register(source);
        Equal(0, stats.traffic.factoryTrafficPool[8].count, "detached world's pending traffic discarded");
        VirtualStatsRuntime.Detach(stats);
        True(VirtualStatsRuntime.Unregister(source.SourceKey), "unregister without owner");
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
        VirtualStatsRuntime.Register(source);
        Reject<ArgumentException>(() => VirtualStatsRuntime.Register(source));
        VirtualStatsRuntime.Register(new("v:outside", "v", 8, "Outside"));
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
        stats.production.factoryStatPool[8].energyConsumption = 701;
        stats.traffic.factoryTrafficPool[8].count = 12;
        Reject<InvalidDataException>(() => Multiplayer.Read(bytes[..^1], handler.Import));
        Equal(701L, stats.production.factoryStatPool[8].energyConsumption, "truncated import cannot rewind live production");
        Equal(12, stats.traffic.factoryTrafficPool[8].count, "truncated import cannot reset live traffic");
        VirtualStatsRuntime.Detach(stats);
    }

    private static void VirtualPartition()
    {
        var stats = AttachStats();
        for (int i = 0; i < 31; i++) VirtualStatsRuntime.Register(new("p:" + i, "p", 0, "Planet"));
        int count = VirtualStatsRuntime.Active.Count;
        Equal(31, count, "all declared sources participate");
        var ids = new HashSet<int>();
        for (int i = 0; i < count; i++)
        {
            string key = "p:" + i;
            True(VirtualStats.TryGetVirtualAstroId(key, out var astro) && ids.Add(astro), "each source has its own selectable planet");
            True(VirtualStats.TryGetFactoryStat(key, out var factory), "source history available");
            True(VirtualStats.TryGetFactoryStatByVirtualAstroId(astro, out var selected) && ReferenceEquals(factory, selected), "planet opens the right history");
        }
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

    private static void VirtualEmptyQueriesAndSnapshots()
    {
        False(VirtualStats.IsRegistered(null!), "null key is not registered");
        False(VirtualStatsRuntime.Unregister(null!), "null key unregister");
        False(VirtualStats.TryGetVirtualAstroId(null!, out int astroId), "null astro lookup");
        Equal(0, astroId, "missing astro id");
        False(VirtualStats.TryGetFactoryStat(null!, out var factoryStat), "null factory lookup");
        True(factoryStat == null, "missing factory stat");
        False(VirtualStats.TryGetTrafficStat(null!, out var trafficStat), "null traffic lookup");
        True(trafficStat == null, "missing traffic stat");
        False(VirtualStats.TryGetVirtualAstroId(string.Empty, out _), "empty astro lookup");
        False(VirtualStats.TryGetFactoryStat(string.Empty, out _), "empty factory lookup");
        False(VirtualStats.TryGetTrafficStat(string.Empty, out _), "empty traffic lookup");
        False(VirtualStats.IsRegistered(string.Empty), "empty key not registered");
        False(VirtualStatsRuntime.Unregister(string.Empty), "empty key unregister");
        Reject<ArgumentNullException>(() => VirtualStatsRuntime.Register(null!));

        var first = new VirtualStatSourceDescriptor("guard:a", "guard", 0, "A");
        var second = first with { SourceKey = "guard:b", StarIndex = 1 };
        var stats = AttachStats();
        try
        {
            VirtualStatsRuntime.Register(first);
            var snapshot = VirtualStats.GetAll();
            Equal(1, snapshot.Count, "snapshot starts with one source");
            VirtualStatsRuntime.Register(second);
            Equal(1, snapshot.Count, "snapshot does not follow later registration");
            Equal(first, snapshot[0], "snapshot keeps original descriptor");
            var iterated = new List<string>();
            foreach (var source in snapshot)
            {
                iterated.Add(source.SourceKey);
                True(VirtualStatsRuntime.Unregister(first.SourceKey), "unregister during snapshot iteration");
            }
            SequenceEqual(new[] { first.SourceKey }, iterated, "snapshot iteration sees original entries");
            Equal(first, snapshot[0], "snapshot survives removal");
            Equal(1, VirtualStats.GetAll().Count, "registry reflects snapshot-time removal");
            Equal(second.SourceKey, VirtualStats.GetAll()[0].SourceKey, "remaining descriptor");

            // Mutating the registry while enumerating GetAll must not throw a collection-modified error.
            VirtualStatsRuntime.Register(first);
            var live = new List<string>();
            foreach (var source in VirtualStats.GetAll())
            {
                live.Add(source.SourceKey);
                VirtualStatsRuntime.Unregister(second.SourceKey);
            }
            SequenceEqual(new[] { second.SourceKey, first.SourceKey }, live, "snapshot enumeration survives registry mutation");
            Equal(first.SourceKey, VirtualStats.GetAll().Single().SourceKey, "only the re-registered source remains");
            True(VirtualStats.TryGetFactoryStat(first.SourceKey, out _), "surviving history available");
            False(VirtualStats.TryGetFactoryStat(second.SourceKey, out _), "removed snapshot member has no live history");
        }
        finally
        {
            VirtualStatsRuntime.Unregister(first.SourceKey);
            VirtualStatsRuntime.Unregister(second.SourceKey);
            VirtualStatsRuntime.Detach(stats);
        }
    }

    private static void VirtualReferenceSpeedFiltering()
    {
        var alpha = new VirtualStatSourceDescriptor("guard.alpha:rates", "guard.alpha", 0, "Alpha")
        {
            ItemIds = [6001, 6002, 6003, 6004, 6005],
            GetReferenceSpeed = item => item switch
            {
                6001 => double.NaN,
                6002 => double.PositiveInfinity,
                6003 => double.NegativeInfinity,
                6004 => -12.5,
                _ => double.MaxValue
            },
            GetConsumeReferenceSpeed = item => item switch
            {
                6001 => double.NaN,
                6002 => double.PositiveInfinity,
                6003 => -0.25,
                6004 => 24,
                _ => 1e300
            }
        };
        var beta = new VirtualStatSourceDescriptor("guard.beta:rates", "guard.beta", 1, "Beta")
        {
            ItemIds = [6001],
            GetReferenceSpeed = _ => throw new InvalidOperationException("rate failure"),
            GetConsumeReferenceSpeed = _ => 5,
            GetStorageCount = _ => 4
        };
        double currentSpeed = 60;
        var gamma = new VirtualStatSourceDescriptor("guard.gamma:rates", "guard.gamma", 2, "Gamma")
        {
            ItemIds = [6001],
            GetReferenceSpeed = _ => currentSpeed,
            GetConsumeReferenceSpeed = _ => 15,
            GetStorageCount = _ => 7
        };
        var stats = AttachStats();
        try
        {
            VirtualStatsRuntime.Register(alpha);
            VirtualStatsRuntime.Register(beta);
            VirtualStatsRuntime.Register(gamma);
            int reports = DspCore.Errors.Reports.Count;
            VirtualStatsRuntime.Refresh();
            Equal(reports + 1, DspCore.Errors.Reports.Count, "throwing provider reported once");
            Equal("rate failure", DspCore.Errors.Reports[DspCore.Errors.Reports.Count - 1].Message, "throwing provider message");

            True(VirtualStats.TryGetFactoryStat(alpha.SourceKey, out var alphaStat), "alpha stat");
            foreach (int item in new[] { 6001, 6002, 6003, 6004, 6005 })
            {
                var product = alphaStat.productPool[alphaStat.productIndices[item]];
                Equal(0f, product.refProductSpeed, "invalid production rate filtered: " + item);
                Equal(item == 6004 ? 24f : 0f, product.refConsumeSpeed, "invalid consume rate filtered: " + item);
            }

            True(VirtualStats.TryGetFactoryStat(beta.SourceKey, out var betaStat), "beta stat");
            var betaItem = betaStat.productPool[betaStat.productIndices[6001]];
            Equal(0f, betaItem.refProductSpeed, "throwing provider leaves production rate clean");

            True(VirtualStats.TryGetFactoryStat(gamma.SourceKey, out var gammaStat), "gamma stat");
            var gammaItem = gammaStat.productPool[gammaStat.productIndices[6001]];
            Equal(60f, gammaItem.refProductSpeed, "independent provider production rate");
            Equal(15f, gammaItem.refConsumeSpeed, "independent provider consume rate");
            Equal(7L, gammaItem.storageCount, "independent provider storage");
            Equal(456L, stats.production.factoryStatPool[0].energyConsumption, "physical factory untouched");

            currentSpeed = 42;
            VirtualStatsRuntime.Refresh();
            Equal(reports + 2, DspCore.Errors.Reports.Count, "repeat refresh keeps isolating providers");
            Equal(42f, gammaStat.productPool[gammaStat.productIndices[6001]].refProductSpeed, "independent provider refreshed again");
        }
        finally
        {
            VirtualStatsRuntime.Unregister(alpha.SourceKey);
            VirtualStatsRuntime.Unregister(beta.SourceKey);
            VirtualStatsRuntime.Unregister(gamma.SourceKey);
            VirtualStatsRuntime.Detach(stats);
        }
    }

    private static void VirtualCorruptHistoryIsolation()
    {
        var handler = new VirtualStatsRuntime();
        var corrupt = Multiplayer.Write(writer =>
        {
            writer.Write(1);
            writer.Write(1);
            writer.Write("guard.alpha:corrupt");
            writer.Write(3);
            writer.Write(new byte[] { 1, 2, 3 });
        });
        Multiplayer.Read(corrupt, handler.Import);
        var bad = new VirtualStatSourceDescriptor("guard.alpha:corrupt", "guard.alpha", 0, "Corrupt")
        {
            ItemIds = [6031], GetReferenceSpeed = _ => 12, GetStorageCount = _ => 5
        };
        var peer = new VirtualStatSourceDescriptor("guard.beta:peer", "guard.beta", 1, "Peer")
        {
            ItemIds = [6031], GetReferenceSpeed = _ => 30, GetStorageCount = _ => 9
        };
        var stats = new GameStatData { gameData = Stars(5) };
        stats.production.factoryStatPool = new FactoryProductionStat[8];
        stats.traffic.factoryTrafficPool = new AstroTrafficStat[8];
        try
        {
            VirtualStatsRuntime.Register(bad);
            VirtualStatsRuntime.Register(peer);
            int reports = DspCore.Errors.Reports.Count;
            VirtualStatsRuntime.Attach(stats);
            Equal(reports + 1, DspCore.Errors.Reports.Count, "corrupt pending history reported once");
            True(VirtualStats.TryGetFactoryStat(bad.SourceKey, out var badStat), "corrupt provider still attached");
            True(VirtualStats.TryGetFactoryStat(peer.SourceKey, out var peerStat), "peer attached after corrupt provider");
            Equal(0L, badStat.energyConsumption, "corrupt history dropped");
            VirtualStatsRuntime.Refresh();
            var badItem = badStat.productPool[badStat.productIndices[6031]];
            Equal(12f, badItem.refProductSpeed, "corrupt provider uses fresh stats");
            Equal(5L, badItem.storageCount, "corrupt provider storage works");
            var peerItem = peerStat.productPool[peerStat.productIndices[6031]];
            Equal(30f, peerItem.refProductSpeed, "peer refreshed");
            Equal(9L, peerItem.storageCount, "peer storage refreshed");

            True(VirtualStatsRuntime.Unregister(bad.SourceKey), "unregister corrupt provider");
            VirtualStatsRuntime.Register(bad);
            True(VirtualStats.TryGetFactoryStat(bad.SourceKey, out var reattached), "corrupt provider re-registers");
            Equal(0L, reattached.energyConsumption, "corrupt pending data was discarded");
            Equal(reports + 1, DspCore.Errors.Reports.Count, "corrupt pending history reported only once");

            var mixed = Multiplayer.Write(writer =>
            {
                writer.Write(1);
                writer.Write(2);
                writer.Write(bad.SourceKey);
                writer.Write(3);
                writer.Write(new byte[] { 1, 2, 3 });
                writer.Write(peer.SourceKey);
                writer.Write(9);
                writer.Write(777L);
                writer.Write(false);
            });
            Multiplayer.Read(mixed, handler.Import);
            Equal(reports + 2, DspCore.Errors.Reports.Count, "corrupt active history reported once");
            True(VirtualStats.TryGetFactoryStat(bad.SourceKey, out var badAfterImport), "corrupt active provider kept");
            Equal(0L, badAfterImport.energyConsumption, "corrupt active history discarded");
            True(VirtualStats.TryGetFactoryStat(peer.SourceKey, out var peerAfterImport), "peer restored after corrupt entry");
            Equal(777L, peerAfterImport.energyConsumption, "peer history applied despite corrupt peer entry");
            True(ReferenceEquals(peerAfterImport, stats.production.factoryStatPool[8]), "restored peer rebound to its slot");
            var recovered = Multiplayer.Write(handler.Export);
            peerAfterImport.energyConsumption = 0;
            Multiplayer.Read(recovered, handler.Import);
            True(VirtualStats.TryGetFactoryStat(peer.SourceKey, out var roundTrip) && roundTrip.energyConsumption == 777,
                "healthy history survives a new save after corrupt data was isolated");
            Equal(reports + 2, DspCore.Errors.Reports.Count, "discarded bytes cannot reappear in the next save");
        }
        finally
        {
            VirtualStatsRuntime.Detach(stats);
            VirtualStatsRuntime.Unregister(bad.SourceKey);
            VirtualStatsRuntime.Unregister(peer.SourceKey);
        }
    }
}
