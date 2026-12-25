using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

// These windows are singletons. Only the recipe area grows; the queue remains 14 slots.
internal static class PickerSurfaceUpgrade
{
    private const int MaxCells = PickerTabRouting.MaxColumns * PickerTabRouting.MaxRows;
    private static int columns = 14;
    private static int rows = 8;
    private static int lootRows = 8;
    private static readonly FieldInfo Rows = AccessTools.Field(typeof(PickerSurfaceUpgrade), nameof(rows));
    private static readonly FieldInfo LootRows = AccessTools.Field(typeof(PickerSurfaceUpgrade), nameof(lootRows));
    private static int lootColumns = 14;
    private static readonly FieldInfo LootColumns = AccessTools.Field(typeof(PickerSurfaceUpgrade), nameof(lootColumns));
    private static UIReplicatorWindow? measuredWindow;
    private static float windowWidth, windowHeight;
    private static RectTransform? lastLootRect;
    private static Vector2 lootExpansion;
    private static readonly FieldInfo Columns = AccessTools.Field(typeof(PickerSurfaceUpgrade), nameof(columns));
    private static readonly FieldInfo LootType = AccessTools.Field(typeof(UILootFilter), "currentType");
    private static readonly MethodInfo SelectIndex = AccessTools.Method(typeof(UIReplicatorWindow), "SetSelectedRecipeIndex");
    private static readonly MethodInfo SelectTab = AccessTools.Method(typeof(UIReplicatorWindow), "OnTypeButtonClick");

