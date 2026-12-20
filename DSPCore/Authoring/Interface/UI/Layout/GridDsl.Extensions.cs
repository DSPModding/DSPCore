#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

public static partial class GridDsl
{
    /// <summary>
    /// 使用语义色板和材质模式校准的文本节点，防止普通文本出现 5x HDR 过曝。
    /// Text node styled with calibrated semantic tone and material mode to avoid 5x HDR bloom blow-out.
    /// </summary>
    public static LayoutLeaf<Text> TextNode(string text, UiTextTone tone, int fontSize = UiPageLayout.BodyFontSize,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false,
        UiTextMaterialMode materialMode = UiTextMaterialMode.Default) {
        return new("text-node", (_, parent, objectName) => {
            Text built = UiPageLayout.AddCenteredText(parent, text, fontSize, tone, anchor,
                0f, 0f, parent.sizeDelta.x, parent.sizeDelta.y, objectName, wrap, materialMode);
            return built;
        });
    }

    /// <summary>
    /// 创建垂直居中的进度条节点。
    /// Creates a vertically centered progress bar node.
    /// </summary>
    public static LayoutLeaf<UiProgressBar> ProgressBarNode(float initialProgress = 0f, float height = 10f,
        Color? fillColor = null, Color? trackColor = null) {
        return new("progress-bar-node", (_, root, objectName) => {
            float barHeight = Math.Min(height, root.sizeDelta.y);
            float top = Math.Max(0f, (root.sizeDelta.y - barHeight) * 0.5f);
            var bar = UiProgressBar.CreateProgressBar(root, objectName, 0f, top, root.sizeDelta.x, barHeight,
                fillColor, trackColor);
            bar.SetProgress(initialProgress);
            return bar;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式布尔配置项的复选框节点，窗口释放时自动退订。
    /// Checkbox node two-way bound to a reactive DSPCore boolean option entry with automatic cleanup on window free.
    /// </summary>
    public static LayoutLeaf<UiCheckBox> CheckBoxNode(OptionEntry<bool> option, string label,
        int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UIButton> onTipBuilt = null, Action<bool> onChanged = null) {
        return new("checkbox-node", (wnd, root, objectName) => {
            float cy = root.sizeDelta.y / 2f;
            var cb = wnd.AddCheckBox(0f, cy, root, option, label, fontSize, onChanged);
            if (tipTitle != null)
            {
                var tip = wnd.AddTipsButton(cb.Width + 10f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return cb;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的滑条节点。
    /// Slider node two-way bound to a reactive DSPCore option entry.
    /// </summary>
    public static LayoutLeaf<UiSlider> SliderNode<T>(OptionEntry<T> option, UiWindow.ValueMapper<T> mapper,
        string format = "G", float width = 0f, Action<T> onChanged = null) {
        return new("slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float sliderW = width > 0f ? Math.Min(SafeExtent(width), cellW) : cellW;
            var slider = wnd.AddSlider(0f, cellH / 2f, root, option, mapper, format,
                sliderW, onChanged);
            return slider;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的离散值滑条节点。
    /// Slider node two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    public static LayoutLeaf<UiSlider> SliderNode<T>(OptionEntry<T> option, T[] valueList,
        string format = "G", float width = 0f, Action<T> onChanged = null) {
        return new("slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float sliderW = width > 0f ? Math.Min(SafeExtent(width), cellW) : cellW;
            var slider = wnd.AddSlider(0f, cellH / 2f, root, option, valueList, format,
                sliderW, onChanged);
            return slider;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的标签加滑条节点。
    /// Labeled slider node two-way bound to a reactive DSPCore option entry.
    /// </summary>
    public static LayoutLeaf<UiSlider> LabeledSliderNode<T>(string label, OptionEntry<T> option, UiWindow.ValueMapper<T> mapper,
        string format = "G", int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UIButton> onTipBuilt = null, Action<T> onChanged = null) {
        return new("labeled-slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(0f, cy, root, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
            float sliderW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
            var slider = wnd.AddSlider(labelW + gap, cy, root, option, mapper, format, sliderW, onChanged);
            if (tipTitle != null)
            {
                var tip = wnd.AddTipsButton(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return slider;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式整数索引配置项的标签加下拉框节点。
    /// Labeled dropdown node two-way bound to a reactive DSPCore integer option entry.
    /// </summary>
    public static LayoutLeaf<UiComboBox> LabeledComboBoxNode(string label, string[] items, OptionEntry<int> option,
        int fontSize = UiPageLayout.BodyFontSize, Action<int> onChanged = null,
        string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null) {
        return new("labeled-combo-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(0f, cy, root, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
            float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
            var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                .WithItems(items).WithSize(comboW, 0).WithOptionEntry(option, onChanged);
            wnd.OnFree += () =>
            {
                if (combo != null) combo.SetOptionEntry((OptionEntry<int>)null);
            };
            if (tipTitle != null)
            {
                var tip = wnd.AddTipsButton(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return combo;
        });
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式枚举配置项的标签加下拉框节点。
    /// Labeled dropdown node two-way bound to a reactive DSPCore enum option entry.
    /// </summary>
    public static LayoutLeaf<UiComboBox> LabeledComboBoxNode<TEnum>(string label, string[] items, OptionEntry<TEnum> option,
        int fontSize = UiPageLayout.BodyFontSize, Action<TEnum> onChanged = null,
        string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null)
        where TEnum : struct, Enum {
        return new("labeled-combo-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(0f, cy, root, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
            float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
            var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                .WithItems(items).WithSize(comboW, 0).WithOptionEntry(option, onChanged);
            wnd.OnFree += () =>
            {
                if (combo != null) combo.SetOptionEntry((OptionEntry<int>)null);
            };
            if (tipTitle != null)
            {
                var tip = wnd.AddTipsButton(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return combo;
        });
    }
}
