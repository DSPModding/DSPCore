using System;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void SaveIdGate()
    {
        var export = typeof(GameData).GetMethod(nameof(GameData.Export));
        var position = typeof(Stream).GetProperty(nameof(Stream.Position))!.GetMethod;
        CodeInstruction[] il = [new(OpCodes.Ldloc_S, 8), new(OpCodes.Callvirt, export), new(OpCodes.Ldloc_S, 7), new(OpCodes.Callvirt, position)];
        var patched = ProtoIdSaveRuntime.InsertFooter(il).ToArray();
        var ctor = typeof(FileStream).GetConstructor([typeof(string), typeof(FileMode), typeof(FileAccess), typeof(FileShare)]);
        var staged = SaveRuntimePatches.WriteProtoIds([new CodeInstruction(OpCodes.Newobj, ctor), .. il]).ToArray();
        True(staged[0].opcode == OpCodes.Call && ((System.Reflection.MethodInfo)staged[0].operand!).Name == "OpenSave",
            "the output stream and identity footer are patched together");
        Reject<InvalidOperationException>(() => SaveRuntimePatches.WriteProtoIds(il));
        var rotate = SaveRuntimePatches.AutoSave([new CodeInstruction(OpCodes.Call, typeof(GameSave).GetMethod(nameof(GameSave.SaveCurrentGame))), new CodeInstruction(OpCodes.Brfalse_S)]).ToArray();
        True(rotate.Length == 3 && ((System.Reflection.MethodInfo)rotate[1].operand!).Name == "RotateAutoSave" && rotate[2].opcode == OpCodes.Brfalse_S,
            "rotation failure follows the vanilla failure branch");
        Equal(6, patched.Length, "one call inserted");
        True(Equals(patched[2].operand, 8) && patched[3].opcode == OpCodes.Call && patched[5].operand == il[3].operand, "writer and position");
        Reject<InvalidOperationException>(() => ProtoIdSaveRuntime.InsertFooter(il.Take(3)));
        Reject<InvalidOperationException>(() => ProtoIdSaveRuntime.InsertFooter(il.Concat(il)));
        StableProtoIdRuntime.Initialize();
        var pre = new CounterHandler { Value = 11 };
        DspCore.Saves.Register("counter", pre, CoreLoadOrder.Preload);
        var path = GameSave.SavePath("ids");
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        static byte[] Export()
        {
            using var s = new MemoryStream();
            using var w = new BinaryWriter(s);
            w.Write(234);
            ProtoIdSaveRuntime.WriteFooter(w);
            return s.ToArray();
        }
        SequenceEqual(BitConverter.GetBytes(234), Export(), "vanilla bytes");
        void Activate(int id)
        {
            StableProtoIdRuntime.ResetForTests();
            int assigned = StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Model, "owner", new ProtoStableId("building", id), 0,
                id == 1101 ? [] : [1101], 2);
            StableProtoIdRuntime.Activate(ProtoKind.Model, assigned, "owner", "test/path");
        }
        Activate(1101);
        DspCore.BuildBar.SetPlayerOverride(3, 2, 1, 1001);
        var bytes = Export();
        File.WriteAllBytes(path, bytes);
        SaveRuntime.OnSave("ids");
        True(ProtoIds.GetSnapshot().Compare(ProtoIdSaveRuntime.ReadFooter(path)!).Matches, "footer snapshot");
        True(SaveRuntime.OnPreLoad("ids"), "matching profile");
        True(Saves.CurrentProtoIdRemap == null, "no-op context");
        Equal(1001, ProtoIdSaveRuntime.Overrides![new(3, 2, 1)], "embedded BuildBar");
        Equal(2, ProtoIdSaveRuntime.Pending!.Saved.Entries.Single().Count, "model span preserved");
        SaveRuntime.CloseLoadStream();
        True(ProtoIdSaveRuntime.Pending == null, "per-load lifetime");
        var imports = pre.Imports;
        var corrupted = (byte[])bytes.Clone(); corrupted[19] ^= 1;
        int before = 0, finished = 0;
        Lifecycle.OnBeforeLoad(_ => before++);
        Lifecycle.OnLoadFinished(_ => finished++);
        var sidecar = Path.ChangeExtension(path, ".dspcore");
        var sideBytes = File.ReadAllBytes(sidecar);
        foreach (var bad in new[] { new byte[] { 0 }, sideBytes[..^1] })
        {
            File.WriteAllBytes(sidecar, bad);
            False(SaveRuntime.OnPreLoad("ids"), "a valid footer cannot hide a corrupt sidecar");
            Equal(0, before, "sidecar validation runs before mod callbacks");
            Equal(imports, pre.Imports, "bad sidecar imports nothing");
        }
        File.WriteAllBytes(sidecar, sideBytes);
        using (File.Open(sidecar, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            False(SaveRuntime.OnPreLoad("ids"), "locked sidecar is not an empty save");
        File.WriteAllBytes(path, corrupted);
        False(SaveRuntime.OnPreLoad("ids"), "corruption cannot use valid sidecar");
        Equal(0, before, "invalid footer never enters BeforeLoad");
        Equal(0, finished, "no completion without BeforeLoad");
        File.WriteAllBytes(path, bytes);
        StableProtoIdRuntime.ResetForTests();
        bool result = true;
        False(SaveRuntimePatches.PreLoadCurrentGame("ids", ref result, out _), "missing owner blocks vanilla import");
        False(result, "failed game load");
        Activate(1201);
        False(SaveRuntime.OnPreLoad("ids"), "incomplete patches block changed assignments");
        File.WriteAllBytes(path, BitConverter.GetBytes(234));
        False(SaveRuntime.OnPreLoad("ids"), "sidecar fallback");
        Equal(imports, pre.Imports, "no handler runs on denial");
        ProtoIdLoadContext.Unavailable = null;
        True(SaveRuntime.OnPreLoad("ids"), "sidecar recovery with complete patches");
        Equal(1202, Saves.CurrentProtoIdRemap!.MapModel(1102), "variant moved");
        SaveRuntime.CloseLoadStream();
        True(Saves.CurrentProtoIdRemap == null, "failed load cleanup");
        SaveRuntime.OnSave("ids");
        True(SaveRuntime.OnPreLoad("ids"), "matching sidecar");
        SaveRuntime.CloseLoadStream();
        File.WriteAllBytes(path, bytes);
        True(SaveRuntime.OnPreLoad("ids"), "embedded data wins over unrelated sidecar");
        Equal(1201, Saves.CurrentProtoIdRemap!.MapModel(1101), "embedded source selected");
        SaveRuntime.CloseLoadStream();
        ProtoIdLoadContext.Unavailable = "test guard";
        True(before > 0 && before == finished, "all started loads paired including failed mapping checks");
        True(DspCore.Diagnostics.GetIssues().Any(i => i.Code == "proto.stableId.loadBlocked"), "diagnostic");
    }
}
