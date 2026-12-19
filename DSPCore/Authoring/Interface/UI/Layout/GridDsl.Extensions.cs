#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

public static partial class GridDsl
{
    /// <summary>
    /// 使用语义色板和材质模式校准的文本节点，防止普通文本出现 5x HDR 过曝。
    /// Text node styled with calibrated semantic tone and material mode to avoid 5x HDR bloom blow-out.
    /// </summary>
    public static LayoutLeaf TextNode(string text, UiTextTone tone, int fontSize = UiPageLayout.BodyFontSize,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false,
        UiTextMaterialMode materialMode = UiTextMaterialMode.Default, Action<Text> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null, int? rowSpan = null,
        int? colSpan = null, LayoutInsets? margin = null, string objectName = "text-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Margin = margin ?? LayoutInsets.Zero,
            ObjectName = objectName,
            BuildAction = (_, parent) =>
            {
                Text built = UiPageLayout.AddCenteredText(parent, text, fontSize, tone, anchor,
                    0f, 0f, parent.sizeDelta.x, parent.sizeDelta.y, objectName, wrap, materialMode);
                onBuilt?.Invoke(built);
            },
        };
    }

    /// <summary>
    /// 无边框滚动区域节点，自带 RectMask2D 裁剪、鼠标滚轮与自动隐藏右侧滚动条。
    /// Borderless scrollable area grid with RectMask2D clipping, wheel support, and an auto-hiding vertical scrollbar.
    /// </summary>
    public static LayoutGrid ScrollableArea(float contentHeight, (int, int)? pos = null,
        (int, int)? span = null, int? row = null, int? col = null, int? rowSpan = null, int? colSpan = null,
        string objectName = "scroll-area", IReadOnlyList<LayoutTrack> rows = null,
        IReadOnlyList<LayoutTrack> cols = null, LayoutInsets? margin = null, LayoutInsets? padding = null,
        float rowGap = 0f, float columnGap = 0f, IReadOnlyList<LayoutNode> children = null,
        Action<RectTransform> onBuilt = null)
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Rows = rows ?? Array.Empty<LayoutTrack>(),
            Cols = cols ?? Array.Empty<LayoutTrack>(),
            Margin = margin ?? LayoutInsets.Zero,
            Padding = padding ?? LayoutInsets.Zero,
            RowGap = rowGap,
            ColumnGap = columnGap,
            ObjectName = objectName,
            Children = children ?? Array.Empty<LayoutNode>(),
            ContentHeight = contentHeight,
            OnBuilt = onBuilt,
            RootFactory = (parent, rect) => UiPageLayout.CreateScrollableArea(parent, objectName,
                rect.Left, rect.Top, rect.Width, rect.Height, contentHeight),
        };
    }

    /// <summary>
    /// 圆角横向进度条节点，填满单元格宽度并垂直居中。
    /// Rounded horizontal progress bar node spanning the cell width and vertically centered.
    /// </summary>
    public static LayoutLeaf ProgressBarNode(float initialProgress = 0f, float height = 10f,
        Color? fillColor = null, Color? trackColor = null, Action<UiProgressBar> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, LayoutInsets? margin = null, string objectName = "progress-bar-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Margin = margin ?? LayoutInsets.Zero,
            ObjectName = objectName,
            BuildAction = (_, root) =>
            {
                float barHeight = Math.Min(height, root.sizeDelta.y);
                float top = Math.Max(0f, (root.sizeDelta.y - barHeight) * 0.5f);
                var bar = UiProgressBar.CreateProgressBar(root, objectName, 0f, top, root.sizeDelta.x, barHeight,
                    fillColor, trackColor);
                bar.SetProgress(initialProgress);
                onBuilt?.Invoke(bar);
            },
        };
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式布尔配置项的复选框节点，窗口释放时自动退订。
    /// Checkbox node two-way bound to a reactive DSPCore boolean option entry with automatic cleanup on window free.
    /// </summary>
    public static LayoutLeaf CheckBoxNode(OptionEntry<bool> option, string label,
        int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UiCheckBox> onBuilt = null, Action<UIButton> onTipBuilt = null, Action<bool> onChanged = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "checkbox-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) =>
            {
                float cy = root.sizeDelta.y / 2f;
                var cb = wnd.AddCheckBox(0f, cy, root, option, label, fontSize, onChanged);
                onBuilt?.Invoke(cb);
                if (tipTitle != null)
                {
                    var tip = wnd.AddTipsButton2(cb.Width + 10f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的滑条节点。
    /// Slider node two-way bound to a reactive DSPCore option entry.
    /// </summary>
    public static LayoutLeaf SliderNode<T>(OptionEntry<T> option, UiWindow.ValueMapper<T> mapper,
        string format = "G", float width = 0f, Action<UiSlider> onBuilt = null, Action<T> onChanged = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "slider-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) =>
            {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float sliderW = width > 0f ? Math.Min(SafeExtent(width), cellW) : cellW;
                var slider = wnd.AddSlider(0f, cellH / 2f, root, option, mapper, format,
                    sliderW, onChanged);
                onBuilt?.Invoke(slider);
            },
        };
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的离散值滑条节点。
    /// Slider node two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    public static LayoutLeaf SliderNode<T>(OptionEntry<T> option, T[] valueList,
        string format = "G", float width = 0f, Action<UiSlider> onBuilt = null, Action<T> onChanged = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "slider-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) =>
            {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float sliderW = width > 0f ? Math.Min(SafeExtent(width), cellW) : cellW;
                var slider = wnd.AddSlider(0f, cellH / 2f, root, option, valueList, format,
                    sliderW, onChanged);
                onBuilt?.Invoke(slider);
            },
        };
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式配置项的标签加滑条节点。
    /// Labeled slider node two-way bound to a reactive DSPCore option entry.
    /// </summary>
    public static LayoutLeaf LabeledSliderNode<T>(string label, OptionEntry<T> option, UiWindow.ValueMapper<T> mapper,
        string format = "G", int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UiSlider> onSliderBuilt = null, Action<UIButton> onTipBuilt = null, Action<T> onChanged = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-slider-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) =>
            {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                const float gap = 10f;
                Text txt = wnd.AddText2(0f, cy, root, label, fontSize);
                float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
                float sliderW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
                var slider = wnd.AddSlider(labelW + gap, cy, root, option, mapper, format, sliderW, onChanged);
                onSliderBuilt?.Invoke(slider);
                if (tipTitle != null)
                {
                    var tip = wnd.AddTipsButton2(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式整数索引配置项的标签加下拉框节点。
    /// Labeled dropdown node two-way bound to a reactive DSPCore integer option entry.
    /// </summary>
    public static LayoutLeaf LabeledComboBoxNode(string label, string[] items, OptionEntry<int> option,
        int fontSize = UiPageLayout.BodyFontSize, Action<UiComboBox> onBuilt = null, Action<int> onChanged = null,
        string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-combo-node")
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) =>
            {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                const float gap = 10f;
                Text txt = wnd.AddText2(0f, cy, root, label, fontSize);
                float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
                float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
                var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                    .WithItems(items).WithSize(comboW, 0).WithOptionEntry(option, onChanged);
                wnd.OnFree += () =>
                {
                    if (combo != null) combo.SetOptionEntry((OptionEntry<int>)null);
                };
                onBuilt?.Invoke(combo);
                if (tipTitle != null)
                {
                    var tip = wnd.AddTipsButton2(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    /// <summary>
    /// 双向绑定到 DSPCore 响应式枚举配置项的标签加下拉框节点。
    /// Labeled dropdown node two-way bound to a reactive DSPCore enum option entry.
    /// </summary>
    public static LayoutLeaf LabeledComboBoxNode<TEnum>(string label, string[] items, OptionEntry<TEnum> option,
        int fontSize = UiPageLayout.BodyFontSize, Action<UiComboBox> onBuilt = null, Action<TEnum> onChanged = null,
        string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-combo-node")
        where TEnum : struct, Enum
    {
        return new()
        {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) =>
            {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                const float gap = 10f;
                Text txt = wnd.AddText2(0f, cy, root, label, fontSize);
                float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
                float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
                var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                    .WithItems(items).WithSize(comboW, 0).WithOptionEntry(option, onChanged);
                wnd.OnFree += () =>
                {
                    if (combo != null) combo.SetOptionEntry((OptionEntry<int>)null);
                };
                onBuilt?.Invoke(combo);
                if (tipTitle != null)
                {
                    var tip = wnd.AddTipsButton2(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }
}
