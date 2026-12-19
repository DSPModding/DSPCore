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
        var moved = RemapCollections.Indexed(indices, 12000, map.MapItem);
        Equal((8, 3, 0), (moved[9001], moved[9002], moved[9003]), "sparse product/traffic slots");
        Equal(3, indices[9001], "source untouched");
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
        Saves.Register("owner", handler, legacyDspModSaveImport: new(r => { events.Add("post"); handler.Import(r); })
        {
            BeforeGameImport = r => { if (r.ReadInt32() == 72) Saves.ActivateLegacyProtoIds("owner", "old"); }
        });
        Saves.OnProtoIdsRemapped("owner", _ => events.Add("replaced"));
        Saves.OnProtoIdsRemapped("owner", table => events.Add(ReferenceEquals(table, Saves.CurrentProtoIdRemap) ? "remap" : "wrong"));
        Lifecycle.OnAfterLoad(() => events.Add("after"));
        True(SaveRuntime.OnPreLoad("origin"), "recognized old format");
        var map = Saves.CurrentProtoIdRemap!;
        Equal(targetItem, map.MapItem(8061), "old item");
        True(map.TryMapBuildingModel(8061, 651, out int id) && id == targetModel, "scoped building");
        True(map.TryMapBuildingModel(1001, 651, out id) && id == 651 && map.MapModel(651) == 651, "vehicle untouched");
        SaveRuntimePatches.SuspendForHeader(out var scope);
        True(Saves.CurrentProtoIdRemap == null, "header isolation");
        SaveRuntimePatches.RestoreAfterHeader(scope);
        True(ReferenceEquals(map, Saves.CurrentProtoIdRemap), "resume load");
        BuildBarSave.Apply(new Dictionary<BuildBarSlot, int> { [new(1, 1, 1)] = 8061, [new(1, 1, 2)] = 0 });
        Equal(targetItem, DspCore.BuildBar.GetPlayerOverrides()[new(1, 1, 1)], "player override");
        SaveRuntime.OnPostLoad();
        ProtoIdLoadContext.Notify();
        SequenceEqual(new[] { "post", "remap", "after" }, events, "notification order");
        True(Saves.CurrentProtoIdRemap == null, "finalized");
        Reject<InvalidOperationException>(() => Saves.ActivateLegacyProtoIds("owner", "old"));
        True(SaveRuntime.OnPreLoad("different") && Saves.CurrentProtoIdRemap == null, "legacy does not leak");
        SaveRuntimePatches.FinalizeLoadCurrentGame();
        ProtoIdLoadContext.Unavailable = "test guard";
    }
}
