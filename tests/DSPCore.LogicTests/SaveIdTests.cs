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
            int assigned = StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Model, "owner", ProtoStableId.Of("building", id), 0,
                id == 1101 ? [] : [1101], 2);
            StableProtoIdRuntime.Activate(ProtoKind.Model, assigned, "owner", "test/path");
        }
        Activate(1101);
        DspCore.BuildBar.SetPlayerOverride(3, 2, 1, 1001);
        var bytes = Export();
        File.WriteAllBytes(path, bytes);
        SaveRuntime.OnSave("ids");
        True(ProtoIds.Compare(ProtoIdSaveRuntime.ReadFooter(path)!).Matches, "footer snapshot");
        True(SaveRuntime.OnPreLoad("ids"), "matching profile");
        True(Saves.CurrentProtoIdRemap == null, "no-op context");
        Equal(1001, ProtoIdSaveRuntime.Overrides![new(3, 2, 1)], "embedded BuildBar");
        Equal(2, ProtoIdSaveRuntime.Pending!.Saved.Entries.Single().Count, "model span preserved");
        SaveRuntimePatches.FinalizeLoadCurrentGame();
        True(ProtoIdSaveRuntime.Pending == null, "per-load lifetime");
        var imports = pre.Imports;
        var corrupted = (byte[])bytes.Clone(); corrupted[19] ^= 1;
        File.WriteAllBytes(path, corrupted);
        False(SaveRuntime.OnPreLoad("ids"), "corruption cannot use valid sidecar");
        File.WriteAllBytes(path, bytes);
        StableProtoIdRuntime.ResetForTests();
        bool result = true;
        False(SaveRuntimePatches.PreLoadCurrentGame("ids", ref result), "missing owner blocks vanilla import");
        False(result, "failed game load");
        Activate(1201);
        False(SaveRuntime.OnPreLoad("ids"), "incomplete patches block changed assignments");
        File.WriteAllBytes(path, BitConverter.GetBytes(234));
        False(SaveRuntime.OnPreLoad("ids"), "sidecar fallback");
        Equal(imports, pre.Imports, "no handler runs on denial");
        ProtoIdLoadContext.Unavailable = null;
        True(SaveRuntime.OnPreLoad("ids"), "sidecar recovery with complete patches");
        Equal(1202, Saves.CurrentProtoIdRemap!.MapModel(1102), "variant moved");
        SaveRuntimePatches.FinalizeLoadCurrentGame();
        True(Saves.CurrentProtoIdRemap == null, "failed load cleanup");
        SaveRuntime.OnSave("ids");
        True(SaveRuntime.OnPreLoad("ids"), "matching sidecar");
        SaveRuntimePatches.FinalizeLoadCurrentGame();
        File.WriteAllBytes(path, bytes);
        True(SaveRuntime.OnPreLoad("ids"), "embedded data wins over unrelated sidecar");
        Equal(1201, Saves.CurrentProtoIdRemap!.MapModel(1101), "embedded source selected");
        SaveRuntimePatches.FinalizeLoadCurrentGame();
        ProtoIdLoadContext.Unavailable = "test guard";
        True(DspCore.Diagnostics.GetIssues().Any(i => i.Code == "proto.stableId.loadBlocked"), "diagnostic");
    }
}
