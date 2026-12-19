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
        SaveRuntime.OnPreLoad("slot");
        Equal(12, pre.Value, "preload imports first");
        SaveRuntimePatches.FinalizeLoadCurrentGame();
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        Equal(-1, post.Value, "failed load skips postload");
        Equal(0, completions, "failed load never raises after-load");
        SaveRuntimePatches.GameDataNewGame(false);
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

        SaveRuntime.OnPreLoad("slot");
        SaveRuntime.OnPostLoad();
        Equal(0, pre.Value, "invalid offsets reset only the affected handler");
        Equal(34, post.Value, "a valid neighbor still imports");
        Equal(1, completions, "successful load raises after-load once");
        True(DspCore.Errors.Reports.Any(error => error is InvalidDataException), "invalid range reported before allocation");

        pre.Value = post.Value = 88;
        File.WriteAllBytes(path, new byte[] { 0 });
        SaveRuntime.OnPreLoad("slot");
        SaveRuntime.OnPostLoad();
        Equal(0, pre.Value, "corrupt header resets preload");
        Equal(0, post.Value, "corrupt header resets postload");
        pre.FailExport = true;
        post.Value = 9;
        SaveRuntime.OnSave("slot");
        var imports = pre.Imports;
        pre.Value = 77;
        post.FailImport = true;
        SaveRuntime.OnPreLoad("slot");
        SaveRuntime.OnPostLoad();
        Equal(imports, pre.Imports, "export error does not create a fake empty import");
        Equal(0, pre.Value, "missing export resets preload");
        Equal(0, post.Value, "failed import resets partial state");

        var entry = new UIGameSaveEntry { saveName = "slot" };
        SaveRuntimePatches.PreDeleteSaveFile(entry, out var name);
        True(File.Exists(path), "prefix preserves sidecar until vanilla delete succeeds");
        entry.saveName = "other";
        SaveRuntimePatches.PostDeleteSaveFile(name);
        False(File.Exists(path), "postfix deletes original slot after UI refresh");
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
        SaveRuntime.OnAutoSave();
        Equal("new", File.ReadAllText(Slot(GameSave.AutoSave0)), "latest autosave");
        Equal("first", File.ReadAllText(Slot(GameSave.AutoSave1)), "previous autosave");
        False(File.Exists(Slot(GameSave.AutoSave3)), "missing predecessor clears stale sidecar");
        File.WriteAllText(Slot(GameSave.AutoSave3), "locked");
        using (File.Open(Slot(GameSave.AutoSave3), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            SaveRuntime.OnAutoSave();
            True(DspCore.Errors.Reports.Any(error => error is IOException), "rotation I/O error is isolated");
        }
    }

    private static void GlobalSaveRetention()
    {
        GlobalSaveRuntime.Initialize();
        var first = new CounterHandler { Value = 9 };
        var second = new CounterHandler { Value = 22 };
        DspCore.GlobalSaves.Register("first", first);
        DspCore.GlobalSaves.Register("second", second);
        GlobalSaveRuntime.Save();
        DspCore.GlobalSaves.Remove("first");
        second.FailExport = true;
        first.Value = second.Value = 0;
        GlobalSaveRuntime.Save();
        DspCore.GlobalSaves.Register("first", first);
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
        new AutoSaveHandler<CollectionSaveState>("test", collection, 1, null, null).Import(reader);
        Equal("ok", collection.Names.Single(), "bad array count does not hide next field");
        True(collection.Scores != null, "only -1 represents a null dictionary; corrupt counts preserve defaults");
        Equal(2, DspCore.Errors.Reports.OfType<InvalidDataException>().Count(), "invalid array and dictionary counts rejected");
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
        }

        public void IntoOtherSave() => Value = 0;
    }
}
