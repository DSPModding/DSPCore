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
    private static void UIRoot_OnDestroy_Postfix(UIRoot __instance)
    {
        if (!UIRoot.instance || ReferenceEquals(UIRoot.instance, __instance)) HudRuntime.Reset();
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
    private static void UIRoot_OnUpdate_Postfix(UIRoot __instance)
    {
        if (!ReferenceEquals(__instance, UIRoot.instance)) return;
        if (BuildingWindowRuntime.HasBindings)
            BuildingWindowRuntime.Tick(GameMain.isRunning ? GameMain.mainPlayer?.factory : null);
        UiWindowManager.UpdateAllWindows();
        if (!GameMain.isRunning && VFInput.escape && !VFInput.delayedEscape && !UiInputField.HasInputFocus() &&
            UiWindowManager.TryCloseTopDialogForEscape()) VFInput.UseEscape();
        UiResearchResultDialogRuntime.Tick();
        if (HudRuntime.HasEntries && ReferenceEquals(__instance, UIRoot.instance))
        {
            var game = __instance.uiGame;
            HudRuntime.Tick(GameMain.isRunning && game != null && game.active && !DSPGame.IsMenuDemo &&
                !DSPGame.IsCombatCutscene && DSPGame.LoadDemoIndex == 0 && !VFInput.inFullscreenGUI &&
                (game.escMenu == null || !game.escMenu.active) && game.tankWindow != null
                ? game.tankWindow.transform.parent as UnityEngine.RectTransform : null);
        }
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
        HudRuntime.Collapse();
        UiWindowManager.CloseFunctionalWindows();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGame), "_OnClose")]
    private static void AfterGameClose(UIGame __instance)
    {
        if (!UIRoot.instance || ReferenceEquals(UIRoot.instance.uiGame, __instance)) HudRuntime.Reset();
        BuildingWindowRuntime.Clear();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.RemoveEntityWithComponents))]
    private static void BeforeDismantle(PlanetFactory __instance, int id) => BuildingWindowRuntime.Remove(__instance, id);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGame), "OnPlayerInspecteeChange")]
    private static void AfterInspect(UIGame __instance, EObjectType objType, int objId)
    {
        if (!BuildingWindowRuntime.HasBindings) return;
        var factory = GameMain.mainPlayer?.factory;
        if (objType != EObjectType.None || factory?.entityPool == null || objId <= 0 || objId >= factory.entityPool.Length)
        {
            BuildingWindowRuntime.Clear();
            return;
        }
        BuildingWindowRuntime.Inspect(factory, objId, ActiveInspector(__instance, ref factory.entityPool[objId]));
    }

    // Follow the final open inspector in vanilla's order for entities with multiple components.
    private static ManualBehaviour? ActiveInspector(UIGame game, ref EntityData entity)
    {
        if (entity.battleBaseId > 0 && game.battleBaseWindow.active) return game.battleBaseWindow;
        if (entity.fieldGenId > 0 && game.fieldGeneratorWindow.active) return game.fieldGeneratorWindow;
        if (entity.turretId > 0 && game.turretWindow.active) return game.turretWindow;
        if (entity.spraycoaterId > 0 && game.spraycoaterWindow.active) return game.spraycoaterWindow;
        if (entity.monitorId > 0 && game.monitorWindow.active) return game.monitorWindow;
        if (entity.dispenserId > 0 && game.dispenserWindow.active) return game.dispenserWindow;
        if (entity.stationId > 0 && game.stationWindow.active) return game.stationWindow;
        if (entity.powerExcId > 0 && game.exchangerWindow.active) return game.exchangerWindow;
        if (entity.powerGenId > 0 && game.generatorWindow.active) return game.generatorWindow;
        if (entity.powerAccId > 0 && game.accumulatorWindow.active) return game.accumulatorWindow;
        if (entity.powerNodeId > 0 && game.nodeWindow.active) return game.nodeWindow;
        if (entity.beltId > 0 && game.beltWindow.active) return game.beltWindow;
        if (entity.splitterId > 0 && game.splitterWindow.active) return game.splitterWindow;
        if (entity.inserterId > 0 && game.inserterWindow.active) return game.inserterWindow;
        if (entity.markerId > 0 && game.markerWindow.active) return game.markerWindow;
        if (entity.labId > 0 && game.labWindow.active) return game.labWindow;
        if (entity.siloId > 0 && game.siloWindow.active) return game.siloWindow;
        if (entity.ejectorId > 0 && game.ejectorWindow.active) return game.ejectorWindow;
        if (entity.fractionatorId > 0 && game.fractionatorWindow.active) return game.fractionatorWindow;
        if (entity.assemblerId > 0 && game.assemblerWindow.active) return game.assemblerWindow;
        if (entity.minerId > 0 && game.minerWindow.active) return game.minerWindow;
        if (entity.tankId > 0 && game.tankWindow.active) return game.tankWindow;
        if (entity.storageId > 0 && game.storageWindow.active) return game.storageWindow;
        return null;
    }

    // Vanilla already handled pickers, messages and inspector-specific E actions before this fallback.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIGame), nameof(UIGame.On_E_Switch))]
    private static bool BeforeInventorySwitch(UIGame __instance)
    {
        if (!__instance.active || !UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.E)) return true;
        bool vanillaActive = __instance.isAnyFunctionWindowActive || __instance.inventoryWindow.active ||
            __instance.escMenu.active || VFInput.inFullscreenGUI || __instance.communicatorIndicator.IndicatorActive ||
            __instance.dysonEditor.active || __instance.gameData.mainPlayer.fastTravelling || !__instance.gameData.mainPlayer.isAlive;
        return !UiWindowManager.TryCloseForInventory(GameMain.isRunning, UiInputField.HasInputFocus(), vanillaActive);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIGame), "_OnUpdate")]
    private static void BeforeGameInput(UIGame __instance)
    {
        if (__instance.active && GameMain.isRunning && VFInput.escape && !VFInput.delayedEscape &&
            !UiInputField.HasInputFocus() && !VFInput.inFullscreenGUI && !__instance.escMenu.active &&
            UiWindowManager.TryCloseTopDialogForEscape()) VFInput.UseEscape();
    }

    // 普通窗口只接收原版未消费的 Esc。
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGame), "_OnUpdate")]
    private static void AfterGameInput(UIGame __instance)
    {
        if (!VFInput.escape || VFInput.delayedEscape || UiInputField.HasInputFocus() || !__instance.active) return;
        bool vanillaActive = UiWindowRules.HasVanillaEscapePriority(
            __instance.isAnyFunctionWindowActive,
            __instance.escMenu != null && __instance.escMenu.active,
            VFInput.inFullscreenGUI);
        if (UiWindowRules.ShouldConsumeWindowEscape(VFInput.escape, VFInput.delayedEscape, GameMain.isRunning, vanillaActive)
            && (HudRuntime.Collapse() || UiWindowManager.TryCloseTopWindowForEscape())) VFInput.UseEscape();
    }
}
