using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 提供 UI 节点创建的抽象入口，运行时适配层负责连接 Unity GameObject。
/// Provides an abstract entry point for UI node creation; runtime adapters connect it to Unity GameObjects.
/// </summary>
public sealed class UiNodeFactory
{
    /// <summary>
    /// 创建一个按钮描述。
    /// Creates a button descriptor.
    /// </summary>
    /// <param name="id">按钮 ID。Button id.</param>
    /// <param name="title">按钮标题。Button title.</param>
    /// <param name="tooltip">按钮提示。Button tooltip.</param>
    /// <returns>按钮描述。Button descriptor.</returns>
    public UiButtonDescriptor Button(string id, string title, string tooltip)
    {
        return new UiButtonDescriptor(id, title, tooltip);
    }

    /// <summary>
    /// 克隆原版按钮并清理旧监听、data 和 Localizer，再绑定独立点击事件与提示，调用方负责销毁副本。
    /// Clones a vanilla button, clears old listeners, data, and Localizers, then binds an independent click event and tooltip; the caller owns the clone.
    /// </summary>
    public static UIButton CloneButton(GameObject template, Transform parent, UiButtonDescriptor descriptor, UnityAction click)
    {
        if (template == null || template.GetComponent<Button>() == null || template.GetComponent<UIButton>() == null)
            throw new System.ArgumentException("The template must have Button and UIButton components.", nameof(template));
        if (parent == null) throw new System.ArgumentNullException(nameof(parent));
        if (descriptor == null) throw new System.ArgumentNullException(nameof(descriptor));
        if (click == null) throw new System.ArgumentNullException(nameof(click));
        var clone = Object.Instantiate(template, parent, false);
        clone.name = descriptor.Id;
        UiButtonCloneCleanup.Sanitize(clone);
        var button = clone.GetComponent<Button>()!;
        button.onClick.AddListener(click);
        var ui = clone.GetComponent<UIButton>()!;
        ui.tips.itemId = 0;
        ui.tips.tipTitle = descriptor.Title;
        ui.tips.tipText = descriptor.Tooltip;
        return ui;
    }
}
