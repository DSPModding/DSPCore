using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void AutoProtoRemapTests()
    {
        var text = new TextSchema();
        int migrations = 0;
        var handler = new AutoSaveHandler<TextSchema>("text", text, 1, (_, _) => migrations++, null);
        void CheckDamagedField(string tag, Action<BinaryWriter> write)
        {
            text.Map["stale"] = 5;
            text.Seen.Add("stale");
            var bytes = NamedSaveBuild(w =>
            {
                w.Write(1);
                w.WriteBlocks((tag, write), ("names", b => { b.Write(1); b.Write("ok"); }));
            });
            using var reader = new BinaryReader(new MemoryStream(bytes));
            handler.Import(reader);
            Equal(0, migrations, $"{tag} damage skips migration");
            Equal((0, 0, "ok"), (text.Map.Count, text.Seen.Count, text.Names.Single()), "only the damaged collection stays at defaults");
        }
        CheckDamagedField("map", b => { b.Write(2); b.Write("a"); b.Write(1); b.Write("A"); b.Write(2); });
        CheckDamagedField("seen", b => { b.Write(2); b.Write("a"); b.Write("A"); });
        CheckDamagedField("map", b => { b.Write(1); b.Write((ushort)0x0080); b.Write(1); });
        Equal(3, DspCore.Errors.Reports.OfType<InvalidDataException>().Count(), "duplicate entries and null keys are data errors");

        var mod = DspCore.Bind("mod.auto", ModKind.Standard);
        NamedSaveExpect<InvalidOperationException>(() => mod.Save.RegisterAuto<WrongProtoType>(), "only integer ID fields may be marked");
        NamedSaveExpect<InvalidOperationException>(() => mod.Save.RegisterAuto<WrongProtoSide>(), "dictionary markers require a dictionary");
        NamedSaveExpect<InvalidOperationException>(() => mod.Save.RegisterAuto<WrongProtoKind>(), "unknown proto kind");
        NamedSaveExpect<InvalidOperationException>(() => mod.Save.RegisterAuto<MissingSaveTag>(), "a proto marker requires a save tag");

        var observed = new List<(int Version, int Item, int Nested)>();
        var state = mod.Save.RegisterAuto<AutoProtoState>(options =>
        {
            options.Version = 2;
            options.Migrate = (v, s) => observed.Add((v, s.Item, s.Children.FirstOrDefault()?.Item ?? 0));
        });
        var global = new AutoProtoState();
        var localHandler = Saves.GetAll().Single(r => r.ModGuid == "mod.auto").Handler;
        var globalHandler = new AutoSaveHandler<AutoProtoState>(mod.Guid, global, 1, null, null, remapProtoIds: false);
        var comparer = state.Seen.Comparer;
        state.Item = 9100;
        state.Count = 9100;
        state.Ids = [9100, 9101, 0, -1, 1001];
        state.Optional = [null, 9100, 9100];
        state.Seen.Add(9100);
        state.Counts.Add(9100, 9100);
        state.Counts.Add(9101, 11);
        state.Recipes.Add("Line", [9100]);
        state.Recipes.Add("", [9100]);
        state.Pairs.Add(9100, 9100);
        state.Pairs.Add(9101, 1001);
        state.Children.Add(new AutoProtoChild { Item = 9100 });
        byte[] original = NamedSaveBuild(localHandler.Export);
        static void Load(ICoreSaveHandler target, byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            target.Import(reader);
        }
        static ProtoIdSnapshot Snapshot(int first, int second, int recipe) => new(new ProtoIdEntry[]
        {
            new(ProtoKind.Item, "a", "first", first), new(ProtoKind.Item, "b", "second", second),
            new(ProtoKind.Recipe, "a", "recipe", recipe)
        });
        var previous = ProtoIdLoadContext.Current;
        try
        {
            ProtoIdLoadContext.Current = new ProtoIdRemapTable(Snapshot(9100, 9101, 9100), Snapshot(9101, 9100, 9200));
            SequenceEqual(original, NamedSaveBuild(localHandler.Export), "active mapping never changes exported bytes");
            Load(localHandler, original);
            Equal((2, 9101, 9101), observed.Single(), "migration sees both remapped IDs exactly once");
            Equal(9100, state.Count, "an ordinary number matching a saved ID stays unchanged");
            SequenceEqual(new[] { 9101, 9100, 0, -1, 1001 }, state.Ids, "swap, sentinels and unmanaged item");
            SequenceEqual(new int?[] { null, 9101, 9101 }, state.Optional, "list preserves null and duplicates");
            True(ReferenceEquals(comparer, state.Seen.Comparer) && state.Seen.Single() == 9101, "set keeps its comparer");
            Equal((9100, 11), (state.Counts[9101], state.Counts[9100]), "keys swap without changing quantities");
            Equal((9200, 9200), (state.Recipes["LINE"].Single(), state.Recipes[""].Single()), "value-only lists retain case folding and empty keys");
            Equal((9200, 1001), (state.Pairs[9101], state.Pairs[9100]), "swap keys while moving only the managed recipe");
            var migrated = NamedSaveBuild(localHandler.Export);
            Load(globalHandler, original);
            Equal((9100, 9100), (global.Item, global.Children.Single().Item), "global state ignores an active world mapping");

            Equal((9100, 1001), (global.Pairs[9100], global.Pairs[9101]), "global dictionary stays raw");
            ProtoIdLoadContext.Current = null;
            Load(localHandler, migrated);
            Equal((2, 9101, 9101), observed.Last(), "reopening in the new profile retains converted IDs");
            Equal((9200, 1001), (state.Pairs[9101], state.Pairs[9100]), "converted keys survive the next save");
            ProtoIdLoadContext.Current = new ProtoIdRemapTable(Snapshot(9100, 9101, 9100), Snapshot(9101, 9100, 9200));
            var old = NamedSaveBuild(w =>
            {
                w.Write(1);
                w.WriteBlocks(("count", b => b.Write(9100)), ("ids", b => { b.Write(1); b.Write(9100); }));
            });
            Load(localHandler, old);
            Equal((1, 9100, 0), observed.Last(), "absent ID keeps its local default during old-format migration");
            Equal((9100, 9101), (state.Count, state.Ids.Single()), "old-format bytes map only the marked field");
            Equal((0, 0, 0), (state.Children.Count, state.Pairs.Count, state.Recipes.Count), "old save inherits no previous world collections");
            var collision = NamedSaveBuild(w =>
            {
                w.Write(1);
                w.WriteBlocks(("counts", b => { b.Write(2); b.Write(9100); b.Write(7); b.Write(9200); b.Write(8); }));
            });
            ProtoIdLoadContext.Current = new ProtoIdRemapTable(Snapshot(9100, 9101, 9100), Snapshot(9200, 9101, 9100));
            NamedSaveExpect<SaveImportRejectedException>(() => Load(localHandler, collision), "remapped key cannot overwrite an unmanaged key");
            Equal(0, state.Counts.Count, "no partial dictionary");
            var setCollision = NamedSaveBuild(w =>
            {
                w.Write(1);
                w.WriteBlocks(("seen", b => { b.Write(2); b.Write(9200); b.Write(9100); }));
            });
            NamedSaveExpect<SaveImportRejectedException>(() => Load(localHandler, setCollision), "remapped set cannot silently merge members");
            Equal(0, state.Seen.Count, "no partial set");
            state.Children.Add(new AutoProtoChild { Item = 9100 });
            state.Children.Add(new AutoProtoChild { Item = 9200 });
            var nestedCollision = NamedSaveBuild(localHandler.Export);
            NamedSaveExpect<SaveImportRejectedException>(() => Load(localHandler, nestedCollision), "nested IDs contribute to set equality");
            Equal(0, state.Children.Count, "no partially merged nested objects");
            ProtoIdLoadContext.Current = new ProtoIdRemapTable(Snapshot(9100, 9101, 9100),
                new ProtoIdSnapshot(new[] { new ProtoIdEntry(ProtoKind.Item, "b", "second", 9200) }));
            NamedSaveExpect<SaveImportRejectedException>(() => Load(localHandler, old), "missing managed ID cannot be silently zeroed");
            Equal(3, observed.Count, "collisions and missing managed IDs skip migration");
            ProtoIdLoadContext.Current = null;
            Load(localHandler, original);
            Equal((2, 9100, 9100), observed.Last(), "retry without a mapping reads raw IDs");
            SequenceEqual(original, NamedSaveBuild(localHandler.Export), "unchanged schema round trip");
        }
        finally { ProtoIdLoadContext.Current = previous; }
    }

    private sealed class AutoProtoState
    {
        [CoreSaveField("item"), CoreSaveProtoId(ProtoKind.Item)] public int Item { get; set; } = 9100;
        [CoreSaveField("count")] public int Count;
        [CoreSaveField("ids"), CoreSaveProtoId(ProtoKind.Item)] public int[] Ids = [];
        [CoreSaveField("optional"), CoreSaveProtoId(ProtoKind.Item)] public List<int?> Optional = new();
        [CoreSaveField("seen"), CoreSaveProtoId(ProtoKind.Item)] public HashSet<int> Seen = new(new AutoIdComparer());
        [CoreSaveField("counts"), CoreSaveProtoKey(ProtoKind.Item)] public Dictionary<int, int> Counts = new();
        [CoreSaveField("recipes"), CoreSaveProtoValue(ProtoKind.Recipe)] public Dictionary<string, List<int>> Recipes = new(StringComparer.OrdinalIgnoreCase);
        [CoreSaveField("pairs"), CoreSaveProtoKey(ProtoKind.Item), CoreSaveProtoValue(ProtoKind.Recipe)] public Dictionary<int, int> Pairs = new();
        [CoreSaveField("children")] public HashSet<AutoProtoChild> Children = new();
    }

    private sealed class AutoIdComparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x == y;
        public int GetHashCode(int obj) => obj;
    }

    private sealed record AutoProtoChild
    {
        [CoreSaveField("item"), CoreSaveProtoId(ProtoKind.Item)] public int Item;
    }

    private sealed class WrongProtoType
    {
        [CoreSaveField("id"), CoreSaveProtoId(ProtoKind.Item)] public string Id { get; set; } = "";
    }

    private sealed class WrongProtoSide
    {
        [CoreSaveField("id"), CoreSaveProtoKey(ProtoKind.Item)] public int Id { get; set; }
    }

    private sealed class WrongProtoKind
    {
        [CoreSaveField("id"), CoreSaveProtoId(ProtoKind.Unknown)] public int Id { get; set; }
    }

    private sealed class MissingSaveTag
    {
        [CoreSaveField("count")] public int Count { get; set; }
        [CoreSaveProtoId(ProtoKind.Item)] public int Id { get; set; }
    }
}
