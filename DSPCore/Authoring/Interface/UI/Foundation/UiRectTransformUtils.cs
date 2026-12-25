#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 提供矩形定位和原版按钮扩展。
/// Provides rectangle positioning and vanilla button extensions.
/// </summary>
internal static class UiRectTransformUtils {
    /// <summary>相对父容器左上角定位。Positions the component relative to the parent's top left.</summary>
    /// <param name="cmp">组件，类型为Component表示可以传入任何类型组件（例如Button、Image等）</param>
    /// <param name="left">cmp左上角在parent左上角的往右多少</param>
    /// <param name="top">cmp左上角在parent左上角的往下多少</param>
    /// <param name="parent">如果不为空，可以重设cmp的parent</param>
    /// <returns>cmp的transform</returns>
    public static RectTransform NormalizeRectWithTopLeft(Component cmp, float left, float top,
        Transform parent = null) {
        //只有UI相关的元素，transform才是RectTransform
        if (cmp.transform is not RectTransform rect) return null;
        //如果parent不为空，可以重设cmp的parent
        if (parent != null) {
            rect.SetParent(parent, false);
        }
        //锚点矩形的左下角是父容器的左上角，锚点矩形的右上角是父容器的左上角
        //anchorMin和anchorMax相等时，UI元素的大小不会随父容器大小变化而自动调整
        rect.anchorMin = new(0f, 1f);
        rect.anchorMax = new(0f, 1f);
        //UI元素自身的参考点为左上角。这意味着：
        //当设置位置时，是以元素的左上角为基准点
        //当旋转元素时，会围绕左上角旋转
        //当缩放元素时，左上角位置保持不变
        rect.pivot = new(0f, 1f);
        //UI元素的pivot点相对于锚点的偏移量。由于传入的是2D UI，所以z为0
        rect.anchoredPosition3D = new(left, -top, 0f);
        return rect;
    }

    /// <summary>按组件左侧中点定位。Positions the component by its left midpoint.</summary>
    /// <param name="cmp">目标组件</param>
    /// <param name="left">距父节点左上角向右偏移</param>
    /// <param name="top">距父节点左上角向下偏移</param>
    /// <param name="parent">可选父节点，非空时会重新挂载</param>
    /// <param name="height">可选的控件高度。Optional control height.</param>
    public static RectTransform NormalizeRectWithMidLeft(Component cmp, float left, float top,
        Transform parent = null, float? height = null) {
        RectTransform rect = NormalizeRectWithTopLeft(cmp, left, top, parent);
        rect.pivot = new(0f, 0.5f);
        if (height.HasValue) rect.sizeDelta = new(rect.sizeDelta.x, height.Value);
        rect.anchoredPosition3D = new(left, -top, 0f);
        return rect;
    }

    /// <summary>相对父容器右上角定位。Positions the component relative to the parent's top right.</summary>
    public static RectTransform NormalizeRectWithTopRight(Component cmp, float right, float top,
        Transform parent = null) {
        if (cmp.transform is not RectTransform rect) return null;
        if (parent != null) {
            rect.SetParent(parent, false);
        }
        rect.anchorMax = new(1f, 1f);
        rect.anchorMin = new(1f, 1f);
        rect.pivot = new(1f, 1f);
        rect.anchoredPosition3D = new(-right, -top, 0f);
        return rect;
    }

    /// <summary>相对父容器左下角定位。Positions the component relative to the parent's bottom left.</summary>
    public static RectTransform NormalizeRectWithBottomLeft(Component cmp, float left, float bottom,
        Transform parent = null) {
        if (cmp.transform is not RectTransform rect) return null;
        if (parent != null) {
            rect.SetParent(parent, false);
        }
        rect.anchorMax = new(0f, 0f);
        rect.anchorMin = new(0f, 0f);
        rect.pivot = new(0f, 0f);
        rect.anchoredPosition3D = new(left, bottom, 0f);
        return rect;
    }

    /// <summary>按四边距离拉伸控件。Stretches the control with the specified edge offsets.</summary>
    public static RectTransform NormalizeRectWithMargin(Component cmp, float top, float left, float bottom, float right,
        Transform parent = null) {
        if (cmp.transform is not RectTransform rect) return null;
        if (parent != null) {
            rect.SetParent(parent, false);
        }
        rect.anchoredPosition3D = Vector3.zero;
        rect.localScale = Vector3.one;
        rect.anchorMax = Vector2.one;
        rect.anchorMin = Vector2.zero;
        rect.pivot = new(0.5f, 0.5f);
        rect.offsetMax = new(-right, -top);
        rect.offsetMin = new(left, bottom);
        return rect;
    }