    internal static void Reset()
    {
        columns = 14;
        lootColumns = 14;
        rows = lootRows = 8;
        measuredWindow = null;
        windowWidth = windowHeight = 0f;
        lastLootRect = null;
        lootExpansion = default;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnOpen")]
    private static void MeasureRecipes(UIReplicatorWindow __instance)
    {
        MeasureGrid();
        if (measuredWindow != __instance)
        {
            measuredWindow = __instance;
            windowWidth = __instance.windowRect.rect.width;
            windowHeight = __instance.windowRect.rect.height;
        }
        __instance.windowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, windowWidth + (columns - 14) * 46);
        __instance.windowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, windowHeight + (rows - 8) * 46);
        __instance.recipeGroup.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columns * 46);
        __instance.recipeGroup.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows * 46);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILootFilter), "_OnOpen")]
    private static void MeasureLoot(int ___currentType)
    {
        MeasureGrid();
        SetLootGrid(___currentType);
    }

    private static void MeasureGrid()
    {
        var grid = PickerTabRouting.MeasureGrid();
        columns = grid.Columns;
        rows = grid.Rows;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILootFilter), "RefreshWindow")]
    private static void BeforeLootRefresh(UILootFilter __instance, int ___currentType)
    {
        if (lastLootRect == __instance.filterTrans) __instance.filterTrans.sizeDelta -= lootExpansion;
        lastLootRect = null;
        SetLootGrid(___currentType);
    }

    private static void SetLootGrid(int ___currentType)
    {
        lootColumns = ___currentType == 2 ? 14 : columns;
        lootRows = ___currentType == 2 ? 9 : rows;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnCreate")]
    private static IEnumerable<CodeInstruction> RecipeCapacity(IEnumerable<CodeInstruction> instructions)
    {
        // Two queue arrays precede the three recipe arrays.
        int seen = 0;
        foreach (var op in instructions)
        {
            if (op.LoadsConstant(120) && ++seen > 2) { op.opcode = OpCodes.Ldc_I4; op.operand = MaxCells; }
            yield return op;
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "_OnCreate")]
    private static IEnumerable<CodeInstruction> LootCapacity(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var op in instructions)
        {
            if (op.LoadsConstant(130)) { op.opcode = OpCodes.Ldc_I4; op.operand = MaxCells; }
            yield return op;
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "RefreshRecipeIcons")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindowRefreshRecipeIcons(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false, resizeRows: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "TestMouseRecipeIndex")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindowTestMouseRecipeIndex(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false, resizeRows: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "SetSelectedRecipeIndex")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindowSetSelectedRecipeIndex(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> UIReplicatorWindow_OnUpdate(IEnumerable<CodeInstruction> instructions) => Grid(instructions, false);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "RefreshIcons")]
    private static IEnumerable<CodeInstruction> UILootFilterRefreshIcons(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true, resizeRows: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "OnPickAllButtonClick")]
    private static IEnumerable<CodeInstruction> UILootFilterOnPickAllButtonClick(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "OnPickNoneButtonClick")]
    private static IEnumerable<CodeInstruction> UILootFilterOnPickNoneButtonClick(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "TestMouseIndex")]
    private static IEnumerable<CodeInstruction> UILootFilterTestMouseIndex(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true, resizeRows: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "RepositionGridText")]
    private static IEnumerable<CodeInstruction> UILootFilterRepositionGridText(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILootFilter), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> UILootFilter_OnUpdate(IEnumerable<CodeInstruction> instructions) => Grid(instructions, true);

    private static IEnumerable<CodeInstruction> Grid(IEnumerable<CodeInstruction> instructions, bool loot, bool resizeRows = false)
    {
        var code = new List<CodeInstruction>(instructions);
        for (var i = 0; i < code.Count; i++)
        {
            var op = code[i];
            if (op.LoadsConstant(14)) { op.opcode = OpCodes.Ldsfld; op.operand = loot ? LootColumns : Columns; }
            if (resizeRows && op.LoadsConstant(8) && IsRowBound(code, i, loot)) { op.opcode = OpCodes.Ldsfld; op.operand = loot ? LootRows : Rows; }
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

    private static bool IsRowBound(List<CodeInstruction> code, int index, bool loot)
    {
        if (index + 1 >= code.Count) return false;
        if (loot)
        {
            // currentType < 2 ? 8 : 9. Keep the special drop page at nine rows.
            return index >= 5 && code[index - 5].LoadsField(LootType) && code[index - 4].LoadsConstant(2) &&
                code[index - 3].opcode.FlowControl == FlowControl.Cond_Branch && code[index - 2].LoadsConstant(9) &&
                code[index - 1].opcode.FlowControl == FlowControl.Branch &&
                (code[index + 1].opcode == OpCodes.Stloc_0 || code[index + 1].opcode == OpCodes.Stloc_1);
        }
        // Rendering tests rows first, hit testing checks columns first. Both bounds branch to the same exit.
        bool UpperBound(int i) => code[i].opcode == OpCodes.Bge || code[i].opcode == OpCodes.Bge_S;
        if (!UpperBound(index + 1)) return false;
        return index >= 3 && Equals(code[index - 3].operand, Columns) && UpperBound(index - 2) ||
            index + 4 < code.Count && code[index + 3].LoadsConstant(14) && UpperBound(index + 4);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "SetMaterialProps")]
    private static void RecipeLayout(UIReplicatorWindow __instance, Material ___recipeBgMat, Material ___recipeIconMat)
    {
        var inv = IconSetAtlasRuntime.InvGridCount;
        var grid = new Vector4(columns, rows, inv, inv);
        ___recipeBgMat.SetVector("_Grid", grid);
        ___recipeIconMat.SetVector("_Grid", grid);
        __instance.recipeIcons.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows * 46);
        __instance.recipeBg.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows * 46);
        __instance.recipeIcons.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columns * 46);
        __instance.recipeBg.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columns * 46);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILootFilter), "SetMaterialProps")]
    private static void LootLayout(UILootFilter __instance, Material ___iconMat, int ___currentType)
    {
        var inv = IconSetAtlasRuntime.InvGridCount;
        SetLootGrid(___currentType);
        ___iconMat.SetVector("_Grid", new Vector4(lootColumns, lootRows, inv, inv));
        __instance.iconImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, lootRows * 46);
        __instance.iconImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, lootColumns * 46);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILootFilter), "RefreshWindow")]
    private static void LootWidth(UILootFilter __instance, int ___currentType, UnityEngine.UI.Text[] ___autoPickTexts)
    {
        // The drop page is arranged by enemy level, independent of item GridIndex values.
        __instance.contentTrans.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, lootRows * 46);
        __instance.contentTrans.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, lootColumns * 46);
        if (___currentType < 2)
            for (int i = 0; i < ___autoPickTexts.Length; i++)
                if (___autoPickTexts[i] != null) ___autoPickTexts[i].rectTransform.anchoredPosition = new Vector2(i % lootColumns * 46, i / lootColumns * -46);
        var rect = __instance.filterTrans;
        lastLootRect = rect;
        lootExpansion = new Vector2((lootColumns - 14) * 46, ___currentType == 2 ? 0 : (lootRows - 8) * 46);
        rect.sizeDelta += lootExpansion;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIReplicatorWindow), nameof(UIReplicatorWindow.SetSelectedRecipe))]
    private static bool Select(UIReplicatorWindow __instance, RecipeProto recipe, bool notify)
    {
        if (recipe == null || SelectIndex == null || SelectTab == null) return true;
        // Select can run before the window's first _OnOpen, so read the current GridIndex width instead of assuming 14.
        if (measuredWindow != __instance) MeasureGrid();
        if (columns == 14 && rows == 8 && recipe.GridIndex < 3000) return true;
        if (!__instance.isInstantItem && !GameMain.history.RecipeUnlocked(recipe.ID)) return false;
        int index = -1;
        if (PickerTabRouting.TryResolveRecipeSelection(recipe.GridIndex, columns, rows, out var page, out var slot))
        {
            SelectTab.Invoke(__instance, new object[] { page });
            index = slot;
        }
        SelectIndex.Invoke(__instance, new object[] { index, notify });
        return false;
    }
}
