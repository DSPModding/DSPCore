using System;
using UnityEngine;

namespace DSPCore;

/// <summary>向布局编辑器声明面板并应用设计。Declares panels for the layout editor and applies designs.</summary>
public static partial class Ui
{
    /// <summary>登记或替换设计并返回面板编号，省略归属时沿用绑定身份。Registers or replaces a design and returns its panel ID, defaulting to the bound owner.</summary>
    public static string RegisterPanel(this ModContext mod, string json)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return UiLayoutRuntime.Register(mod.Guid, json);
    }

    /// <summary>为窗口内的控件指定稳定编号。Assigns a stable control ID within its window.</summary>
    public static RectTransform WithLayoutId(this RectTransform control, string id)
    {
        if (!control) throw new ArgumentNullException(nameof(control));
        UiLayoutRuntime.Identify(control, id);
        return control;
    }

    /// <summary>按窗口名或指定编号应用当前模组的设计，返回控件映射。Applies this mod’s design by window name or explicit ID and returns the control map.</summary>
    public static System.Collections.Generic.IReadOnlyDictionary<string, RectTransform> ApplyPanel(this UiWindow window, string? panelId = null)
    {
        if (!window) throw new ArgumentNullException(nameof(window));
        var owner = window.Owner ?? throw new InvalidOperationException("Create the window with mod.CreateWindow first.");
        return UiLayoutRuntime.ApplyRegistered(window, owner.Guid, panelId ?? window.name);
    }

    /// <summary>应用单面板 JSON，返回可绑定事件的控件。Applies single-panel JSON and returns controls for event binding.</summary>
    public static System.Collections.Generic.IReadOnlyDictionary<string, RectTransform> ApplyLayout(this UiWindow window, string json)
    {
        if (!window) throw new ArgumentNullException(nameof(window));
        return UiLayoutRuntime.Apply(window, UiLayoutRuntime.Read(json, window.Owner?.Guid));
    }
}
