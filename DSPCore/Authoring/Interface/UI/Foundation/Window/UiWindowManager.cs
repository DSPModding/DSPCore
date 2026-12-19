#nullable disable
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// DSPCore UI 窗口的创建、释放与 Unity 生命周期转发管理器。
/// Manager for creating, freeing, and forwarding Unity lifecycle events to DSPCore UI windows.
/// </summary>
public abstract class UiWindowManager
{
    private static readonly List<ManualBehaviour> Windows = new(4);
    // Window callbacks may create or destroy windows during iteration.
    private static ManualBehaviour[] snapshot = System.Array.Empty<ManualBehaviour>();

    /// <summary>
    /// 指示当前窗口集合是否已接入 UIRoot 生命周期。
    /// Indicates whether the current window set has been initialized against UIRoot.
    /// </summary>
    public static bool Initialized { get; private set; }

    /// <summary>
    /// 初始化 DSPCore UI 控件和窗口模板对象。
    /// Initializes DSPCore UI control and window template objects.
    /// </summary>
    public static void InitBaseObjects()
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
        var win = UiWindow.Create<T>(name, title);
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
        win._Free();
        win._Destroy();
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
        foreach (var win in snapshot)
        {
            if (win != null && !win.destroyed) win._Init(win.data);
        }
    }

    internal static void FreeAllWindows()
    {
        Initialized = false;
        var closing = snapshot;
        Windows.Clear();
        snapshot = System.Array.Empty<ManualBehaviour>();
        foreach (var win in closing)
        {
            if (win == null || win.destroyed) continue;
            win._Free();
            win._Destroy();
        }
    }

    internal static void UpdateAllWindows()
    {
        if (GameMain.isPaused || !GameMain.isRunning)
        {
            return;
        }

        foreach (var win in snapshot)
        {
            if (win != null && !win.destroyed) win._Update();
        }
    }

    internal static void CloseFunctionalWindows()
    {
        foreach (var win in snapshot)
        {
            if (win != null && !win.destroyed && win is UiWindow theWin && theWin.IsWindowFunctional())
            {
                theWin.TryClose();
            }
        }
    }
}
