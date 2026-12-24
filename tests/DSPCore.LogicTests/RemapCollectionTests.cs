using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RemapCollectionTests()
    {
        var source = new ProtoIdSnapshot([new(ProtoKind.Item, "mod", "a", 9001), new(ProtoKind.Item, "mod", "b", 9002),
            new(ProtoKind.Item, "mod", "c", 9003), new(ProtoKind.Recipe, "mod", "a", 9001), new(ProtoKind.Recipe, "mod", "b", 10111),
            new(ProtoKind.Model, "mod", "a", 1100), new(ProtoKind.Model, "mod", "b", 1101)]);
        var current = new ProtoIdSnapshot(source.Entries.Select(e => e with { RuntimeId = e.Kind switch
        {
            ProtoKind.Item => e.RuntimeId == 9003 ? 9001 : e.RuntimeId + 1,
            ProtoKind.Model => 2201 - e.RuntimeId,
            _ => e.RuntimeId == 9001 ? 9099 : 9111
        } }));
        var map = new ProtoIdRemapTable(source, current);
        var indices = new int[12000];
        indices[9001] = 3; indices[9003] = 8;
        indices[1001] = 9001;
        indices[11999] = 47;
        var original = (int[])indices.Clone();
        var moved = RemapCollections.Indexed(indices, 12000, map.MapItem);
        Equal((8, 3, 0), (moved[9001], moved[9002], moved[9003]), "sparse product/traffic slots");
        SequenceEqual(original, indices, "source remains reusable for another projection");
        Equal((9001, 47, original.Sum()), (moved[1001], moved[11999], moved.Sum()), "unmanaged slots and quantities survive the cycle");
        SequenceEqual(original, RemapCollections.Indexed(moved, 12000, new ProtoIdRemapTable(current, source).MapItem), "reopening under the original profile restores every slot");
        var collision = new ProtoIdRemapTable(new ProtoIdSnapshot([new(ProtoKind.Item, "mod", "a", 9001)]),
            new ProtoIdSnapshot([new(ProtoKind.Item, "mod", "a", 9003)]));
        Reject<InvalidDataException>(() => RemapCollections.Indexed(indices, 12000, collision.MapItem));
        SequenceEqual(original, indices, "moving onto an unmanaged occupied slot cannot discard either statistic");
        var pool = new object?[2048];
        var a = pool[1100] = new object(); var b = pool[1101] = new object();
        var kill = RemapCollections.Indexed(pool, 2048, map.MapModel);
        True(kill[1100] == b && kill[1101] == a && kill[1099] == null, "kill pool swap");
        int[] favorites = new int[12000];
        favorites[9001] = 1; favorites[9003] = 3;
        var movedFav = RemapCollections.Indexed(favorites, 12000, map.MapItem);
        Equal((3, 1, 0), (movedFav[9001], movedFav[9002], movedFav[9003]), "indexed favorite masks");
        int[] killFav = new int[2048];
        killFav[1100] = 5; killFav[1101] = 7;
        var movedKillFav = RemapCollections.Indexed(killFav, 2048, map.MapModel);
        Equal((7, 5), (movedKillFav[1100], movedKillFav[1101]), "indexed kill favorite masks");
        int[] valuesArray = [0, 9003, 9002, 9001, -1];
        RemapCollections.Values(valuesArray, map.MapItem);
        SequenceEqual(new[] { 0, 9001, 9003, 9002, -1 }, valuesArray, "value array remap");
        var keys = new HashSet<int> { 9001, 9003, 0 };
        True(RemapCollections.Set(keys, map.MapItem).SetEquals([0, 9002, 9001]), "sparse set");
        Reject<InvalidDataException>(() => RemapCollections.Set(keys, collision.MapItem));
        True(keys.SetEquals([9001, 9003, 0]), "failed conversion preserves both favorites for retry");
        var values = new Dictionary<int, int> { [9001] = 4, [9002] = 5, [9003] = 6 };
        var result = RemapCollections.Keys(values, map.MapItem);
        Equal((6, 4, 5), (result[9001], result[9002], result[9003]), "dictionary cycle");
        Reject<ArgumentException>(() => RemapCollections.Keys(values, _ => 1));
        long prefix = unchecked((long)0xFEDCBA9800000000UL);
        Equal(prefix + 9001, RemapCollections.DropKey(prefix + 9003, map), "packed drop key");
        int Feature(int id) => RemapCollections.Feature(id, map);
        Equal(9002, Feature(9001), "built managed item feature");
        Equal(2303, Feature(2303), "vanilla built item feature untouched");
        foreach (int offset in new[] { 1600000, 2100000, 2150000, 2200000, 2250000 }) Equal(offset + 9002, Feature(offset + 9001), "item feature");
        Equal(2149099, Feature(2149001), "handcraft recipe");
        Equal(2150111, Feature(2150111), "ambiguous feature preserved");
        Equal(1029001, Feature(1029001), "pinned planet");
        True(RemapCollections.Set(new HashSet<int> { 1609002 }, Feature).Contains(1609003), "featureKeys");
        Equal(42, RemapCollections.Keys(new Dictionary<int, int> { [2149001] = 42 }, Feature)[2149099], "featureValues");

        var before = new ProtoIdSnapshot([new(ProtoKind.Item, "mine", "ore", 9001),
            new(ProtoKind.Recipe, "a", "one", 9001), new(ProtoKind.Recipe, "b", "two", 9002),
            new(ProtoKind.Recipe, "c", "three", 9003), new(ProtoKind.Recipe, "d", "four", 9004)]);
        var after = new ProtoIdSnapshot([new(ProtoKind.Item, "mine", "ore", 1),
            new(ProtoKind.Recipe, "a", "one", 10001), new(ProtoKind.Recipe, "b", "two", 9001),
            new(ProtoKind.Recipe, "c", "three", 9002), new(ProtoKind.Recipe, "d", "four", 9104)]);
        var chain = new ProtoIdRemapTable(before, after);
        Equal(2159001, RemapCollections.Feature(2159001, chain), "target snapshot identifies ambiguous mining key");
        foreach (bool reverse in new[] { false, true })
        {
            int[] ids = [2149001, 2149002, 2149003, 2149004];
            if (reverse) Array.Reverse(ids);
            var counts = ids.ToDictionary(id => id, id => id % 10);
            var (flags, mapped) = RemapCollections.Features(new HashSet<int>(ids), counts, chain);
            True(flags.SetEquals([2149001, 2149002, 2149003, 2149104]), "history keys share collision decisions");
            counts.Remove(2149001);
            var split = RemapCollections.Features([2149001], counts, chain);
            Equal(2, split.Values[2149002], "flag-only reservation blocks a counter move");
            Equal(4, counts[2149004], "source untouched");
            Equal((1, 2, 3, 4), (mapped[2149001], mapped[2149002], mapped[2149003], mapped[2149104]), "collision chain preserves independent counters");
        }
    }

    private static void LegacyRemapScope()
    {
        ProtoIdLoadContext.Unavailable = null;
        WriteLegacy("origin", ("owner", 72));
        DspCore.ProtoRegistration.Data("owner", data =>
        {
            data.CreateBuilding("machine", "test/path");
            data.RegisterLegacyId(ProtoKind.Item, "machine", 8061, "old");
            data.RegisterLegacyBuildingModel("machine", "machine", 651, "old");
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        int targetItem = ProtoIds.GetSnapshot().Entries.Single(e => e.Kind == ProtoKind.Item).RuntimeId;
        int targetModel = ProtoIds.GetSnapshot().Entries.Single(e => e.Kind == ProtoKind.Model).RuntimeId;
        var events = new List<string>();
        var handler = new CounterHandler();
        var mod = DspCore.Bind("owner", ModKind.Standard);
        mod.Save.Register(handler, options => options.LegacyDspModSaveImport = new(r => { events.Add("post"); handler.Import(r); })
        {
            BeforeGameImport = r => { if (r.ReadInt32() == 72) mod.Save.ActivateLegacyProtoIds("old"); }
        });
        using var replaced = mod.Save.OnProtoIdsRemapped(_ => events.Add("replaced"));
        using var current = mod.Save.OnProtoIdsRemapped(table => events.Add(ReferenceEquals(table, ProtoIds.CurrentRemap) ? "remap" : "wrong"));
        replaced.Dispose();
        Lifecycle.OnAfterLoad(() => events.Add("after"));
        True(SaveRuntime.OnPreLoad("origin"), "recognized old format");
        var map = ProtoIds.CurrentRemap!;
        Equal(targetItem, map.MapItem(8061), "old item");
        True(map.TryMapBuildingModel(8061, 651, out int id) && id == targetModel, "scoped building");
        True(map.TryMapBuildingModel(1001, 651, out id) && id == 651 && map.MapModel(651) == 651, "vehicle untouched");
        SaveRuntimePatches.SuspendForHeader(out var scope);
        True(ProtoIds.CurrentRemap == null, "header isolation");
        SaveRuntimePatches.SuspendForHeader(out var nested);
        SaveRuntimePatches.RestoreAfterHeader(nested);
        True(ProtoIds.CurrentRemap == null, "closing nested preview cannot resume outer load");
        SaveRuntimePatches.RestoreAfterHeader(scope);
        True(ReferenceEquals(map, ProtoIds.CurrentRemap), "resume load");
        BuildBarSave.Apply(new Dictionary<BuildBarSlot, int> { [new(1, 1, 1)] = 8061, [new(1, 1, 2)] = 0 });
        Equal(targetItem, DspCore.BuildBar.GetPlayerOverrides()[new(1, 1, 1)], "player override");
        SaveRuntime.OnPostLoad();
        ProtoIdLoadContext.Notify();
        SequenceEqual(new[] { "post", "remap", "after" }, events, "notification order");
        True(ProtoIds.CurrentRemap == null, "finalized");
        Reject<InvalidOperationException>(() => mod.Save.ActivateLegacyProtoIds("old"));
        True(SaveRuntime.OnPreLoad("different") && ProtoIds.CurrentRemap == null, "legacy does not leak");
        SaveRuntime.OnPostLoad();
        Equal(0, handler.Value, "unrelated world clears legacy state");
        SequenceEqual(new[] { "post", "remap", "after", "after" }, events, "no remap notification for an unrelated world");
        ProtoIdLoadContext.Unavailable = "test guard";
    }

    private static void LegacyBuildingRules()
    {
        DspCore.ProtoRegistration.Data("owner", data =>
        {
            data.RegisterItem(new ProtoStableId("tower", 9100, ["old-tower"]), new ItemProto());
            data.RegisterModel(new ProtoStableId("tower", 1100) { RangeLength = 2 }, new ModelProto());
            DspCore.ProtoRegistration.Register(typeof(ModelProto), new ModelProto { ID = 1101 }, "owner", kind: ProtoKind.Model);
            data.RegisterModel(new ProtoStableId("vehicle", 1200), new ModelProto());
            data.RegisterLegacyBuildingModel("tower", "tower", 1100, "same");
            data.RegisterLegacyId(ProtoKind.Model, "vehicle", 1100, "global");
            data.RegisterLegacyBuildingModel("tower", "tower", 651, "moved");
            data.RegisterLegacyBuildingModel("old-tower", "tower", 651, "repeat");
            data.RegisterLegacyId(ProtoKind.Item, "tower", 8061, "old-item");
            data.RegisterLegacyBuildingModel("tower", "vehicle", 652, "conflict");
            data.RegisterLegacyBuildingModel("tower", "tower", 2047, "overflow");
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        False(DspCore.Errors.Reports.Any(), "legacy rule setup");
        var alias = ProtoIds.Resolve(new ProtoIdSnapshot([new(ProtoKind.Item, "owner", "old-tower", 8061)]));
        Equal(9100, alias.MapItem(8061), "old item resolves before planning");
        Equal(8061, alias.Saved.Entries.Single().RuntimeId, "alias resolution retains the original building item ID");
        static ProtoIdRemapTable Plan(ProtoIdRemapTable? initial, params string[] migrations)
        {
            ProtoIdRemapPlanner.Start();
            foreach (var migration in migrations) DspCore.Bind("owner", ModKind.Standard).Save.ActivateLegacyProtoIds(migration);
            return ProtoIdRemapPlanner.Finish(initial)!;
        }
        static int Building(ProtoIdRemapTable map, int item, int model) =>
            map.TryMapBuildingModel(item, model, out int result) ? result : -1;

        False(Plan(null, "same").HasChanges, "identity-only rules do not trigger remap hooks");
        var shield = Plan(null, "global", "same");
        var moved = Plan(null, "moved");
        var renamed = Plan(alias, "moved");
        Reject<InvalidDataException>(() => Plan(null, "moved", "conflict"));
        Equal(1100, Building(Plan(null, "repeat", "moved"), 9100, 651), "same target across migrations");
        Equal((1100, 1200, 1200, 1101, 1100, 651),
            (Building(shield, 9100, 1100), Building(shield, 1001, 1100), shield.MapModel(1100),
             Building(moved, 9100, 652), Building(renamed, 8061, 651), Building(renamed, 9100, 651)),
            "scoped precedence, vanilla control, variant and original item ID");
        var merged = Plan(alias, "old-item", "moved", "repeat");
        Equal(1101, Building(merged, 8061, 652), "identical targets merge across aliases and migrations");
        Equal("old-tower", merged.Saved.Entries.Single().StableKey, "preserve source snapshot");
        Reject<InvalidDataException>(() => Plan(null, "overflow"));
        Reject<InvalidDataException>(() => Plan(null, "conflict", "moved"));
        var retry = Plan(null, "moved");
        Equal((650, 1100, 1101, 653), (Building(retry, 9100, 650), Building(retry, 9100, 651),
            Building(retry, 9100, 652), Building(retry, 9100, 653)), "retry after conflict moves only the declared span");
    }

    private static void LegacyInspectionFailures()
    {
        DspCore.ProtoRegistration.Data("owner", data =>
        {
            data.CreateItem(new ProtoStableId("machine", 9100));
            data.RegisterLegacyId(ProtoKind.Item, "machine", 8061, "old");
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        WriteLegacy("early", ("a", 1), ("old-key", 72));
        WriteLegacy("late", ("z", 1), ("old-key", 72));
        WriteLegacy("before", ("old-key", 0));
        WriteLegacy("after", ("old-key", 1));
        var owner = new CounterHandler { Value = 42 };
        var mod = DspCore.Bind("owner", ModKind.Standard);
        mod.Save.Register(owner, options =>
        {
            options.LoadOrder = CoreLoadOrder.Preload;
            options.LegacyDspModSaveImport = new(owner.Import)
            {
                FileKey = "old-key",
                BeforeGameImport = reader =>
                {
                    int version = reader.ReadInt32();
                    if (version != 0) mod.Save.ActivateLegacyProtoIds("old");
                    if (version != 72) throw new InvalidDataException();
                }
            };
        });
        foreach (string id in new[] { "a", "z" })
            DspCore.Bind(id, ModKind.Standard).Save.Register(new CounterHandler(), options =>
            {
                options.LoadOrder = CoreLoadOrder.Preload;
                options.LegacyDspModSaveImport = new(_ => throw new InvalidOperationException())
                {
                    BeforeGameImport = _ => throw new InvalidDataException()
                };
            });
        Lifecycle.OnBeforeLoad(name => { if (name == "duplicate") mod.Save.ActivateLegacyProtoIds("old"); });
        Lifecycle.OnBeforeLoad(name =>
        {
            if (name is "duplicate" or "lifecycle" or "unrelated") mod.Save.ActivateLegacyProtoIds("old");
            if (name is "duplicate" or "lifecycle") throw new InvalidDataException();
        });
        Lifecycle.OnBeforeLoad(name => { if (name == "unrelated") throw new InvalidDataException(); });
        var guard = ProtoIdLoadContext.Unavailable;
        ProtoIdLoadContext.Unavailable = null;
        try
        {
            bool Load(string name)
            {
                bool result = true;
                bool run = SaveRuntimePatches.PreLoadCurrentGame(name, ref result, out var attempt);
                Equal(run, result, "blocked load returns false");
                if (!run) Equal((72, 2), (owner.Value, owner.Imports), "inspection failure leaves last loaded state intact");
                if (!run) True(ProtoIdSaveRuntime.Pending == null && ProtoIds.CurrentRemap == null, "failed load cleanup");
                else if (name is "early" or "late" or "unrelated") Equal(9100, ProtoIds.CurrentRemap?.MapItem(8061) ?? 0, "active owner mapping");
                else if (name == "plain") True(ProtoIds.CurrentRemap == null, "next load isolated");
                result = false;
                SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, ref result, null);
                return run;
            }
            SequenceEqual(new[] { true, true, false, false, false, false, true, true },
                new[] { Load("early"), Load("late"), Load("before"), Load("after"), Load("lifecycle"), Load("duplicate"), Load("unrelated"), Load("plain") },
                "unrelated order, owner before/after activation, lifecycle and next load");
            Equal(2, owner.Imports, "only successful inspections reach preload");
        }
        finally { ProtoIdLoadContext.Unavailable = guard; }
    }
}
