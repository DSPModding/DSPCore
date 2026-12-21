using System;
using UnityEngine.UI;

namespace DSPCore.Examples;

/// <summary>用编辑器布局创建生产面板。Creates a production panel from a designer layout.</summary>
public sealed class PanelDesignExample : UiWindow
{
    /// <summary>在插件初始化时登记设计。Registers the design during plugin initialization.</summary>
    public static string Register(ModContext mod, string json) => mod.RegisterPanel(json);

    /// <summary>在游戏 UI 就绪后创建并绑定按钮。Creates the window and binds its button when the game UI is ready.</summary>
    public static PanelDesignExample CreatePanel(ModContext mod, string panelId, Action apply)
    {
        var window = mod.CreateWindow<PanelDesignExample>(panelId, "Production");
        var controls = window.ApplyPanel();
        controls["apply"].GetComponent<Button>().onClick.AddListener(apply.Invoke);
        return window;
    }
}
