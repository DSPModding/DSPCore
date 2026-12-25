#nullable disable
using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// DSPCore UI 窗口的创建、释放与 Unity 生命周期转发管理器。
/// Manager for creating, freeing, and forwarding Unity lifecycle events to DSPCore UI windows.
/// </summary>
internal static class UiWindowManager
{
    private static readonly List<ManualBehaviour> Windows = new(4);
    private static readonly HashSet<ManualBehaviour> Releasing = new();
    // Window callbacks may create or destroy windows during iteration.
    private static ManualBehaviour[] snapshot = Array.Empty<ManualBehaviour>();

    /// <summary>
    /// 指示当前窗口集合是否已接入 UIRoot 生命周期。
    /// Indicates whether the current window set has been initialized against UIRoot.
    /// </summary>
    internal static bool Initialized { get; private set; }

    /// <summary>
    /// 初始化 DSPCore UI 控件和窗口模板对象。
    /// Initializes DSPCore UI control and window template objects.
    /// </summary>
    internal static void InitBaseObjects()
    {
        UiWindow.InitBaseObject();
        UiCheckButton.InitBaseObject();
        UiCheckBox.InitBaseObject();
        UiComboBox.InitBaseObject();
        UiCornerComboBox.InitBaseObject();
        UiFlatButton.InitBaseObject();
        UiImageButton.InitBaseObject();
    }

    /// <summary>
    /// 创建并登记一个 DSPCore UI 窗口。
    /// Creates and registers a DSPCore UI window.
    /// </summary>
    internal static T CreateWindow<T>(string name, string title = "") where T : UiWindow
        => CreateWindow<T>(null, name, title);

    internal static T CreateWindow<T>(ModContext owner, string name, string title) where T : UiWindow
    {
        var win = UiWindow.InstantiateWindow<T>(name, title, owner);
        if (win)
        {
            Windows.Add(win);
            snapshot = Windows.ToArray();
        }

        return win;
    }

    /// <summary>
    /// 释放并销毁一个已登记窗口。
    /// Frees and destroys a registered window.
    /// </summary>
    internal static void DestroyWindow(ManualBehaviour win)
    {
        if (ReferenceEquals(win, null)) return;
        if (Windows.Remove(win)) snapshot = Windows.ToArray();
        if (win == null || win.destroyed || !Releasing.Add(win)) return;
        try
        {
            try { win._Free(); }
            catch (Exception ex) { LogWindowFailure(win, "free", ex); }
            try { win._Destroy(); }
            catch (Exception ex) { LogWindowFailure(win, "destroy", ex); }
        }
        finally { Releasing.Remove(win); }
    }

    internal static IEnumerable<UiWindow> LiveWindows()
    {
        foreach (var win in snapshot)
            if (win != null && !win.destroyed && win is UiWindow window) yield return window;
    }

    internal static void InitAllWindows()
    {
        if (Initialized || !UIRoot.instance)
        {
            return;
        }

        InitBaseObjects();
        Initialized = true;
        var windows = snapshot;
        for (int i = 0; i < windows.Length; i++)
        {
            var win = windows[i];
            if (win == null || win.destroyed) continue;
            try { win._Init(win.data); }
            catch (Exception ex) { LogWindowFailure(win, "initialization", ex); }
        }
    }

    internal static void FreeAllWindows()
    {
        Initialized = false;
        var closing = snapshot;
        Windows.Clear();
        snapshot = Array.Empty<ManualBehaviour>();
        BuildingWindowRuntime.Clear();
        for (int i = 0; i < closing.Length; i++) DestroyWindow(closing[i]);
    }

    internal static void UpdateAllWindows()
    {
        var windows = snapshot;
        for (int i = 0; i < windows.Length; i++)
        {
            var win = windows[i];
            if (win == null || win.destroyed) continue;
            try { win._Update(); }
            catch (Exception ex) { LogWindowFailure(win, "update", ex); }
        }
    }

    internal static void CloseFunctionalWindows()
    {
        var windows = snapshot;
        BuildingWindowRuntime.Clear();
        for (int i = 0; i < windows.Length; i++)
        {
            var win = windows[i];
            if (win == null || win.destroyed || !(win is UiWindow theWin)) continue;
            try
            {
                if (!theWin.IsWindowFunctional()) continue;
                theWin.TryClose();
            }
            catch (Exception ex)
            {
                LogWindowFailure(win, "close", ex);
            }
        }
    }

    internal static bool TryCloseForInventory(bool gameRunning, bool inputting, bool vanillaActive) =>
        gameRunning && !inputting && !vanillaActive && TryCloseTopWindow();

    internal static void ConsumeDialogEscape()
    {
        if (VFInput.escape && !VFInput.delayedEscape && !UiInputField.HasInputFocus() && TryCloseTopDialogForEscape())
            VFInput.UseEscape();
    }

    internal static bool TryCloseTopDialogForEscape() => TryCloseTopWindow(dialogOnly: true);

    internal static bool TryCloseTopWindowForEscape() => TryCloseTopWindow();

    private static bool TryCloseTopWindow(bool dialogOnly = false)
    {
        UiWindow top = null;
        int topOrder = int.MinValue;
        var windows = snapshot;
        for (int i = 0; i < windows.Length; i++)
        {
            var win = windows[i];
            if (win == null || win.destroyed || !win.active || !(win is UiWindow theWin)) continue;
            int order;
            try
            {
                if (!theWin.IsWindowFunctional()) continue;
                order = win.transform != null ? win.transform.GetSiblingIndex() : i;
            }
            catch (Exception ex)
            {
                LogWindowFailure(win, "input check", ex);
                continue;
            }

            if (top == null || order >= topOrder)
            {
                top = theWin;
                topOrder = order;
            }
        }

        if (top == null || (dialogOnly && top is not UiDialogWindow))
        {
            return false;
        }

        try { top.TryClose(); }
        catch (Exception ex) { LogWindowFailure(top, "input close", ex); }
        return true;
    }

    private static void LogWindowFailure(ManualBehaviour win, string stage, Exception ex)
    {
        string label = "(unknown window)";
        try
        {
            if (win != null && !string.IsNullOrEmpty(win.name)) label = win.name;
        }
        catch (Exception)
        {
        }

        ReportFailure((win as UiWindow)?.Owner, label, stage, ex);
    }

    internal static void ReportFailure(ModContext owner, string label, string stage, Exception ex,
        ErrorDiagnosticContext context = null)
    {
        var message = $"DSPCore window '{label}' {stage} failed: {ex.Message}";
        owner?.ReportError(ex.GetType().FullName, message, ex.ToString(), context);
        DspCore.Logger?.LogError($"{owner?.Guid} {message}\n{ex}");
    }
}
