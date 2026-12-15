using HarmonyLib;

namespace DSPCore;

internal static partial class OptionRuntime
{
    private static readonly System.Reflection.MethodInfo? OpenMethod = AccessTools.Method(typeof(ManualBehaviour), "_Open");

    public static void OpenWindow()
    {
        if (!(UIRoot.instance?.optionWindow is UIOptionWindow optionWindow) || !optionWindow)
        {
            DspCore.Logger?.LogWarning("DSPCore option page cannot open before the vanilla option window is initialized.");
            return;
        }

        AccessOpen(optionWindow);
        OptionPageRuntime.SetTabIndex(optionWindow);
    }

    public static void OpenGlobalSavesWindow()
    {
        DspCore.Logger?.LogInfo("DSPCore GlobalSaves has no player-facing window; global data remains available through the Saves API.");
    }

    private static void AccessOpen(UIOptionWindow optionWindow)
    {
        if (OpenMethod == null)
        {
            DspCore.Logger?.LogWarning("DSPCore could not open the vanilla option window through ManualBehaviour._Open.");
            return;
        }

        OpenMethod.Invoke(optionWindow, null);
    }
}
