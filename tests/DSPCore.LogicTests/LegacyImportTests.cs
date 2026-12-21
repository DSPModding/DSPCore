using System;
using System.IO;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    // 独立按 DSPModSave v1 写目录，避免复用被测读取器的偏移计算。
    private static string WriteLegacy(string slot, params (string Key, int Value)[] entries)
    {
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        var path = Path.Combine(GameConfig.gameSaveFolder, slot + ".moddsv");
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("MOD"u8);
        writer.Write(1);
        writer.Write(new byte[40]);
        writer.Write(entries.Length);
        var offsets = new long[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            writer.Write(entries[i].Key);
            offsets[i] = writer.BaseStream.Position;
            writer.Write(0L);
            writer.Write(0L);
        }
        for (int i = 0; i < entries.Length; i++)
        {
            long start = writer.BaseStream.Position;
            writer.BaseStream.Position = offsets[i];
            writer.Write(start);
            writer.Write(start + sizeof(int));
            writer.BaseStream.Position = start;
            writer.Write(entries[i].Value);
        }
        return path;
    }

    private static void LoadSlot(string slot)
    {
        True(SaveRuntime.OnPreLoad(slot), $"{slot} must enter vanilla loading");
        SaveRuntime.OnPostLoad();
    }

    private static void LegacyNativePrecedence()
    {
        var original = WriteLegacy("slot", ("a", 1), ("b", 2));
        var bytes = File.ReadAllBytes(original);
        int inspections = 0;
        var handler = new CounterHandler { Value = 71 };
        DspCore.Saves.Register("a", handler, legacyDspModSaveImport: new(handler.Import)
        {
            BeforeGameImport = _ => inspections++
        });
        True(SaveRuntime.OnSave("slot"), "native baseline written");
        var neighbor = new CounterHandler();
        DspCore.Saves.Register("b", neighbor, legacyDspModSaveImport: new(neighbor.Import));
        handler.Value = 0;
        LoadSlot("slot");
        Equal(71, handler.Value, "native block wins");
        Equal(2, neighbor.Value, "missing neighbor imports from legacy");
        handler.FailImport = true;
        LoadSlot("slot");
        Equal(0, handler.Value, "native import failure resets state");
        Equal((2, 2, 2), (handler.Imports, neighbor.Imports, neighbor.Value), "no second chance for failed native data, neighbor still imports");
        handler.FailImport = false;
        handler.FailExport = true;
        False(SaveRuntime.OnSave("slot"), "broken native export reports failure to game");
        handler.Value = 9;
        LoadSlot("slot");
        Equal(71, handler.Value, "failed native save preserves previous block");
        File.WriteAllBytes(Path.Combine(GameConfig.gameSaveFolder, "slot.dspcore"), [0]);
        handler.Value = neighbor.Value = 9;
        False(SaveRuntime.OnPreLoad("slot"), "damaged native header blocks load");
        Equal(9, handler.Value, "no legacy resurrection");
        Equal(9, neighbor.Value, "invalid directory also blocks neighbor fallback");
        Equal(0, inspections, "no legacy entity migration when native data takes precedence");
        SequenceEqual(bytes, File.ReadAllBytes(original), "old file stays untouched");
    }

    private static void LegacyInspectionAndLimits()
    {
        WriteLegacy("old", ("旧名称", 123), ("small", 456), ("other", 789), ("opt-out", 12), ("broken", 13));
        var disabled = new CounterHandler { Value = 8 };
        DspCore.Saves.Register("opt-out", disabled);
        var broken = new CounterHandler { Value = 9 };
        DspCore.Saves.Register("broken", broken, legacyDspModSaveImport: new(broken.Import)
        {
            BeforeGameImport = _ => throw new InvalidDataException("inspection failed")
        });
        var handler = new CounterHandler();
        int inspected = -1;
        long start = -1;
        DspCore.Saves.Register("new", handler, legacyDspModSaveImport: new(reader =>
        {
            start = reader.BaseStream.Position;
            handler.Import(reader);
        }) { FileKey = "旧名称", MaxBlockBytes = 4, BeforeGameImport = reader => inspected = reader.ReadInt32() });
        var limited = new CounterHandler { Value = 7 };
        DspCore.Saves.Register("small", limited, legacyDspModSaveImport: new(limited.Import) { MaxBlockBytes = 3 });
        var early = new CounterHandler();
        DspCore.Saves.Register("other", early, CoreLoadOrder.Preload, new(early.Import));
        True(SaveRuntime.OnPreLoad("old"), "inspection permits vanilla import");
        Equal(123, inspected, "renamed legacy block inspected before vanilla load");
        Equal(789, early.Value, "preload imports its own block");
        Equal(0, handler.Imports, "postload still pending");
        SaveRuntime.OnPostLoad();
        Equal(0, disabled.Imports, "legacy loading requires opt-in");
        Equal(0, disabled.Value, "unregistered legacy import uses default state");
        Equal(0, broken.Imports, "failed inspection skips import");
        Equal(0, broken.Value, "failed inspection resets only that owner");
        Equal(0L, start, "import rewinds after inspection");
        Equal(123, handler.Value, "exact limit accepted");
        Equal(0, limited.Value, "oversized block resets state");
        Equal(0, limited.Imports, "oversized block never reaches callback");
        True(SaveRuntime.OnPreLoad("old"), "inspection permits vanilla import");
        SaveRuntime.CloseLoadStream();
        LoadSlot("absent");
        Equal(1, handler.Imports, "aborted import cannot leak to next slot");
        Equal(0, handler.Value, "missing file resets state");
        Equal((2, 0), (early.Imports, early.Value), "missing slot also clears already imported preload data");
        WriteLegacy("old", ("旧名称", 321), ("other", 987));
        LoadSlot("old");
        Equal((321, 321, 987, 2, 3), (inspected, handler.Value, early.Value, handler.Imports, early.Imports), "retry reads replacement file from both phases");
    }

    private static void LegacyMalformedFiles()
    {
        var handler = new CounterHandler();
        int inspections = 0;
        DspCore.Saves.Register("a", handler, legacyDspModSaveImport: new(handler.Import) { BeforeGameImport = _ => inspections++ });
        string path = WriteLegacy("bad", ("a", 77));
        var valid = File.ReadAllBytes(path);
        void Reject(byte[] bytes, string reason)
        {
            File.WriteAllBytes(path, bytes);
            handler.Value = 42;
            LoadSlot("bad");
            Equal(0, handler.Value, reason);
            Equal(0, inspections, reason + " must skip inspection");
            Equal(0, handler.Imports, reason + " must skip import");
        }
        Reject(valid[..10], "truncated header");
        Reject(valid[..^1], "truncated payload");
        var damaged = (byte[])valid.Clone();
        damaged[0] = 0;
        Reject(damaged, "bad magic");
        damaged = (byte[])valid.Clone();
        damaged[3] = 2;
        Reject(damaged, "unsupported version");
        damaged = (byte[])valid.Clone();
        Array.Fill(damaged, (byte)0xff, 51, 5);
        Reject(damaged, "malformed key length");
        Reject(File.ReadAllBytes(WriteLegacy("bad", ("a", 1), ("a", 2))), "duplicate key");
        var mixed = File.ReadAllBytes(WriteLegacy("bad", ("b", 1), ("a", 2)));
        Array.Clear(mixed, 53, 8);
        File.WriteAllBytes(path, mixed);
        LoadSlot("bad");
        Equal(2, handler.Value, "invalid neighbor range stays isolated");
        var truncated = File.ReadAllBytes(WriteLegacy("bad", ("a", 81), ("b", 82)));
        File.WriteAllBytes(path, truncated[..^1]);
        LoadSlot("bad");
        Equal((81, 2, 2), (handler.Value, inspections, handler.Imports), "later truncated range cannot discard a valid earlier block");
    }
}