    /// <summary>将锚点与轴心设为居中并可选地调整尺寸。Centers the anchors and pivot and optionally sets the size.</summary>
    public static RectTransform NormalizeRectCenter(GameObject go, float width = 0, float height = 0) {
        if (go.transform is not RectTransform rect) return null;
        rect.anchorMax = new(0.5f, 0.5f);
        rect.anchorMin = new(0.5f, 0.5f);
        rect.pivot = new(0.5f, 0.5f);
        if (width > 0 && height > 0) {
            rect.sizeDelta = new(width, height);
        }
        return rect;
    }

    /// <summary>按左侧中点设置位置。Positions the control by its left midpoint.</summary>
    public static void SetPosition(this Text text, float x, float y) {
        NormalizeRectWithMidLeft(text, x, y);
    }

    /// <summary>按左侧中点设置位置。Positions the control by its left midpoint.</summary>
    public static void SetPosition(this UiSlider slider, float x, float y) {
        NormalizeRectWithMidLeft(slider, x, y);
    }

    /// <summary>获取等宽分栏的起点和单栏宽度。Gets the starting coordinate and width of an equal-width column.</summary>
    /// <param name="index">当前栏位索引（从 0 开始）</param>
    /// <param name="count">总栏位数</param>
    /// <param name="totalPx">可用总宽度（像素）。默认内容区宽度为 1082。</param>
    /// <returns>(起始X, 栏位宽度)</returns>
    public static (float, float) GetPosition(int index, int count, float totalPx = 1082f) {
        float targetLen = (totalPx - (count - 1) * 20f) / count;
        float targetPx = index * (targetLen + 20);
        return (targetPx, targetLen);
    }

    /// <summary>按本地化键更新按钮标签和已有 Localizer，缺少翻译时显示原文。Updates the label and any Localizer from a key, falling back to the original text.</summary>
    internal static void SetText(UIButton button, string textKey) {
        if (button == null) throw new ArgumentNullException(nameof(button));
        var node = button.transform.Find("button-text");
        if (node == null) return;
        string key = textKey ?? string.Empty;
        string translated = key.Translate();
        var localizer = node.GetComponent<Localizer>();
        if (localizer != null) {
            localizer.stringKey = key;
            localizer.translation = translated;
        }
        var label = node.GetComponent<Text>();
        if (label != null) label.text = translated;
    }

    /// <summary>克隆按钮，清除模板监听和本地化组件，再绑定独立的点击事件及提示键。Clones a button, strips template listeners and localizers, then binds an independent click handler and translated tooltip.</summary>
    internal static UIButton Clone(UIButton button, Transform parent, string id, string titleKey, Action onClick, string tooltipKey = "") {
        if (button == null) throw new ArgumentNullException(nameof(button));
        if (button.GetComponent<Button>() == null) throw new ArgumentException("The template requires a Button.", nameof(button));
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A button ID is required.", nameof(id));
        if (onClick == null) throw new ArgumentNullException(nameof(onClick));
        var clone = UnityEngine.Object.Instantiate(button.gameObject, parent, false);
        clone.name = id;
        UiButtonCloneCleanup.Sanitize(clone);
        var ui = clone.GetComponent<UIButton>();
        ui.button.onClick.AddListener(onClick.Invoke);
        ui.tips.itemId = 0;
        ui.tips.tipTitle = (titleKey ?? string.Empty).Translate();
        ui.tips.tipText = (tooltipKey ?? string.Empty).Translate();
        return ui;
    }
}

public static partial class Ui {
    /// <summary>用本地化键更新按钮标签。Updates a button label from a localization key.</summary>
    public static void SetText(this UIButton button, string textKey) => UiRectTransformUtils.SetText(button, textKey);

    /// <summary>复制原版按钮并独立绑定点击事件和提示。Clones a vanilla button with an independent click handler and tooltip.</summary>
    public static UIButton Clone(this UIButton button, Transform parent, string id, string titleKey, Action onClick,
        string tooltipKey = "") => UiRectTransformUtils.Clone(button, parent, id, titleKey, onClick, tooltipKey);
}
