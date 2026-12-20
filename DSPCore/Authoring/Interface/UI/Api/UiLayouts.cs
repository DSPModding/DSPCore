using System;
using UnityEngine;

namespace DSPCore;

/// <summary>向布局编辑器声明面板并应用设计。Declares panels for the layout editor and applies designs.</summary>
public static partial class Ui
{
    /// <summary>登记尚未创建的面板，同一模组和面板编号重复登记时替换设计。Registers an unbuilt panel, replacing the design for the same owner and ID.</summary>
    public static void RegisterPanel(this ModContext mod, string panelId, string json)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        UiLayoutRuntime.Register(mod.Guid, panelId, json);
    }

    /// <summary>为窗口内的控件指定稳定编号。Assigns a stable control ID within its window.</summary>
    public static RectTransform WithLayoutId(this RectTransform control, string id)
    {
        if (!control) throw new ArgumentNullException(nameof(control));
        UiLayoutRuntime.Identify(control, id);
        return control;
    }

    /// <summary>将已登记的设计应用到窗口，返回可供业务代码绑定的控件。Applies a registered design and returns controls for business bindings.</summary>
    public static System.Collections.Generic.IReadOnlyDictionary<string, RectTransform> ApplyPanel(this UiWindow window, ModContext mod, string panelId)
    {
        if (!window) throw new ArgumentNullException(nameof(window));
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return UiLayoutRuntime.ApplyRegistered(window, mod.Guid, panelId);
    }

    /// <summary>应用单面板 JSON，返回可绑定事件的控件。Applies single-panel JSON and returns controls for event binding.</summary>
    public static System.Collections.Generic.IReadOnlyDictionary<string, RectTransform> ApplyLayout(this UiWindow window, string json)
    {
        if (!window) throw new ArgumentNullException(nameof(window));
        return UiLayoutRuntime.Apply(window, UiLayoutRuntime.Read(json));
    }
}
