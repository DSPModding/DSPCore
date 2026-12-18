using HarmonyLib;

namespace DSPCore;

/// <summary>
/// DSPCore UI 窗口生命周期的运行时补丁。
/// Runtime patches for DSPCore UI window lifecycle.
/// </summary>
internal static class UiWindowRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIRoot), "_OnDestroy")]
    private static void UIRoot_OnDestroy_Postfix()
    {
        UiWindowManager.FreeAllWindows();
        UiResearchResultDialogRuntime.Reset();
        TabRuntime.Reset();
        PickerRuntime.Reset();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIRoot), "_OnOpen")]
    private static void UIRoot_OnOpen_Postfix()
    {
        UiWindowManager.InitAllWindows();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIRoot), "_OnUpdate")]
    private static void UIRoot_OnUpdate_Postfix()
    {
        UiWindowManager.UpdateAllWindows();
        UiResearchResultDialogRuntime.Tick();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIButtonTip), nameof(UIButtonTip.Create))]
    private static void ApplyTooltipTitle(UnityEngine.Transform parent, UIButtonTip __result)
    {
        if (parent == null || __result == null || __result.titleComp == null) return;
        var binding = parent.GetComponent<UiTooltipBinding>();
        if (binding != null && binding.RichTitle) __result.titleComp.supportRichText = true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGame), nameof(UIGame.ShutAllFunctionWindow))]
    private static void UIGame_ShutAllFunctionWindow_Postfix()
    {
        UiWindowManager.CloseFunctionalWindows();
    }
}
