using System.Runtime.CompilerServices;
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

    private static readonly ConditionalWeakTable<UnityEngine.UI.Text, object> RichTitleOverrides = new();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIButtonTip), nameof(UIButtonTip.SetTip))]
    private static void ApplyTooltipTitle(UIButtonTip __instance, UnityEngine.Transform parent)
    {
        if (__instance == null || __instance.titleComp == null) return;
        var title = __instance.titleComp;
        var binding = parent == null ? null : parent.GetComponent<UiTooltipBinding>();
        // SetTip measures the title itself. Restore only the labels we changed on reuse.
        if (binding != null && binding.RichTitle)
        {
            if (title.supportRichText) return;
            RichTitleOverrides.GetOrCreateValue(title);
            title.supportRichText = true;
        }
        else if (RichTitleOverrides.Remove(title)) title.supportRichText = false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGame), nameof(UIGame.ShutAllFunctionWindow))]
    private static void UIGame_ShutAllFunctionWindow_Postfix()
    {
        UiWindowManager.CloseFunctionalWindows();
    }

    // 原版消息框与游戏窗口先处理本帧输入，未消费的 Esc 才交给模组窗口。
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGame), "_OnUpdate")]
    private static void AfterGameInput(UIGame __instance)
    {
        if (!VFInput.escape || VFInput.delayedEscape || !__instance.active) return;
        bool vanillaActive = UiWindowRules.HasVanillaEscapePriority(
            __instance.isAnyFunctionWindowActive,
            __instance.escMenu != null && __instance.escMenu.active,
            VFInput.inFullscreenGUI);
        if (UiWindowRules.ShouldConsumeWindowEscape(VFInput.escape, VFInput.delayedEscape, GameMain.isRunning, vanillaActive)
            && UiWindowManager.TryCloseTopWindowForEscape()) VFInput.UseEscape();
    }
}
