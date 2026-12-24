using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DSPCore;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void SidecarLoadFailures()
    {
        var root = GameConfig.gameSaveFolder;
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "slot.dspcore");
        var pre = new CounterHandler { Value = 12 };
        var post = new CounterHandler { Value = 34 };
        DspCore.Saves.Register("a", pre, CoreLoadOrder.Preload);
        NamedSaveExpect<ArgumentException>(() => DspCore.Saves.Register(new string('界', 342), post), "sidecar GUID limit counts UTF-8 bytes");
        var snapshot = DspCore.Saves.GetAll();
        DspCore.Saves.Register("b", post);
        Equal(1, snapshot.Count, "save registration snapshot remains stable");
        var completions = 0;
        Lifecycle.OnAfterLoad(() => completions++);
        SaveRuntime.OnSave("slot");
        pre.Value = post.Value = -1;
        bool result = false;
        True(SaveRuntimePatches.PreLoadCurrentGame("slot", ref result, out var attempt), "valid sidecar accepted");
        Equal(12, pre.Value, "preload imports first");
        SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, ref result, null);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        Equal(-1, post.Value, "failed load skips postload");
        Equal(0, completions, "failed load never raises after-load");
        SaveRuntimePatches.GameDataNewGame(new GameData(), false);
        Equal(12, pre.Value, "failed new game preserves previous state");

        using (var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite))
        using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
        using (var writer = new BinaryWriter(stream))
        {
            stream.Position = 12;
            Equal("a", reader.ReadString(), "first header belongs to preload");
            stream.Position += sizeof(long);
            writer.Write(long.MaxValue);
        }

        False(SaveRuntime.OnPreLoad("slot"), "directory ranges are validated before callbacks");
        Equal(12, pre.Value, "invalid offsets preserve preload");
        Equal(-1, post.Value, "invalid directory imports no neighbor");
        Equal(0, completions, "invalid directory raises no success event");
        True(DspCore.Errors.Reports.Any(error => error is InvalidDataException), "invalid range reported before allocation");

        pre.Value = post.Value = 88;
        File.WriteAllBytes(path, new byte[] { 0 });
        False(SaveRuntime.OnPreLoad("slot"), "malformed header blocks load even without a footer");
        Equal(88, pre.Value, "corrupt header preserves preload");
        Equal(88, post.Value, "corrupt header preserves postload");
        SaveRuntime.OnSave("slot");
        var valid = File.ReadAllBytes(path);
        pre.FailExport = true;
        post.Value = 9;
        SaveRuntime.OnSave("slot");
        SequenceEqual(valid, File.ReadAllBytes(path), "export error preserves previous complete sidecar");
        pre.Value = 77;
        post.FailImport = true;
        True(SaveRuntime.OnPreLoad("slot"), "previous save remains readable");
        SaveRuntime.OnPostLoad();
        Equal(88, pre.Value, "previous preload survives failed export");
        Equal(0, post.Value, "failed import resets partial state");

        post.FailImport = false;
        LoadSlot("slot");
        Equal((88, 88, 3, 2, 2), (pre.Value, post.Value, pre.Imports, post.Imports, completions), "retry imports original blocks once per accepted phase");
        var other = Path.Combine(root, "other.dspcore");
        File.WriteAllBytes(other, valid);
        var entry = new UIGameSaveEntry { saveName = "slot" };
        SaveRuntimePatches.PreDeleteSaveFile(entry, out var name);
        True(File.Exists(path), "prefix preserves sidecar until vanilla delete succeeds");
        entry.saveName = "other";
        SaveRuntimePatches.PostDeleteSaveFile(name);
        False(File.Exists(path), "postfix deletes original slot after UI refresh");
        SequenceEqual(valid, File.ReadAllBytes(other), "a recycled UI row cannot delete the newly displayed slot");
    }

    private static void SaveFileRecovery()
    {
        var root = GameConfig.gameSaveFolder;
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "old.dspcore");
        File.WriteAllText(path, "previous");
        try
        {
            SaveRuntime.WriteAtomically(path, file =>
            {
                file.WriteByte(1);
                throw new IOException("Interrupted write");
            });
            throw new InvalidOperationException("Expected interrupted write to fail.");
        }
        catch (IOException) { }
        Equal("previous", File.ReadAllText(path), "interrupted write preserves previous file");
        Equal(0, Directory.GetFiles(root, "*.tmp").Length, "no temporary output on failure");
        SaveRuntime.WriteAtomically(path, file => file.WriteByte(9));
        Equal((byte)9, File.ReadAllBytes(path).Single(), "completed write replaces previous file");

        string Slot(string name) => Path.Combine(root, name + ".dspcore");
        File.WriteAllText(Slot(GameSave.AutoSaveTmp), "new");
        File.WriteAllText(Slot(GameSave.AutoSave0), "first");
        File.WriteAllText(Slot(GameSave.AutoSave3), "obsolete");
        File.WriteAllText(GameSave.SavePath(GameSave.AutoSaveTmp), "game-new");
        File.WriteAllText(GameSave.SavePath(GameSave.AutoSave0), "game-first");
        True(SaveRuntime.RotateAutoSave(true), "rotate both files");
        Equal("game-first", File.ReadAllText(GameSave.SavePath(GameSave.AutoSave1)), "matching old game moved with sidecar");
        Equal("new", File.ReadAllText(Slot(GameSave.AutoSave0)), "latest autosave");
        Equal("first", File.ReadAllText(Slot(GameSave.AutoSave1)), "previous autosave");
        False(File.Exists(Slot(GameSave.AutoSave3)), "missing predecessor clears stale sidecar");

        static bool Save(bool success, string slot)
        {
            SaveRuntimePatches.BeforeSaveCurrentGame(slot, out var previous);
            try
            {
                using (var file = SaveRuntimePatches.OpenSave(GameSave.SavePath(slot), FileMode.Create, FileAccess.Write, FileShare.None))
                    file.WriteByte(42);
                SaveRuntimePatches.SaveCurrentGame(ref success, slot);
                return success;
            }
            finally { SaveRuntimePatches.EndSave(previous); }
        }
        var game = GameSave.SavePath("old");
        File.WriteAllBytes(game, [7]);
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            False(Save(true, "old"), "locked sidecar fails vanilla save");
        Equal((byte)7, File.ReadAllBytes(game).Single(), "old vanilla slot is intact");
        using (File.Open(game, FileMode.Open, FileAccess.Read, FileShare.None))
            False(Save(true, "old"), "locked vanilla file rolls back sidecar");
        False(Save(false, "old"), "failed vanilla writes do not commit");
        Equal((byte)9, File.ReadAllBytes(path).Single(), "failed vanilla overwrite leaves the old sidecar untouched");
        True(Save(true, "old"), "unlocked retry commits");
        SequenceEqual(new byte[] { 42 }, File.ReadAllBytes(game), "retry replaces the failed vanilla write");
        File.WriteAllText(Slot(GameSave.AutoSaveTmp), "stale");
        Save(false, GameSave.AutoSaveTmp);
        False(SaveRuntime.RotateAutoSave(false), "failed vanilla save cannot rotate");
        Equal("stale", File.ReadAllText(Slot(GameSave.AutoSaveTmp)), "failed autosave preserves temporary slot");
        Equal("new", File.ReadAllText(Slot(GameSave.AutoSave0)), "failed autosave never rotates");
        Save(true, GameSave.AutoSaveTmp);
        True(SaveRuntime.RotateAutoSave(true), "successful empty save rotates");
        False(File.Exists(path) || File.Exists(Slot(GameSave.AutoSave0)), "empty saves discard old manual and temporary sidecars");
        Equal("new", File.ReadAllText(Slot(GameSave.AutoSave1)), "non-empty autosave still shifts down");
        File.WriteAllText(GameSave.SavePath(GameSave.AutoSaveTmp), "next");
        using (File.Open(Slot(GameSave.AutoSave1), FileMode.Open, FileAccess.Read, FileShare.None))
            False(SaveRuntime.RotateAutoSave(true), "late error rolls back earlier moves");
        Equal("new", File.ReadAllText(Slot(GameSave.AutoSave1)), "original sidecar restored");
        Equal("game-new", File.ReadAllText(GameSave.SavePath(GameSave.AutoSave1)), "original game restored");
        Equal("game-first", File.ReadAllText(GameSave.SavePath(GameSave.AutoSave2)), "previously moved game rolled back");
        File.WriteAllText(Slot(GameSave.AutoSave3), "locked");
        using (File.Open(Slot(GameSave.AutoSave3), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            File.WriteAllText(GameSave.SavePath(GameSave.AutoSaveTmp), "next");
            False(SaveRuntime.RotateAutoSave(true), "locked oldest file stops rotation");
            True(DspCore.Errors.Reports.Any(error => error is IOException), "rotation I/O error is isolated");
        }
        True(SaveRuntime.RotateAutoSave(true), "unlock permits retry of the entire rotation");
        Equal("next", File.ReadAllText(GameSave.SavePath(GameSave.AutoSave0)), "retry installs newest game");
        Equal("game-new", File.ReadAllText(GameSave.SavePath(GameSave.AutoSave2)), "older game moves just once");
        Equal("new", File.ReadAllText(Slot(GameSave.AutoSave2)), "paired sidecar follows its own game");
        Equal("first", File.ReadAllText(Slot(GameSave.AutoSave3)), "oldest surviving sidecar replaces stale slot");
    }

    private static void OptionalSidecarBlocks()
    {
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        var path = Path.ChangeExtension(GameSave.SavePath("slot"), ".dspcore");
        StableProtoIdRuntime.Initialize();
        EntityLifecycleRuntime.Initialize();
        PlanetLifecycleRuntime.Initialize();
        GalaxyLifecycleRuntime.Initialize();
        var delivery = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
        DspCore.Bind("DSPCore.PendingPlayerDeliveries", ModKind.Standard).Save.Register(delivery);
        DspCore.Bind("DSPCore.BuildBar", ModKind.Standard).Save.Register(new BuildBarSaveHandler());
        GalaxyLifecycleRuntime.EnsureGalaxy(new GalaxyData { stars = [new StarData { id = 1 }] });
        StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Item, "mod.a", new ProtoStableId("pending", 9031), 0, []);
        SaveRuntime.OnSave("slot");
        False(File.Exists(path), "inactive IDs and empty star buckets must not create a sidecar");

        var exports = 0;
        long imported = -1;
        var resets = 0;
        DspCore.Bind("mod.a", ModKind.Standard).Save.Register(_ => exports++, r => imported = r.BaseStream.Length, o => o.IntoOtherSave = () => resets++);
        var neighbor = new CounterHandler { Value = 31 };
        DspCore.Bind("mod.b", ModKind.Standard).Save.Register(neighbor);
        SaveRuntime.OnSave("slot");
        Equal(1, exports, "zero-byte exporter runs once");
        Equal(2, BitConverter.ToInt32(File.ReadAllBytes(path), 8), "only third-party handlers occupy directory slots");
        neighbor.Value = 0;
        True(SaveRuntime.OnPreLoad("slot"), "empty payload accepted");
        SaveRuntime.OnPostLoad();
        Equal(0L, imported, "successful empty export gets an import, not a reset");
        Equal(0, resets, "no missing-block fallback");
        Equal(31, neighbor.Value, "neighbor still imports");
        imported = -1;
        LoadSlot("missing");
        Equal((-1L, 1, 0), (imported, resets, neighbor.Value), "absent world resets both owners instead of replaying a zero-byte import");
        LoadSlot("slot");
        Equal((0L, 1, 31), (imported, resets, neighbor.Value), "returning to the world restores both blocks");
        DspCore.Saves.Remove("mod.a");
        DspCore.Saves.Remove("mod.b");
        SaveRuntime.OnSave("slot");
        False(File.Exists(path), "overwrites do not revive old registrations");

        var queued = NamedSaveBuild(w =>
        {
            w.Write(1); w.Write(1); w.Write("player"); w.Write(1101); w.Write(30); w.Write(12);
        });
        using (var reader = new BinaryReader(new MemoryStream(queued))) delivery.Import(reader);
        var migrated = NamedSaveBuild(delivery.Export);
        Equal(2, BitConverter.ToInt32(migrated, 0), "legacy deliveries migrate to tokenized format");
        SequenceEqual(queued[4..], migrated[4..^8], "migration retains key, item, count and spray");
        True(BitConverter.ToInt64(migrated, migrated.Length - 8) < 0, "migration assigns a delivery token");
        SaveRuntime.OnSave(GameSave.AutoSaveTmp);
        File.WriteAllText(GameSave.SavePath(GameSave.AutoSaveTmp), "live");
        True(SaveRuntime.RotateAutoSave(true), "delivery autosave rotates");
        delivery.IntoOtherSave();
        SaveRuntime.OnSave(GameSave.AutoSaveTmp);
        File.WriteAllText(GameSave.SavePath(GameSave.AutoSaveTmp), "live");
        True(SaveRuntime.RotateAutoSave(true), "delivery autosave rotates");
        False(File.Exists(Path.ChangeExtension(GameSave.SavePath(GameSave.AutoSave0), ".dspcore")), "drained queue leaves newest slot empty");
        True(SaveRuntime.OnPreLoad(GameSave.AutoSave1), "previous autosave loads");
        SaveRuntime.OnPostLoad();
        SequenceEqual(migrated, NamedSaveBuild(delivery.Export), "rotated delivery retains key, item, count, spray and token");
        delivery.IntoOtherSave();
    }

    private static void BuildBarOptionalSave()
    {
        DspCore.Bind("DSPCore.BuildBar", ModKind.Standard).Save.Register(new BuildBarSaveHandler());
        var dir = Directory.CreateDirectory(Path.Combine(GameConfig.gameSaveFolder, "RebindBuildBar"));
        var config = Path.Combine(dir.FullName, "CustomBarBind.cfg");
        var path = Path.ChangeExtension(GameSave.SavePath("slot"), ".dspcore");
        var slot = new BuildBarSlot(1, 1, 1);
        void Load()
        {
            True(SaveRuntime.OnPreLoad("slot"), "BuildBar slot loads");
            SaveRuntime.OnPostLoad();
        }

        File.WriteAllText(config, "[BuildBarBinds]\n101 = 1001");
        Load();
        Equal(1001, DspCore.BuildBar.GetPlayerOverrides()[slot], "missing block imports legacy binding");
        True(BuildBar.ClearPlayerOverride(slot), "player returns to default");
        SaveRuntime.OnSave("slot");
        Load();
        Equal(0, DspCore.BuildBar.GetPlayerOverrides().Count, "valid empty block prevents legacy resurrection");
        File.WriteAllText(config, "[BuildBarBinds]\n101 = 1002");
        True(SaveRuntime.OnPreLoad("other"), "world without a native block can still import legacy bindings");
        SaveRuntime.OnPostLoad();
        Equal(1002, DspCore.BuildBar.GetPlayerOverrides()[slot], "reset in one world does not suppress legacy fallback elsewhere");
        Load();
        Equal(0, DspCore.BuildBar.GetPlayerOverrides().Count, "switching back restores explicit reset despite changed legacy file");
        var neighbor = new CounterHandler { Value = 17 };
        DspCore.Bind("mod.neighbor", ModKind.Standard).Save.Register(neighbor);
        using (File.Open(config, FileMode.Open, FileAccess.Read, FileShare.None)) SaveRuntime.OnSave("slot");
        neighbor.Value = 0;
        Load();
        Equal(17, neighbor.Value, "locked legacy configuration cannot prevent neighbor saves");
        Equal(0, DspCore.BuildBar.GetPlayerOverrides().Count, "locked config cannot undo reset");
        DspCore.Saves.Remove("mod.neighbor");
        File.WriteAllText(config, "[other]\n101 = 1001\n[BuildBarBinds]\n100 = 1001\n101 = -1");
        True(BuildBar.SetPlayerOverride(slot, 0), "player explicitly empties slot");
        SaveRuntime.OnSave("slot");
        DspCore.BuildBar.ClearPlayerOverrides();
        Load();
        Equal(0, DspCore.BuildBar.GetPlayerOverrides()[slot], "zero is an override even without legacy bindings");
        BuildBar.ClearPlayerOverride(slot);
        SaveRuntime.OnSave("slot");
        False(File.Exists(path), "invalid or unrelated config does not force an empty sidecar");
    }

    private static void GlobalSaveRetention()
    {
        GlobalSaveRuntime.Initialize();
        var rejected = System.Threading.Tasks.Task.Run(() =>
        {
            try { DspCore.GlobalSaves.Register("wrong-thread", new CounterHandler()); }
            catch (InvalidOperationException) { return true; }
            return false;
        }).GetAwaiter().GetResult();
        True(rejected && !Saves.GetGlobalAll().Any(r => r.ModGuid == "wrong-thread"), "background registration fails before changing global state");
        var first = new CounterHandler();
        var second = new CounterHandler();
        DspCore.GlobalSaves.Register("first", first);
        DspCore.GlobalSaves.Register("second", second);
        first.Value = 9;
        second.Value = 22;
        GlobalSaveRuntime.Save();
        second.Value = 0;
        var firstMod = DspCore.Bind("first", ModKind.Standard);
        first.AfterImport = () => { first.Value = 14; DspCore.SaveGlobal(); DspCore.SaveGlobal(); };
        GlobalSaveRuntime.Initialize();
        Equal(22, second.Value, "saving during first import cannot overwrite second block");
        first.AfterImport = null;
        second.Value = -1;
        GlobalSaveRuntime.Initialize();
        Equal(22, second.Value, "second block survives disk reload");
        Equal((2, 2), (first.Imports, second.Imports), "deferred saves do not recursively reimport either owner");
        Equal(14, first.Value, "deferred save actually persisted changes made during import");
        first.Value = 9;
        GlobalSaveRuntime.Save();
        DspCore.GlobalSaves.Remove("first");
        second.FailExport = true;
        first.Value = second.Value = 0;
        GlobalSaveRuntime.Save();
        int imports = first.Imports;
        DspCore.GlobalSaves.Register(" first ", first);
        Equal(9, first.Value, "direct late registration restores stored data immediately");
        Equal(imports + 1, first.Imports, "direct registration binds once");
        firstMod.GlobalSave.Register(first);
        Equal(imports + 2, first.Imports, "short registration also binds once");
        False(DspCore.GlobalSaves.Remove(null!), "null removal is a miss");
        GlobalSaveRuntime.Initialize();
        Equal(9, first.Value, "temporarily missing mod retains last good block");
        Equal(22, second.Value, "failed exporter retains last good block");
        first.FailImport = true;
        GlobalSaveRuntime.Initialize();
        second.FailExport = false;
        second.Value = 45;
        GlobalSaveRuntime.Save();
        first.FailImport = false;
        GlobalSaveRuntime.Initialize();
        Equal(9, first.Value, "failed importer cannot overwrite its own block with defaults");
        Equal(45, second.Value, "other blocks remain writable");

        var path = GlobalSaveRuntime.CreateOverview().Path;
        var valid = File.ReadAllBytes(path);
        var newer = (byte[])valid.Clone();
        newer[4]++;
        foreach (var invalid in new[] { valid[..^1], newer, valid[..8].Concat(BitConverter.GetBytes(-1)).ToArray() })
        {
            File.WriteAllBytes(path, invalid);
            GlobalSaveRuntime.Initialize();
            GlobalSaveRuntime.Save();
            True(File.ReadAllBytes(path).SequenceEqual(invalid), "failed global load preserves original file");
        }
        File.WriteAllBytes(path, valid);
        GlobalSaveRuntime.Initialize();
        first.Value = 33;
        GlobalSaveRuntime.Save();
        GlobalSaveRuntime.Initialize();
        Equal(33, first.Value, "successful reload re-enables saving");
    }

    private static void SaveSchemaValidation()
    {
        try
        {
            _ = new AutoSaveHandler<RecursiveState>("test", new RecursiveState(), 1, null, null);
            throw new InvalidOperationException("Expected a recursive schema error.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Children", StringComparison.Ordinal)) { }

        var state = new SiblingState();
        var handler = new AutoSaveHandler<SiblingState>("test", state, 1, null, null);
        state.Flags = SaveFlags.HighBit;
        state.Left.Label = "first";
        state.Right.Label = "second";
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, true);
        handler.Export(writer);
        state.Flags = 0;
        state.Left.Label = state.Right.Label = "stale";
        buffer.Position = 0;
        using var reader = new BinaryReader(buffer, Encoding.UTF8, true);
        handler.Import(reader);
        Equal(SaveFlags.HighBit, state.Flags, "unsigned enum preserves bit 63");
        Equal("first", state.Left.Label, "same type can appear in sibling fields");
        Equal("second", state.Right.Label, "second nested object round-trips");

        const int tooMany = SaveBlockFormat.MaximumSaveBlockCount + 1;
        foreach (Action write in new Action[]
        {
            () => SaveBlockFormat.WriteBlocks(writer, Enumerable.Repeat(new SaveBlock("x", _ => { }, _ => { }), tooMany)),
            () => writer.WriteBlocks(Enumerable.Repeat(("x", (Action<BinaryWriter>)(_ => { })), tooMany).ToArray())
        })
        {
            buffer.SetLength(0);
            try { write(); throw new InvalidOperationException("Expected block count rejection."); }
            catch (InvalidDataException) { }
            Equal(0L, buffer.Length, "unreadable block list rejected before writing header");
        }

        foreach (var length in new[] { -1, 5, int.MaxValue })
        {
            buffer.SetLength(0);
            writer.Write(1);
            writer.Write("unknown");
            writer.Write(length);
            writer.Write(1);
            buffer.Position = 0;
            try
            {
                SaveBlockFormat.ReadBlocks(reader, Array.Empty<SaveBlock>());
                throw new InvalidOperationException("Expected invalid length to fail before reading.");
            }
            catch (InvalidDataException) { }
        }

        buffer.SetLength(0);
        writer.Write(1);
        SaveBlockFormat.WriteBlocks(writer, new[]
        {
            new SaveBlock("ids", w => w.Write(int.MaxValue), _ => { }),
            new SaveBlock("scores", w => w.Write(-2), _ => { }),
            new SaveBlock("names", w => { w.Write(1); w.Write("ok"); }, _ => { })
        });
        buffer.Position = 0;
        var collection = new CollectionSaveState();
        int migrated = 0;
        new AutoSaveHandler<CollectionSaveState>("test", collection, 1, (_, _) => migrated++, null).Import(reader);
        Equal(0, migrated, "partially recovered fields must not enter migration");
        Equal("ok", collection.Names.Single(), "bad array count does not hide next field");
        True(collection.Scores != null, "only -1 represents a null dictionary; corrupt counts preserve defaults");
        Equal(2, DspCore.Errors.Reports.OfType<InvalidDataException>().Count(), "invalid array and dictionary counts rejected");
    }

    private sealed class TextSchema
    {
        [CoreSaveField("names")] public List<string?> Names = new();
        [CoreSaveField("seen")] public HashSet<string> Seen = new(StringComparer.OrdinalIgnoreCase);
        [CoreSaveField("map")] public Dictionary<string, int> Map = new(StringComparer.OrdinalIgnoreCase);
    }

    private static void AutoTextRoundTrip()
    {
        var state = new TextSchema();
        state.Seen.Add("Alice");
        state.Map.Add("Bob", 1);
        int migrations = 0;
        var handler = new AutoSaveHandler<TextSchema>("text", state, 1, (_, _) => migrations++, null);
        state.Names = [null, "", new string('界', 128), null, "end"];
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        handler.Export(writer);
        state.Names.Clear();
        state.Seen.Clear();
        state.Map.Clear();
        stream.Position = 0;
        using var reader = new BinaryReader(stream, Encoding.UTF8, true);
        handler.Import(reader);
        Equal(1, migrations, "valid data migrates once");
        SequenceEqual(new string?[] { null, "", new string('界', 128), null, "end" }, state.Names, "null, empty and multibyte text retain exact values");
        Equal(1, state.Map["bob"], "import recovers saved value before later edits");
        state.Map["Bob"] = 99;
        state.Seen.Add("stale");
        True(state.Seen.Contains("ALICE") && state.Map["bob"] == 99, "import keeps comparers");
        handler.IntoOtherSave();
        True(state.Seen.SetEquals(["alice"]) && state.Map["BOB"] == 1 && state.Names.Count == 0, "restore uses an independent default snapshot with original comparers");
        stream.SetLength(0);
        writer.Write(0);
        SaveBlockFormat.WriteBlocks(writer, new[] { new SaveBlock("names", w => { w.Write(2); w.Write(""); w.Write("old"); }, _ => { }) });
        stream.Position = 0;
        handler.Import(reader);
        True(state.Names[0] == "" && state.Names[1] == "old", "legacy strings remain readable");
        Equal(2, migrations, "missing fields in older versions still migrate");
    }

    private sealed class RecursiveState
    {
        [CoreSaveField("Children")] public List<RecursiveState> Children { get; set; } = new();
    }

    private enum SaveFlags : ulong { HighBit = 1UL << 63 }

    private sealed class SiblingState
    {
        [CoreSaveField("flags")] public SaveFlags Flags { get; set; }
        [CoreSaveField("left")] public NestedSaveInfo Left { get; set; } = new();
        [CoreSaveField("right")] public NestedSaveInfo Right { get; set; } = new();
    }

    private sealed class CounterHandler : ICoreSaveHandler
    {
        public int Value;
        public int Imports;
        public bool FailExport;
        public bool FailImport;
        public Action? AfterImport;

        public void Export(BinaryWriter writer)
        {
            writer.Write(Value);
            if (FailExport) throw new InvalidOperationException("Export interrupted");
        }

        public void Import(BinaryReader reader)
        {
            Imports++;
            Value = reader.ReadInt32();
            if (FailImport) throw new InvalidOperationException("Import interrupted");
            AfterImport?.Invoke();
        }

        public void IntoOtherSave() => Value = 0;
    }
}
