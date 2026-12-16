using System;
using HarmonyLib;

namespace DSPCore;

internal static class NewGamePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.SetForNewGame))]
    private static void SetForNewGame(GameData __instance)
    {
        NewGameRuntime.RunNewGameCallbacks(__instance, IsDemoGame(), IsLoadingSave(), ReportCallbackError);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGalaxySelect), "_OnOpen")]
    private static void OnGalaxySelectOpen(UIGalaxySelect __instance)
    {
        NewGameRuntime.ResetForNewGalaxySelect();
        NewGameUiProjection.Rebuild(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGalaxySelect), nameof(UIGalaxySelect.UpdateUIDisplay))]
    private static void UpdateGalaxyDisplay(UIGalaxySelect __instance)
    {
        NewGameUiProjection.Sync(__instance);
    }

    private static bool IsDemoGame()
    {
        return DSPGame.LoadDemoIndex > 0 || DSPGame.IsMenuDemo || DSPGame.IsCombatCutscene;
    }

    private static bool IsLoadingSave()
    {
        return !string.IsNullOrEmpty(DSPGame.LoadFile);
    }

    private static void ReportCallbackError(string ownerModGuid, Exception exception)
    {
        DspCore.Errors.ReportException(ownerModGuid, exception, new ErrorDiagnosticContext(Note: "New-game callback failed."));
    }
}
