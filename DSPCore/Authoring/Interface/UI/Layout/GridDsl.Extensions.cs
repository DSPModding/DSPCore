#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

public static partial class GridDsl
{
    /// <summary>创建垂直居中的文本输入节点。Creates a vertically centered text input node.</summary>
    public static LayoutLeaf<UiInputField> InputFieldNode(string text = "", string placeholder = "") =>
        new("input-node", (_, root, _) => Ui.InputField(root, 0f, (root.sizeDelta.y - UiInputField.Height) / 2f,
            root.sizeDelta.x, text, placeholder));

    /// <summary>创建提交时写回选项的文本输入节点。Creates a text input node that writes to the option on submission.</summary>
    public static LayoutLeaf<UiInputField> InputFieldNode(OptionEntry<string> option, Action<string> onChanged = null,
        string placeholder = "") => new("input-node", (_, root, _) => Ui.InputField(root, 0f,
            (root.sizeDelta.y - UiInputField.Height) / 2f, root.sizeDelta.x, option, onChanged, placeholder));

    /// <summary>创建按闭区间校验的数值输入节点。Creates a number field node with inclusive bounds.</summary>
    public static LayoutLeaf<UiInputField> NumberFieldNode(double value = 0, double min = double.MinValue,
        double max = double.MaxValue, string placeholder = "") => new("number-node", (_, root, _) =>
            Ui.NumberField(root, 0f, (root.sizeDelta.y - UiInputField.Height) / 2f, root.sizeDelta.x, value, min, max, placeholder));

    /// <summary>
    /// 使用语义色板和材质模式校准的文本节点，防止普通文本出现 5x HDR 过曝。
    /// Text node styled with calibrated semantic tone and material mode to avoid 5x HDR bloom blow-out.
    /// </summary>
    internal static LayoutLeaf<Text> TextNode(string text, UiTextTone tone, int fontSize = UiPageLayout.BodyFontSize,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false,
        UiTextMaterialMode materialMode = UiTextMaterialMode.Default) {
        return new("text-node", (_, parent, objectName) => {
            Text built = UiPageLayout.AddCenteredText(parent, 0f, 0f, parent.sizeDelta.x, parent.sizeDelta.y,
                text, fontSize, tone, anchor, objectName, wrap, materialMode);
            return built;
        });
    }

    /// <summary>
    /// 创建垂直居中的进度条节点。
    /// Creates a vertically centered progress bar node.
    /// </summary>
    internal static LayoutLeaf<UiProgressBar> ProgressBarNode(float initialProgress = 0f, float height = 10f,
        Color? fillColor = null, Color? trackColor = null) {
        UiPagingValidation.RequireFinite(initialProgress, nameof(initialProgress));
        return new("progress-bar-node", (_, root, objectName) => {
            float barHeight = Math.Min(height, root.sizeDelta.y);
            float top = Math.Max(0f, (root.sizeDelta.y - barHeight) * 0.5f);
            var bar = UiProgressBar.CreateProgressBar(root, objectName, 0f, top, root.sizeDelta.x, barHeight,
                fillColor, trackColor);
            bar.Progress = initialProgress;
            return bar;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式布尔配置项的复选框节点，窗口释放时自动退订。
    /// Checkbox node two-way bound to a reactive DSPCore boolean option entry with automatic cleanup on window free.
    /// </summary>
    public static LayoutLeaf<UiCheckBox> CheckBoxNode(OptionEntry<bool> option, string label,
        Action<bool> onChanged = null, int fontSize = UiPageLayout.BodyFontSize) {
        return new("checkbox-node", (wnd, root, objectName) => {
            float cy = root.sizeDelta.y / 2f;
            var cb = wnd.AddCheckBox(root, 0f, cy, option, label, onChanged, fontSize);
            return cb;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的滑条节点。
    /// Slider node two-way bound to a reactive DSPCore option entry.
    /// </summary>
    public static LayoutLeaf<UiSlider> SliderNode<T>(OptionEntry<T> option, UiWindow.ValueMapper<T> mapper,
        Action<T> onChanged = null, string format = "G", float width = 0f) {
        return new("slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float sliderW = width > 0f ? Math.Min(SafeExtent(width), cellW) : cellW;
            var slider = wnd.AddSlider(root, 0f, cellH / 2f, option, mapper, onChanged, format, sliderW);
            return slider;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的离散值滑条节点。
    /// Slider node two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    public static LayoutLeaf<UiSlider> SliderNode<T>(OptionEntry<T> option, T[] valueList,
        Action<T> onChanged = null, string format = "G", float width = 0f) {
        return new("slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float sliderW = width > 0f ? Math.Min(SafeExtent(width), cellW) : cellW;
            var slider = wnd.AddSlider(root, 0f, cellH / 2f, option, valueList, onChanged, format, sliderW);
            return slider;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的标签加滑条节点。
    /// Labeled slider node two-way bound to a reactive DSPCore option entry.
    /// </summary>
    public static LayoutLeaf<UiSlider> LabeledSliderNode<T>(OptionEntry<T> option, string label, UiWindow.ValueMapper<T> mapper,
        Action<T> onChanged = null, string format = "G", int fontSize = UiPageLayout.BodyFontSize) {
        return new("labeled-slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(root, 0f, cy, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap);
            float sliderW = SafeExtent(cellW - labelW - gap);
            var slider = wnd.AddSlider(root, labelW + gap, cy, option, mapper, onChanged, format, sliderW);
            return slider;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式整数索引配置项的标签加下拉框节点。
    /// Labeled dropdown node two-way bound to a reactive DSPCore integer option entry.
    /// </summary>
    public static LayoutLeaf<UiComboBox> LabeledComboBoxNode(OptionEntry<int> option, string label, string[] items,
        Action<int> onChanged = null, int fontSize = UiPageLayout.BodyFontSize) {
        return new("labeled-combo-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(root, 0f, cy, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap);
            float comboW = SafeExtent(cellW - labelW - gap);
            var combo = wnd.AddComboBox(root, labelW + gap, cy, fontSize)
                .WithItems(items).WithSize(comboW, cellH).BindOption(option, onChanged);
            OptionBindingCleanup.AttachCleanup(combo.gameObject, wnd, combo.Unbind);
            return combo;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式枚举配置项的标签加下拉框节点。
    /// Labeled dropdown node two-way bound to a reactive DSPCore enum option entry.
    /// </summary>
    public static LayoutLeaf<UiComboBox> LabeledComboBoxNode<TEnum>(OptionEntry<TEnum> option, string label, string[] items,
        Action<TEnum> onChanged = null, int fontSize = UiPageLayout.BodyFontSize)
        where TEnum : struct, Enum {
        return new("labeled-combo-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(root, 0f, cy, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap);
            float comboW = SafeExtent(cellW - labelW - gap);
            var combo = wnd.AddComboBox(root, labelW + gap, cy, fontSize)
                .WithItems(items).WithSize(comboW, cellH).BindOption(option, onChanged);
            OptionBindingCleanup.AttachCleanup(combo.gameObject, wnd, combo.Unbind);
            return combo;
        });
    }
}
