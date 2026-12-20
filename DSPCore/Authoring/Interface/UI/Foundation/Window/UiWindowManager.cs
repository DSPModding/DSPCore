#nullable disable
using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// DSPCore UI 窗口的创建、释放与 Unity 生命周期转发管理器。
/// Manager for creating, freeing, and forwarding Unity lifecycle events to DSPCore UI windows.
/// </summary>
public static class UiWindowManager
{
    private static readonly List<ManualBehaviour> Windows = new(4);
    // Window callbacks may create or destroy windows during iteration.
    private static ManualBehaviour[] snapshot = Array.Empty<ManualBehaviour>();

    /// <summary>
    /// 指示当前窗口集合是否已接入 UIRoot 生命周期。
    /// Indicates whether the current window set has been initialized against UIRoot.
    /// </summary>
    public static bool Initialized { get; private set; }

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
    public static T CreateWindow<T>(string name, string title = "") where T : UiWindow
    {
        var win = UiWindow.InstantiateWindow<T>(name, title);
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
    public static void DestroyWindow(ManualBehaviour win)
    {
        if (win == null)
        {
            return;
        }

        if (Windows.Remove(win)) snapshot = Windows.ToArray();
        try { win._Free(); }
        catch (Exception ex) { LogWindowFailure(win, "free", ex); }
        try { win._Destroy(); }
        catch (Exception ex) { LogWindowFailure(win, "destroy", ex); }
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
        for (int i = 0; i < closing.Length; i++)
        {
            var win = closing[i];
            if (win == null || win.destroyed) continue;
            try { win._Free(); }
            catch (Exception ex) { LogWindowFailure(win, "free", ex); }
            try { win._Destroy(); }
            catch (Exception ex) { LogWindowFailure(win, "destroy", ex); }
        }
    }

    internal static void UpdateAllWindows()
    {
        if (!GameMain.isRunning)
        {
            return;
        }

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

    internal static bool TryCloseTopWindowForEscape()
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
                LogWindowFailure(win, "escape check", ex);
                continue;
            }

            if (top == null || order >= topOrder)
            {
                top = theWin;
                topOrder = order;
            }
        }

        if (top == null)
        {
            return false;
        }

        try { top.TryClose(); }
        catch (Exception ex) { LogWindowFailure(top, "escape close", ex); }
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

        DspCore.Logger?.LogError($"DSPCore window '{label}' {stage} failed: {ex}");
    }
}
