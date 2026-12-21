using System;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static void AllocationPolicy()
    {
        var policy = new ProtoIdAllocationPolicy();
        Equal(0xd20815e50243e242UL, ProtoIdAllocationPolicy.Hash(ProtoKind.Item, "mod", "ore"), "FNV-1a bytes");
        int first = policy.Assign(ProtoKind.Item, "mod", "ore", 1, _ => true);
        Equal(9000 + (first - 8999) % 3000, policy.Assign(ProtoKind.Item, "mod", "ore", 1, i => i != first), "linear probing");
        Equal(9000, policy.Assign(ProtoKind.Item, "mod", "ore", 1, i => i == 9000), "wrap");
        True(policy.Assign(ProtoKind.Recipe, "mod", "r", 1, _ => true) < 10000, "preferred recipe range");
        Equal(11999, policy.Assign(ProtoKind.Recipe, "mod", "r", 1, i => i == 11999), "recipe overflow");
        Reject<InvalidOperationException>(() => policy.Assign(ProtoKind.Signal, "mod", "s", 1, _ => false));
        LDB.signals.dataArray = [new SignalProto { ID = 999 }];
        int Signal(int preferred) => StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Signal, "mod", new ProtoStableId("s" + preferred, preferred), 0, []);
        foreach (int value in new[] { 999, 1000, 500, 59999 }) True(Signal(value) is > 0 and < 999 and not 500, "signal reservations");
        int Reserve(int preferred) => StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Model, "mod", new ProtoStableId("tower", preferred), 0, [], 3);
        LDB.models.dataArray = [new ModelProto { ID = 1001 }];
        int model = Reserve(1000);
        Reject<InvalidOperationException>(() => StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Model, "mod", "tower", 0, [model + 2], 3));
        True(model is >= 1002 and <= 1497, "entire range checked");
        StableProtoIdRuntime.ResetForTests();
        Equal(0, ProtoIds.GetSnapshot().Entries.Count, "TSV is not active");
        Equal(model, Reserve(2047), "range persists");
        Equal(2047, policy.Assign(ProtoKind.Model, "mod", "max", 1, i => i == 2047), "model overflow");
        Reject<ArgumentOutOfRangeException>(() => DspCore.Models.Register(new ModelDescriptor("a", 100, 2048)));
        DspCore.Models.Register(new ModelDescriptor("a", 100, 200));
        DspCore.Models.Register(new ModelDescriptor("a", 100, 200));
        Reject<InvalidOperationException>(() => DspCore.Models.Register(new ModelDescriptor("b", 100, 200)));
    }

    private static void StableContent()
    {
        LDB.items.dataArray = [new ItemProto { ID = 2305, ModelIndex = 100, ModelCount = 2 }];
        LDB.models.dataArray = [new ModelProto { ID = 100, prefabDesc = new() }, new ModelProto { ID = 101, prefabDesc = new() }];
        ItemProtoBuilder? cloned = null;
        DspCore.ProtoRegistration.Data("owner", data =>
        {
            var building = data.CloneBuilding("tower", 2305, modelIndex: 2047);
            cloned = data.CloneBuilding("other", "owner:tower").ConfigurePrefab(p => p.customValue++).ConfigurePrefab(p => p.customValue++);
            Reject<InvalidOperationException>(() => building.ConfigureModel(m => m.ID++));
            var item = data.CreateBuilding("prefab", "pack/building");
            Equal(item.Proto.ModelIndex, data.GetModel("prefab")!.ID, "find model");
            var s = data.CreateSignal("ready", "icons/ready", 3101);
            True(ReferenceEquals(s, data.GetSignal("owner:ready")), "find signal");
            data.CreateTutorial("intro", "layout", "condition", 1);
            data.RegisterLegacyBuildingModel("tower", "tower", 651, "old");
            data.RegisterLegacyId(ProtoKind.Item, "tower", 8061, "old");
            data.RegisterItem(new ItemProto { ID = 9300 });
            True(building.Proto.ModelIndex + 1 < 2048, "clone avoids overflow");
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        False(DspCore.Errors.Reports.Any(), "all author actions should succeed");
        Equal(2, ProtoIds.GetLegacyIds().Count, "legacy declarations");
        var active = ProtoIds.GetSnapshot();
        True(active.Find(ProtoKind.Item, 9300) != null, "fixed proto in snapshot");
        int id = cloned!.Proto.ModelIndex;
        Equal(2, active.Find(ProtoKind.Model, id + 1)!.Count, "multi-model binding");
        for (int i = 0; i < 2; i++) Equal(2, LDB.models.Select(id + i)!.prefabDesc!.customValue, "all variants configured");
        Equal(0, LDB.models.Select(100)!.prefabDesc!.customValue, "source intact");
        True(SpaceSector.PrefabDescByModelIndex != null, "space refreshed");
    }

    private static void SnapshotAndRemap()
    {
        ProtoIdEntry[] entries = [new(ProtoKind.Item, "m", "a", 9001), new(ProtoKind.Item, "m", "b", 9002),
            new(ProtoKind.Recipe, "m", "r", 9010), new(ProtoKind.Tech, "m", "t", 9100), new(ProtoKind.Signal, "m", "s", 999),
            new(ProtoKind.Model, "m", "b", 1000, 2), new(ProtoKind.Tutorial, "m", "i", 9000)];
        Reject<InvalidDataException>(() => new ProtoIdSnapshot([entries[0] with { Binding = null! }]));
        var saved = new ProtoIdSnapshot(entries);
        Equal(saved.Digest, new ProtoIdSnapshot(Enumerable.Reverse(entries)).Digest, "canonical order");
        using var stream = new MemoryStream();
        saved.Write(new BinaryWriter(stream));
        stream.Position = 0;
        var restored = ProtoIdSnapshot.Read(new BinaryReader(stream));
        True(saved.Compare(restored).Matches, "binary round trip");
        Equal(stream.Length, stream.Position, "reader consumes exactly one snapshot");
        int[] moved = [9002, 9001, 9011, 9101, 998, 2046, 9003];
        var current = new ProtoIdSnapshot(entries.Select((e, i) => e with { RuntimeId = moved[i] }));
        var map = new ProtoIdRemapTable(restored, current);
        var reverse = new ProtoIdRemapTable(current, restored);
        foreach (int encoded in new[] { 9001, 9002, 999, 29010, 49100 })
            Equal(encoded, reverse.MapEncodedSignal(map.MapEncodedSignal(encoded)), "returning to saved profile restores signal");
        Equal(2046, map.MapModel(1000), "base variant");
        Equal(1001, reverse.MapModel(2047), "last variant survives return to old profile");
        Equal(9002, map.MapItem(9001), "swap forward");
        Equal(9001, map.MapEncodedSignal(9002), "swap back");
        Equal(998, map.MapEncodedSignal(999), "standalone");
        Equal(29011, map.MapEncodedSignal(29010), "recipe signal");
        Equal(49101, map.MapEncodedSignal(49100), "tech signal");
        Equal(2047, map.MapModel(1001), "variant");
        Equal(9003, map.MapTutorial(9000), "tutorial");
        foreach (int id in new[] { -1, 0, 1000, 11999, 12000, 19999, 20000, 40000, 59999, 60000 }) Equal(id, map.MapEncodedSignal(id), "boundary");
        Equal(9002, map.MapOrDefault(ProtoKind.Item, 9001), "optional identity maps once");
        var replacement = new ProtoIdEntry(ProtoKind.Item, "other", "a", 9001);
        foreach (var profile in new[] { entries.Skip(1), entries.Skip(1).Append(replacement) })
        {
            var missing = new ProtoIdRemapTable(restored, new ProtoIdSnapshot(profile));
            False(missing.TryMap(ProtoKind.Item, 9001, out _), "vacant or reused ID cannot replace a missing owner");
            Equal(-1, missing.MapOrDefault(ProtoKind.Item, 9001, -1), "missing optional identity");
            Equal(0, missing.MapOrDefault(ProtoKind.Item, 0, -1), "empty optional slot");
            Reject<InvalidDataException>(() => missing.MapItem(9001));
            Equal(9002, missing.MapItem(9002), "unaffected identity remains available after rejection");
        }
        Reject<InvalidDataException>(() => new ProtoIdSnapshot([entries[5], entries[5] with { StableKey = "overlap", RuntimeId = 1001 }]));
        Reject<InvalidDataException>(() => new ProtoIdSnapshot([entries[0], entries[0] with { StableKey = "other" }]));
        Reject<InvalidDataException>(() => new ProtoIdSnapshot([entries[5] with { RuntimeId = 2047 }]));
        Reject<InvalidDataException>(() => new ProtoIdSnapshot([entries[4] with { RuntimeId = 1000 }]));
    }
}
