using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class OldTab(int index, string name)
    {
        public int tabIndex = index;
        public string tabName = name;
        public string tabIconPath = "Assets/Legacy/page";
    }

    private static void LegacyTabRouting()
    {
        var native = DspCore.Bind("native.tab", ModKind.Standard).RegisterTab("page", "Native");
        var page = new OldTab(4, "Old page");
        var conflict = new OldTab(native.Value, "Occupied");
        try
        {
            LegacyTabs.Attach(typeof(OldTab));
            LegacyTabs.Registered("old.page", page, 4);
            LegacyTabs.Registered("old.page", new OldTab(4, "Replacement"), 4);
            LegacyTabs.Registered("bad", conflict, native.Value);
            True(Tabs.TryGetSlot("old.page", out var slot), "legacy tab visible to native lookup");
            Equal(4, slot.Value, "existing GridIndex still addresses the same tab");
            var lookup = 0;
            False(LegacyTabs.Lookup("old.page", ref lookup), "old lookup uses the adopted registration");
            Equal(slot.Value, lookup, "both APIs agree on the native slot");
            True(LegacyTabs.Lookup("bad", ref lookup), "unsupported lookup keeps CommonAPI semantics");
            Equal("Old page", Tabs.GetAll().Single(x => x.Id == "old.page").Title, "CommonAPI keeps first declaration");
            False(Tabs.TryGetSlot("bad", out _), "occupied slot remains legacy");
            Equal(5, DspCore.Bind("another.tab", ModKind.Standard).RegisterTab("second", "Other").Value, "next slot avoids both declarations");
            OldTab?[] rows = [null, null, null, conflict, page];
            LegacyTabs.BeforeCreate(false, out var previous);
            LegacyTabs.Filter(rows);
            True(ReferenceEquals(page, rows[4]), "failed button creation retains old writer");
            LegacyTabs.BeforeCreate(true, out var outer);
            LegacyTabs.Filter(rows);
            True(rows[4] == null && ReferenceEquals(conflict, rows[3]), "only a projected slot is hidden");
            LegacyTabs.AfterCreate(outer);
            rows[4] = page;
            LegacyTabs.Filter(rows);
            True(ReferenceEquals(page, rows[4]), "outer fallback scope restored");
            LegacyTabs.AfterCreate(previous);
            LegacyTabs.Filter(rows);
            True(ReferenceEquals(page, rows[4]), "ordinary GetAllTabs retains original objects");
        }
        finally { LegacyTakeoverPatches.Dispose(); }
    }

    private sealed class OldKey(BuiltinKey key)
    {
        public BuiltinKey defaultBind = key;
    }

    private sealed class OldKeyRegistry
    {
        public Dictionary<string, int> idMap = new() { ["KEYold"] = 256 };
    }

    private static class OldKeySystem
    {
        internal static Dictionary<string, OldKey> customKeys = new();
        internal static OldKeyRegistry keyRegistry = new();
    }

    private static void LegacyKeyRouting()
    {
        foreach (int capacity in new[] { 256, 512 })
        foreach (bool window in new[] { false, true })
        {
            var other = new CodeInstruction(OpCodes.Ldc_I4, capacity);
            var length = new CodeInstruction(OpCodes.Ldc_I4, capacity);
            var code = new List<CodeInstruction> { other, length, new(OpCodes.Stloc_0), new(OpCodes.Ldarg_0) };
            if (window) code.Add(new CodeInstruction(OpCodes.Ldflda));
            code.Add(new CodeInstruction(OpCodes.Ldloc_0));
            code.Add(new CodeInstruction(OpCodes.Newarr, typeof(CombineKey)));
            code.Add(new CodeInstruction(OpCodes.Stfld, typeof(GameOption).GetField(nameof(GameOption.overrideKeys))));
            var projected = KeyBindRuntimePatches.ReplaceKeyArrayCapacity(code, window).ToArray();
            True(projected[0].LoadsConstant(capacity), "unrelated constant remains unchanged");
            Equal(OpCodes.Ldsfld, projected[1].opcode, "native and CommonAPI key array allocations share dynamic capacity");
            Equal(nameof(KeyBindCapacity.Current), ((System.Reflection.FieldInfo)projected[1].operand!).Name, "capacity source");
        }
        ResetKeyBindTestState();
        var first = new BuiltinKey("old", 256, (int)KeyCode.K, 2, ECombineKeyAction.OnceClick, false, true, 8);
        var old = new OldKey(first);
        var keys = OldKeySystem.customKeys = new();
        try
        {
            LegacyKeys.Attach(typeof(OldKeySystem), typeof(OldKey));
            LegacyKeys.Initialized(old, first);
            keys.Add("KEYold", old);
            Equal(256, FindBuiltinKeyId("old"), "registration projects before the first option window");
            LegacyKeys.BeforeCreate(out var previous);
            Equal(0, OldKeySystem.customKeys.Count, "legacy append sees no already projected key");
            LegacyKeys.AfterCreate(previous);
            True(ReferenceEquals(old, OldKeySystem.customKeys["KEYold"]), "original polling object remains available");
            Equal(256, FindBuiltinKeyId("old"), "preserve old numeric binding");
            Equal((byte)2, KeyBindRuntime.GetCurrentKey(LegacyPluginGuids.CommonApi, "old").modifier, "default chord preserved");
            VFInput.override_keys[256] = new CombineKey((int)KeyCode.J, 0, ECombineKeyAction.OnceClick, false);
            Equal((int)KeyCode.J, KeyBindRuntime.GetCurrentKey(LegacyPluginGuids.CommonApi, "old").keyCode, "shared live override");
            DspCore.Bind("mod.key", ModKind.Standard).BindKey("old", "Native", "L");
            KeyBindRuntime.EnsureRegisteredToVanilla();
            True(FindBuiltinKeyId("DSPCore.mod.key.old") > 256, "independent core key keeps its own index");
            keys["KEYbad"] = new(new BuiltinKey("bad", 2, (int)KeyCode.P, 0, ECombineKeyAction.OnceClick, false, true, 0));
            LegacyKeys.BeforeCreate(out previous);
            SequenceEqual(new[] { "KEYbad" }, OldKeySystem.customKeys.Keys, "invalid row retained in mixed batch");
            LegacyKeys.AfterCreate(previous);
            Equal(1, DSPGame.key.builtinKeys.Count(k => k.name == "old"), "reopening options does not append a second row");
            Equal(2, keys.Count, "original dictionary retained");
        }
        finally { LegacyTakeoverPatches.Dispose(); ResetKeyBindTestState(); }
    }

    private static Action<Proto>? legacyEdit;

    private static void LegacyProtoRouting()
    {
        var vanilla = new ItemProto { ID = 1001, Name = "Vanilla" };
        LDB.items.dataArray = [vanilla];
        LDB.recipes.dataArray = [];
        var item = new ItemProto { ID = 9101, Name = "New", GridIndex = 40202 };
        var tech = new TechProto { ID = 1002, UnlockRecipes = [], unlockRecipeArray = [] };
        var recipe = new RecipeProto { ID = 9102, Name = "Recipe", preTech = tech };
        List<List<Proto>> pre = [[item], [new FleetProto { ID = 1 }]];
        List<List<Proto>> post = [[recipe], [new ItemProto { ID = 9103 }, new ItemProto { ID = 1001 }]];
        try
        {
            var input = pre;
            LegacyProtos.BeforeAdd(ref input, pre, post, out var edit);
            False(edit, "pre-add must not dispatch edits");
            True(input[0].Count == 0 && input[1].Count == 1 && pre[0].Count == 1, "only the routed row is absent from legacy flush");
            True(ReferenceEquals(item, LDB.items.Select(9101)), "bound object immediately visible");
            Equal(1, item.index, "index follows vanilla item");
            Equal(40202, item.GridIndex, "legacy config binding retained");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            Equal(2, LDB.items.dataArray.Length, "native phase must not replay pre-add");
            True(DspCore.ProtoRegistration.GetAll().Any(e => ReferenceEquals(item, e.Proto)), "routed item retained by core");
            input = post;
            LegacyProtos.BeforeAdd(ref input, pre, post, out edit);
            True(edit && input[0].Count == 0 && input[1].Count == 2, "post-add handles complete groups only");
            input = post;
            LegacyProtos.BeforeAdd(ref input, pre, post, out edit);
            True(input[0].Count == 0, "repeated flush does not append the same recipe again");
            True(LDB.items.Select(9103) == null && ReferenceEquals(vanilla, LDB.items.Select(1001)), "rejected group has no partial side effects");
            SequenceEqual(new[] { 9102 }, tech.UnlockRecipes, "one legacy unlock ID");
            SequenceEqual(new[] { recipe }, tech.unlockRecipeArray, "one legacy unlock reference");
            var seen = new List<int>();
            Action<Proto>? callback = proto =>
            {
                if (proto == vanilla) { seen.Add(1001); throw new InvalidOperationException("one broken edit"); }
                if (proto == item || proto == recipe) { seen.Add(proto.ID); proto.Name += "!"; }
            };
            LegacyProtos.Attach(AccessTools.Field(typeof(Program), nameof(legacyEdit))!);
            legacyEdit = callback;
            LegacyProtos.AfterAdd(edit, ref legacyEdit);
            True(legacyEdit == null, "completed core pass suppresses the legacy loop");
            LegacyProtos.AfterPost();
            True(ReferenceEquals(callback, legacyEdit), "legacy delegate restored after post-load");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
            SequenceEqual(new[] { 1001, 9101, 9102 }, seen, "edit each original and inserted proto once in LDB order");
            Equal("Recipe!", LDB.recipes.Select(9102)!.Name, "edit reaches final game lookup");
            Equal(1, LDB.recipes.dataArray.Length, "post-add is not replayed by final fixes");
        }
        finally { LegacyTakeoverPatches.Dispose(); legacyEdit = null; }
    }
}
