using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void StrictSaveFields()
    {
        byte[] bytes = NamedSaveBuild(w => w.WriteBlocks(
            ("list", list => list.WriteList(new[] { 1, 2 }, (item, id) => item.Write(id))),
            ("neighbor", field => field.Write(17))));
        var events = new List<int>();
        SaveRecoveryStatus Read(bool strict)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            return reader.ReadBlocks(new[] {
                SaveField.Read("list", list => list.ReadList(item =>
                {
                    int id = item.ReadInt32();
                    events.Add(id);
                    if (id == 1)
                    {
                        if (strict) throw new SaveImportRejectedException("required item");
                        throw new InvalidDataException("optional item");
                    }
                })),
                SaveField.Read("neighbor", field => events.Add(field.ReadInt32())) }, (_, _) => events.Add(-1));
        }
        Equal(SaveRecoveryStatus.Complete, Read(false), "ordinary list damage is local");
        SequenceEqual(new[] { 1, 2, 17 }, events, "later item and field survive");
        events.Clear();
        NamedSaveExpect<SaveImportRejectedException>(() => Read(true), "nested rejection reaches caller");
        SequenceEqual(new[] { 1 }, events, "rejection bypasses recovery and stops both loops");
        using var damaged = new BinaryReader(new MemoryStream(bytes));
        try
        {
            damaged.ReadBlocks(new[] { SaveField.Read("neighbor", field => field.ReadInt64()) },
                (tag, error) => throw new SaveImportRejectedException(tag, error));
            throw new InvalidOperationException("error callback must reject a required field");
        }
        catch (SaveImportRejectedException error)
        {
            Contains(error.Message, "neighbor", "rejection identifies the required field");
            True(error.InnerException is EndOfStreamException, "caller can diagnose the original boundary error");
        }
    }

    private static void StrictSaveImports()
    {
        WriteLegacy("legacy", ("mod.a", 12), ("mod.b", 34));
        WriteLegacy("native", ("mod.a", 99));
        DspCore.ProtoRegistration.Data("owner", data =>
        {
            data.CreateItem(new ProtoStableId("machine", 9100));
            data.RegisterLegacyId(ProtoKind.Item, "machine", 8061, "old");
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        var events = new List<string>();
        string failure = "";
        Lifecycle.OnBeforeLoad(_ =>
        {
            if (failure == "before") throw new SaveImportRejectedException("profile mismatch");
        });
        Lifecycle.OnBeforeLoad(_ => { events.Add("before"); DspCore.Bind("owner", ModKind.Standard).Save.ActivateLegacyProtoIds("old"); });
        var first = DspCore.Bind("mod.a", ModKind.Standard);
        var second = DspCore.Bind("mod.b", ModKind.Standard);
        using var rejectedRemap = first.Save.OnProtoIdsRemapped(_ => throw new SaveImportRejectedException("too late"));
        using var neighborRemap = second.Save.OnProtoIdsRemapped(map => events.Add("mapped:" + map.MapItem(8061)));
        Lifecycle.OnAfterLoad(() => events.Add("after"));
        Lifecycle.OnLoadFinished(ok => events.Add("finished:" + ok));
        void Import(BinaryReader reader)
        {
            events.Add("import:" + reader.ReadInt32());
            if (failure == "import") throw new SaveImportRejectedException("wrong schema");
            if (failure == "damage") throw new InvalidDataException("recoverable");
        }
        var legacy = new DspModSaveImport(Import)
        {
            BeforeGameImport = _ =>
            {
                events.Add("inspect");
                if (failure == "inspect") throw new SaveImportRejectedException("wrong legacy schema");
            }
        };
        var guard = ProtoIdLoadContext.Unavailable;
        ProtoIdLoadContext.Unavailable = null;
        try
        {
            foreach (var phase in new[] { CoreLoadOrder.Preload, CoreLoadOrder.Postload })
            {
                first.Save.Register(r => { if (r == null) events.Add("reset"); else Import(r); }, w => w.Write(12), (SaveOptions options) =>
                {
                    options.LoadOrder = phase;
                    options.LegacyDspModSaveImport = legacy;
                });
                void Neighbor(BinaryReader reader) => events.Add("neighbor:" + reader.ReadInt32());
                second.Save.Register(r => Neighbor(r!), w => w.Write(34), options =>
                {
                    options.LoadOrder = phase;
                    options.LegacyDspModSaveImport = new(Neighbor);
                });
                SaveRuntime.OnSave("native");
                void Load(string slot, string mode, string expected)
                {
                    events.Clear();
                    failure = mode;
                    UIRealtimeTip.Message = string.Empty;
                    bool result = true;
                    if (SaveRuntimePatches.PreLoadCurrentGame(slot, ref result, out var attempt)) events.Add("vanilla");
                    SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, ref result, null);
                    SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, ref result, null);
                    events.Add("result:" + result);
                    if (mode == "import") True(UIRealtimeTip.Message.Contains(slot) && UIRealtimeTip.Message.Contains("wrong schema"), "blocked import identifies slot and reason");
                    Equal(expected, string.Join(",", events), $"{slot} {phase} {mode}");
                    True(ProtoIdSaveRuntime.Pending == null && ProtoIds.CurrentRemap == null, "no mapping leak");
                    using (File.Open(Path.Combine(GameConfig.gameSaveFolder, slot == "native" ? "native.dspcore" : "legacy.moddsv"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                }
                bool early = phase == CoreLoadOrder.Preload;
                Load("legacy", "before", "before,finished:False,result:False");
                Load("legacy", "inspect", "before,inspect,finished:False,result:False");
                Load("legacy", "import", early
                    ? "before,inspect,import:12,finished:False,result:False"
                    : "before,inspect,vanilla,import:12,finished:False,result:False");
                Load("native", "import", early
                    ? "before,import:12,finished:False,result:False"
                    : "before,vanilla,import:12,finished:False,result:False");
                Load("legacy", "damage", early
                    ? "before,inspect,import:12,finished:False,result:False"
                    : "before,inspect,vanilla,import:12,finished:False,result:False");
                Load("native", "damage", early
                    ? "before,import:12,finished:False,result:False"
                    : "before,vanilla,import:12,finished:False,result:False");
                Load("native", "", early
                    ? "before,import:12,neighbor:34,vanilla,mapped:9100,after,finished:True,result:True"
                    : "before,vanilla,import:12,neighbor:34,mapped:9100,after,finished:True,result:True");
            }

            events.Clear();
            object? next = null;
            bool retry = true, original = true;
            failure = "import";
            first.Save.Register(r =>
            {
                if (failure == "") { Import(r!); return; }
                events.Add("import:" + r!.ReadInt32());
                SaveRuntime.CloseLoadStream();
                failure = "";
                SaveRuntimePatches.PreLoadCurrentGame("native", ref retry, out next);
                throw new SaveImportRejectedException("old callback rejected");
            }, _ => { });
            True(SaveRuntimePatches.PreLoadCurrentGame("native", ref original, out var old), "old attempt starts");
            SaveRuntimePatches.FinalizeLoadCurrentGame(old, ref original, null);
            False(original, "cleanup exception cannot hide rejection");
            True(next != null && ProtoIds.CurrentRemap != null, "old finalizer does not clear retry");
            SaveRuntimePatches.FinalizeLoadCurrentGame(next, ref retry, null);
            True(retry, "retry still returns success");
            Equal("before,import:12,finished:False,before,import:12,neighbor:34,mapped:9100,after,finished:True",
                string.Join(",", events), "reentrant cleanup preserves the new attempt");
        }
        finally { ProtoIdLoadContext.Unavailable = guard; }
    }

    private static void StrictAutoSave()
    {
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        int resets = 0, migrations = 0;
        bool rejectMigration = false;
        var state = DspCore.Bind("mod.a", ModKind.Standard).Save.RegisterAuto<ValidatedState>(options =>
        {
            options.IntoOtherSave = _ => resets++;
            options.Migrate = (_, loaded) =>
            {
                migrations++;
                if (!rejectMigration) return;
                loaded.Value = 73;
                throw new SaveImportRejectedException("unsupported migration");
            };
            options.LoadOrder = CoreLoadOrder.Preload;
        });
        state.Value = 42;
        SaveRuntime.OnSave("auto");
        state.Reject = true;
        False(SaveRuntime.OnPreLoad("auto"), "reflection wrapper must not downgrade rejection");
        Equal((0, 1, 0), (state.Value, resets, migrations), "failure restores defaults once without migration");
        True(DspCore.Diagnostics.GetIssues().Any(issue => issue.Code == "save.importRejected" && issue.Message.Contains("incompatible value")),
            "diagnostic includes the original validation reason");
        state.Reject = false;
        rejectMigration = true;
        False(SaveRuntime.OnPreLoad("auto"), "migration rejection also blocks vanilla import");
        Equal((0, 2, 1), (state.Value, resets, migrations), "partial migration writes are reset once");
        rejectMigration = false;
        True(SaveRuntime.OnPreLoad("auto"), "next auto load succeeds");
        SaveRuntime.OnPostLoad();
        Equal((42, 2, 2), (state.Value, resets, migrations), "clean retry imports and migrates");
    }

    private sealed class ValidatedState
    {
        private int value;
        public bool Reject;
        [CoreSaveField("value")]
        public int Value
        {
            get => value;
            set
            {
                this.value = value;
                if (Reject && value == 42) throw new SaveImportRejectedException("incompatible value");
            }
        }
    }
}
