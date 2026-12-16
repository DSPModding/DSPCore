using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class IconSetAtlasPatches
{
    [HarmonyPriority(Priority.First)]
    [HarmonyPrefix]
    [HarmonyPatch(typeof(IconSet), nameof(IconSet.Create))]
    private static bool PrefixIconSetCreate(IconSet __instance)
    {
        IconSetAtlasRuntime.BuildIconSet(__instance);
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(IconSet), nameof(IconSet.Destroy))]
    private static void PostfixIconSetDestroy()
    {
        IconSetAtlasRuntime.OnIconSetDestroyed();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameMain), nameof(GameMain.Begin))]
    private static void PostfixGameMainBegin()
    {
        IconSetAtlasRuntime.RefreshRuntimeBindings();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIStorageGrid), "SetRectSize")]
    [HarmonyPatch(typeof(UIItemPicker), "SetMaterialProps")]
    [HarmonyPatch(typeof(UILootFilter), "SetMaterialProps")]
    [HarmonyPatch(typeof(UIRecipePicker), "SetMaterialProps")]
    [HarmonyPatch(typeof(UISignalPicker), "SetMaterialProps")]
    [HarmonyPatch(typeof(UISignalTagPicker), "SetMaterialProps")]
    [HarmonyPatch(typeof(UIReplicatorWindow), "SetMaterialProps")]
    private static IEnumerable<CodeInstruction> ReplaceUiGridCellScale(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.Method(typeof(IconSetAtlasRuntime), nameof(IconSetAtlasRuntime.GetInvGridCount));
        foreach (var inst in instructions)
        {
            if (inst.opcode == OpCodes.Ldc_R4 && inst.operand is float f && f > 0.03999f && f < 0.04001f)
            {
                yield return new CodeInstruction(OpCodes.Call, getter) { labels = inst.labels, blocks = inst.blocks };
            }
            else
            {
                yield return inst;
            }
        }
    }
}
