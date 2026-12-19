using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

// These windows are singletons. Only the recipe area grows; the queue remains 14 slots.
internal static class PickerSurfaceUpgrade
{
    private static int columns = 14;
    private static int lootColumns = 14;
    private static readonly FieldInfo LootColumns = AccessTools.Field(typeof(PickerSurfaceUpgrade), nameof(lootColumns));
    private static UIReplicatorWindow? measuredWindow;
    private static float windowWidth;
    private static readonly FieldInfo Columns = AccessTools.Field(typeof(PickerSurfaceUpgrade), nameof(columns));
    private static readonly FieldInfo LootType = AccessTools.Field(typeof(UILootFilter), "currentType");
    private static readonly MethodInfo SelectIndex = AccessTools.Method(typeof(UIReplicatorWindow), "SetSelectedRecipeIndex");
    private static readonly MethodInfo SelectTab = AccessTools.Method(typeof(UIReplicatorWindow), "OnTypeButtonClick");

    internal static void Reset()
    {
        columns = 14;
        lootColumns = 14;
        measuredWindow = null;
        windowWidth = 0f;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnOpen")]
    private static void MeasureRecipes(UIReplicatorWindow __instance)
    {
        columns = PickerTabRouting.Columns();
        if (measuredWindow != __instance)
        {
            measuredWindow = __instance;
            windowWidth = __instance.windowRect.rect.width;
        }
        __instance.windowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, windowWidth + (columns - 14) * 46);
        __instance.recipeGroup.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columns * 46);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILootFilter), "_OnOpen")]
    private static void MeasureLoot() => columns = PickerTabRouting.Columns();

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnCreate")]
    private static IEnumerable<CodeInstruction> RecipeCapacity(IEnumerable<CodeInstruction> instructions)
    {
        // Two queue arrays precede the three recipe arrays.
        int seen = 0;
        foreach (var op in instructions)
        {
            if (op.LoadsConstant(120) && ++seen > 2) { op.opcode = OpCodes.Ldc_I4; op.operand = 17 * 8; }
            yield return op;
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "_OnCreate")]
    private static IEnumerable<CodeInstruction> LootCapacity(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var op in instructions)
        {
            if (op.LoadsConstant(130)) { op.opcode = OpCodes.Ldc_I4; op.operand = 17 * 9; }
            yield return op;
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "RefreshRecipeIcons")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindowRefreshRecipeIcons(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "TestMouseRecipeIndex")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindowTestMouseRecipeIndex(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "SetSelectedRecipeIndex")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindowSetSelectedRecipeIndex(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindow_OnUpdate(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "RefreshIcons")]
    private static IEnumerable<CodeInstruction> UILootFilterRefreshIcons(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "OnPickAllButtonClick")]
    private static IEnumerable<CodeInstruction> UILootFilterOnPickAllButtonClick(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "OnPickNoneButtonClick")]
    private static IEnumerable<CodeInstruction> UILootFilterOnPickNoneButtonClick(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "TestMouseIndex")]
    private static IEnumerable<CodeInstruction> UILootFilterTestMouseIndex(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "RepositionGridText")]
    private static IEnumerable<CodeInstruction> UILootFilterRepositionGridText(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> UILootFilter_OnUpdate(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    private static IEnumerable<CodeInstruction> Grid(IEnumerable<CodeInstruction> instructions, bool loot)
    {
        var code = new List<CodeInstruction>(instructions);
        for (var i = 0; i < code.Count; i++)
        {
            var op = code[i];
            if (op.LoadsConstant(14)) { op.opcode = OpCodes.Ldsfld; op.operand = loot ? LootColumns : Columns; }
            // Only translate currentType + 1, preserving the drop-only and pick-mode branches.
            if (loot && i >= 2 && op.opcode == OpCodes.Add && code[i - 1].LoadsConstant(1) && code[i - 2].LoadsField(LootType))
            {
                code[i - 1].opcode = OpCodes.Nop;
                code[i - 1].operand = null;
                op.opcode = OpCodes.Call;
                op.operand = AccessTools.Method(typeof(PickerTabRouting), nameof(PickerTabRouting.LootPage));
            }
        }
        return code;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "SetMaterialProps")]
    private static void RecipeLayout(UIReplicatorWindow __instance, Material ___recipeBgMat, Material ___recipeIconMat)
    {
        var inv = IconSetAtlasRuntime.InvGridCount;
        var grid = new Vector4(columns, 8, inv, inv);
        ___recipeBgMat.SetVector("_Grid", grid);
        ___recipeIconMat.SetVector("_Grid", grid);
        __instance.recipeIcons.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columns * 46);
        __instance.recipeBg.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columns * 46);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILootFilter), "SetMaterialProps")]
    private static void LootLayout(UILootFilter __instance, Material ___iconMat, int ___currentType)
    {
        var inv = IconSetAtlasRuntime.InvGridCount;
        ___iconMat.SetVector("_Grid", new Vector4(lootColumns, ___currentType < 2 ? 8 : 9, inv, inv));
        __instance.iconImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, lootColumns * 46);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILootFilter), "RefreshWindow")]
    private static void LootWidth(UILootFilter __instance, int ___currentType, UnityEngine.UI.Text[] ___autoPickTexts)
    {
        // The drop page is arranged by enemy level, independent of item GridIndex values.
        lootColumns = ___currentType == 2 ? 14 : columns;
        __instance.contentTrans.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, lootColumns * 46);
        if (___currentType < 2)
            for (int i = 0; i < ___autoPickTexts.Length; i++)
                ___autoPickTexts[i].rectTransform.anchoredPosition = new Vector2(i % lootColumns * 46, i / lootColumns * -46);
        var rect = __instance.filterTrans;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x + (lootColumns - 14) * 46, rect.sizeDelta.y);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIReplicatorWindow), nameof(UIReplicatorWindow.SetSelectedRecipe))]
    private static bool Select(UIReplicatorWindow __instance, RecipeProto recipe, bool notify)
    {
        if (recipe == null || SelectIndex == null || SelectTab == null) return true;
        // Select can run before the window's first _OnOpen, so read the current GridIndex width instead of assuming 14.
        if (measuredWindow != __instance) columns = PickerTabRouting.Columns();
        if (columns == 14 && recipe.GridIndex < 3000) return true;
        if (!__instance.isInstantItem && !GameMain.history.RecipeUnlocked(recipe.ID)) return false;
        int index = -1;
        if (PickerTabRouting.TryResolveRecipeSelection(recipe.GridIndex, columns, out var page, out var slot))
        {
            SelectTab.Invoke(__instance, new object[] { page });
            index = slot;
        }
        SelectIndex.Invoke(__instance, new object[] { index, notify });
        return false;
    }
}
