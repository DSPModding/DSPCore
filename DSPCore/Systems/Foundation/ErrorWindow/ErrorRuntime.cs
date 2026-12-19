using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static class ErrorRuntime
{
    private static bool initialized;

    public static void Initialize()
    {
        if (initialized)
        {
            return;
        }

        Application.logMessageReceivedThreaded += OnLogMessageReceivedThreaded;
        initialized = true;
    }

    public static void Dispose()
    {
        if (!initialized)
        {
            return;
        }

        Application.logMessageReceivedThreaded -= OnLogMessageReceivedThreaded;
        initialized = false;
    }

    public static void RecordFatalWindowError(string errorString, string stackTrace)
    {
        DspCore.Errors.Report(new ErrorReport("DSPCore.FatalWindow", "FatalError", errorString, stackTrace));
    }

    public static void EnsureWindowButtons(UIFatalErrorTip tip)
    {
        if (tip == null || tip.resetButton == null || tip.resetButton.transform == null)
        {
            return;
        }

        EnsureButton(tip, "DSPCoreCopyButton", "复制", "Copy", -90f, _ => GUIUtility.systemCopyBuffer = BuildFatalWindowDiagnosticText(tip));
        EnsureButton(tip, "DSPCoreCloseButton", "关闭", "Close", -180f, _ => tip._Close());
    }

    private static string BuildFatalWindowDiagnosticText(UIFatalErrorTip tip)
    {
        return DspCore.Errors.BuildDiagnosticText(tip.errorLogText?.text ?? string.Empty);
    }

    private static void OnLogMessageReceivedThreaded(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert)
        {
            return;
        }

        DspCore.Errors.Report(new ErrorReport("UnityLog", type.ToString(), condition, stackTrace));
    }

    private static void EnsureButton(UIFatalErrorTip tip, string name, string zhText, string enText, float xOffset, Action<int> onClick)
    {
        var parent = tip.resetButton.transform.parent;
        if (parent == null)
        {
            return;
        }

        var existing = parent.Find(name);
        GameObject buttonObject;
        if (existing == null)
        {
            buttonObject = UnityEngine.Object.Instantiate(tip.resetButton.gameObject, parent, false);
            buttonObject.name = name;
            var rectTransform = buttonObject.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition += new Vector2(xOffset, 0f);
            }
        }
        else
        {
            buttonObject = existing.gameObject;
        }

        UiButtonCloneCleanup.Sanitize(buttonObject);
        var uiButton = buttonObject.GetComponent<UIButton>();
        if (uiButton != null)
        {
            uiButton.tips.itemId = 0;
            uiButton.tips.tipTitle = string.Empty;
            uiButton.tips.tipText = string.Empty;
            uiButton.onClick += onClick;
        }

        var label = buttonObject.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.text = Localization.isZHCN ? zhText : enText;
        }
    }
}

internal static class ErrorRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIFatalErrorTip), nameof(UIFatalErrorTip.ShowError))]
    private static void ShowError(string errorString, string stackTrace, UIFatalErrorTip __instance)
    {
        ErrorRuntime.RecordFatalWindowError(errorString, stackTrace);
        ErrorRuntime.EnsureWindowButtons(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIFatalErrorTip), nameof(UIFatalErrorTip.ShowAssertionFailed))]
    private static void ShowAssertionFailed(string errorString, string stackTrace, UIFatalErrorTip __instance)
    {
        ErrorRuntime.RecordFatalWindowError("Assertion Failed: " + errorString, stackTrace);
        ErrorRuntime.EnsureWindowButtons(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIFatalErrorTip), "_OnOpen")]
    private static void OnOpen(UIFatalErrorTip __instance)
    {
        ErrorRuntime.EnsureWindowButtons(__instance);
    }
}
