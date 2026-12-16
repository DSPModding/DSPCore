using HarmonyLib;

namespace DSPCore;

// 只存放自定义科技效果与物品属性显示的 Harmony 补丁，注册与查表逻辑在 ContentPresentationRuntime。
// Holds only the Harmony patches for custom tech effects and item property display; registration and lookups live in ContentPresentationRuntime.
internal static class ContentPresentationPatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.UnlockTechFunction))]
    private static void UnlockTechFunction(GameHistoryData __instance, int func, double value, int level)
    {
        if (!ContentPresentationRuntime.HasUnlockEffects) return;
        ContentPresentationRuntime.ApplyUnlockEffect(__instance, func, value, level);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(TechProto), nameof(TechProto.UnlockFunctionText))]
    private static void UnlockFunctionText(TechProto __instance, ref string __result)
    {
        if (__instance == null || !ContentPresentationRuntime.HasUnlockEffects) return;
        __result = ContentPresentationRuntime.AppendUnlockEffectText(__instance, __result);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ItemProto), nameof(ItemProto.GetPropName))]
    private static void GetPropName(ItemProto __instance, int index, ref string __result)
    {
        if (__instance == null || !ContentPresentationRuntime.HasItemProperties) return;
        __result = ContentPresentationRuntime.ResolveItemPropertyName(__instance, index, __result);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ItemProto), nameof(ItemProto.GetPropValue))]
    private static void GetPropValue(ItemProto __instance, int index, ref string __result)
    {
        if (__instance == null || !ContentPresentationRuntime.HasItemProperties) return;
        __result = ContentPresentationRuntime.ResolveItemPropertyValue(__instance, index, __result);
    }
}
