#nullable disable
﻿using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static DSPCore.UiStyle;

namespace DSPCore;

/// <summary>
/// 声明式网格布局的简写工厂方法。
/// </summary>
public static partial class GridDsl {
    public static LayoutTrack Px(float value) {
        return LayoutTrack.Px(value);
    }

    public static LayoutTrack Fr(float value) {
        return LayoutTrack.Fr(value);
    }

    private static float FitLabel(Text label, float available) {
        // Zero means “use prefab width” for both controls, so reserve space before sizing the label.
        float width = Math.Min(SafeExtent(label.preferredWidth) + 8f, SafeExtent(available - 80f));
        label.rectTransform.sizeDelta = new Vector2(width, label.rectTransform.sizeDelta.y);
        return width;
    }

    private static float SafeExtent(float value) {
        return float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
    }

    public static LayoutInsets Inset(float all) {
        return new(all);
    }

    public static LayoutInsets Inset(float horizontal, float vertical) {
        return new(horizontal, vertical);
    }

    public static LayoutInsets Inset(float left, float top, float right, float bottom) {
        return new(left, top, right, bottom);
    }

    public static LayoutGrid Grid((int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, IReadOnlyList<LayoutTrack> rows = null,
        IReadOnlyList<LayoutTrack> cols = null, LayoutInsets? margin = null, LayoutInsets? padding = null,
        float rowGap = 0f, float columnGap = 0f, string objectName = "layout-grid",
        IReadOnlyList<LayoutNode> children = null, Action<RectTransform> onBuilt = null) {
        return new() {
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
            OnBuilt = onBuilt,
        };
    }

    public static LayoutLeaf Node((int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, LayoutInsets? margin = null, LayoutInsets? padding = null,
        string objectName = "layout-node", Action<UiWindow, RectTransform> build = null) {
        return new() {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Margin = margin ?? LayoutInsets.Zero,
            Padding = padding ?? LayoutInsets.Zero,
            ObjectName = objectName,
            BuildAction = build,
        };
    }

    public static LayoutGrid ContentCard((int, int)? pos = null, (int, int)? span = null, int? row = null,
        int? col = null, int? rowSpan = null, int? colSpan = null, bool strong = false,
        string objectName = "content-card",
        IReadOnlyList<LayoutTrack> rows = null, IReadOnlyList<LayoutTrack> cols = null, LayoutInsets? margin = null,
        LayoutInsets? padding = null, float rowGap = 0f, float columnGap = 0f,
        IReadOnlyList<LayoutNode> children = null, Action<RectTransform> onBuilt = null) {
        // 默认 10px 周边内边距；强调卡额外在左侧让出橙色条 (橙色条宽 + 9px)，子节点不会与橙色条重叠。
        LayoutInsets userPadding = padding ?? new LayoutInsets(UiPageLayout.CardInnerPadding);
        LayoutInsets actualPadding = strong
            ? new LayoutInsets(userPadding.Left + UiPageLayout.StrongAccentWidth + 9f, userPadding.Top, userPadding.Right,
                userPadding.Bottom)
            : userPadding;
        return new() {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Rows = rows ?? Array.Empty<LayoutTrack>(),
            Cols = cols ?? Array.Empty<LayoutTrack>(),
            Margin = margin ?? LayoutInsets.Zero,
            Padding = actualPadding,
            RowGap = rowGap,
            ColumnGap = columnGap,
            ObjectName = objectName,
            Children = children ?? Array.Empty<LayoutNode>(),
            OnBuilt = onBuilt,
            RootFactory = (parent, rect) => UiPageLayout.CreateContentCard(parent, objectName, rect.Left, rect.Top,
                rect.Width,
                rect.Height, strong),
        };
    }

    /// <summary>
    /// 一段填满给定单元的文本节点。默认左中对齐、不折行、白色。
    /// </summary>
    public static LayoutLeaf TextNode(string text, int fontSize = UiPageLayout.BodyFontSize, Color? color = null,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false, Action<Text> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null, int? rowSpan = null,
        int? colSpan = null, LayoutInsets? margin = null, string objectName = "text-node") {
        return new() {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Margin = margin ?? LayoutInsets.Zero,
            ObjectName = objectName,
            BuildAction = (wnd, parent) => {
                Text built = UiPageLayout.AddCenteredText(parent, text, fontSize,
                    color ?? White, anchor, 0f, 0f, parent.sizeDelta.x, parent.sizeDelta.y,
                    objectName, wrap);
                onBuilt?.Invoke(built);
            },
        };
    }

    /// <summary>
    /// 可滚动的 ContentCard。外层卡片物理高度来自 Grid 轨道，内部逻辑高度由
    /// <paramref name="contentHeight"/> 决定；大于外层时自动启用垂直滚动。
    /// </summary>
    public static LayoutGrid ScrollableContentCard(float contentHeight, (int, int)? pos = null,
        (int, int)? span = null, int? row = null, int? col = null, int? rowSpan = null, int? colSpan = null,
        bool strong = false, string objectName = "scroll-card", IReadOnlyList<LayoutTrack> rows = null,
        IReadOnlyList<LayoutTrack> cols = null, LayoutInsets? margin = null, LayoutInsets? padding = null,
        float rowGap = 0f, float columnGap = 0f, IReadOnlyList<LayoutNode> children = null,
        Action<RectTransform> onBuilt = null) {
        // 与 ContentCard 保持一致：默认 10px 周边内边距，strong 卡额外让出橙色条 + 9px 间距。
        LayoutInsets userPadding = padding ?? new LayoutInsets(UiPageLayout.CardInnerPadding);
        LayoutInsets actualPadding = strong
            ? new LayoutInsets(userPadding.Left + UiPageLayout.StrongAccentWidth + 9f, userPadding.Top, userPadding.Right,
                userPadding.Bottom)
            : userPadding;
        return new() {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Rows = rows ?? Array.Empty<LayoutTrack>(),
            Cols = cols ?? Array.Empty<LayoutTrack>(),
            Margin = margin ?? LayoutInsets.Zero,
            Padding = actualPadding,
            RowGap = rowGap,
            ColumnGap = columnGap,
            ObjectName = objectName,
            Children = children ?? Array.Empty<LayoutNode>(),
            ContentHeight = contentHeight,
            OnBuilt = onBuilt,
            RootFactory = (parent, rect) => UiPageLayout.CreateScrollableContentCard(parent, objectName, rect.Left,
                rect.Top, rect.Width, rect.Height, contentHeight, strong),
        };
    }

    public static LayoutGrid FooterCard((int, int)? pos = null, (int, int)? span = null, int? row = null,
        int? col = null, int? rowSpan = null, int? colSpan = null, string objectName = "footer-card",
        IReadOnlyList<LayoutTrack> rows = null, IReadOnlyList<LayoutTrack> cols = null, LayoutInsets? margin = null,
        LayoutInsets? padding = null, float rowGap = 0f, float columnGap = 0f,
        IReadOnlyList<LayoutNode> children = null, Action<RectTransform> onBuilt = null) {
        // 与 ContentCard 保持一致：默认 10px 周边内边距。
        LayoutInsets actualPadding = padding ?? new LayoutInsets(UiPageLayout.CardInnerPadding);
        return new() {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Rows = rows ?? Array.Empty<LayoutTrack>(),
            Cols = cols ?? Array.Empty<LayoutTrack>(),
            Margin = margin ?? LayoutInsets.Zero,
            Padding = actualPadding,
            RowGap = rowGap,
            ColumnGap = columnGap,
            ObjectName = objectName,
            Children = children ?? Array.Empty<LayoutNode>(),
            OnBuilt = onBuilt,
            RootFactory = (parent, rect) => {
                var footer = UiPageLayout.CreateFooterCard(parent, objectName, rect.Top, rect.Width, rect.Height);
                footer.anchoredPosition = new Vector2(rect.Left, -rect.Top);
                return footer;
            },
        };
    }

    public static LayoutLeaf Header(string title, string summary = "", string objectName = "page-header",
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null, int? rowSpan = null,
        int? colSpan = null, Action<UiPageLayout.HeaderRefs> onBuilt = null) {
        return new() {
            Pos = pos,
            Span = span,
            Row = row,
            Col = col,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, parent) => {
                UiPageLayout.HeaderRefs header = UiPageLayout.CreatePageHeader(wnd, parent, title, summary, objectName,
                    parent.sizeDelta.x, parent.sizeDelta.y);
                onBuilt?.Invoke(header);
            },
        };
    }

    // ==================== 控件节点 ====================

    /// <summary>
    /// 卡片标题节点：橙色标题文本，垂直居中、水平靠左。
    /// </summary>
    public static LayoutLeaf CardTitleNode(string title, int fontSize = UiPageLayout.CardTitleFontSize,
        Action<Text> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "card-title-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                Text text = UiPageLayout.AddCenteredText(root, title, fontSize,
                    Orange, TextAnchor.MiddleLeft, 0f, 0f, root.sizeDelta.x, root.sizeDelta.y,
                    objectName);
                onBuilt?.Invoke(text);
            },
        };
    }

    /// <summary>
    /// 按钮节点：填满格子宽度，垂直居中。
    /// </summary>
    public static LayoutLeaf ButtonNode(string text, UnityAction onClick = null,
        int fontSize = UiPageLayout.BodyFontSize, Action<UIButton> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "button-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float w = root.sizeDelta.x;
                float h = root.sizeDelta.y;
                UIButton btn = wnd.AddButton(0f, h / 2f, w, root, text, fontSize, objectName, onClick);
                onBuilt?.Invoke(btn);
            },
        };
    }

    /// <summary>
    /// 标签和值组成的一行，适合表单和详情属性。
    /// A label/value row for forms and detail properties.
    /// </summary>
    public static LayoutLeaf LabeledValueNode(string label, string value, int labelWidth = 180,
        int fontSize = UiPageLayout.BodyFontSize, Action<Text> onValueBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-value-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (_, root) => {
                float h = root.sizeDelta.y;
                float cellW = SafeExtent(root.sizeDelta.x);
                float effectiveLabelWidth = Math.Min(SafeExtent(labelWidth), cellW * 0.45f);
                UiPageLayout.AddCenteredText(root, label, fontSize,
                    MutedWhite, TextAnchor.MiddleLeft, 0f, 0f, effectiveLabelWidth, h,
                    $"{objectName}-label");
                Text valueText = UiPageLayout.AddCenteredText(root, value, fontSize,
                    White, TextAnchor.MiddleLeft, effectiveLabelWidth + 10f, 0f,
                    Math.Max(80f, cellW - effectiveLabelWidth - 10f), h,
                    $"{objectName}-value", true);
                onValueBuilt?.Invoke(valueText);
            },
        };
    }

    /// <summary>
    /// 标准表单卡片：标题 + 多行标签和值。
    /// Standard form card: title plus label/value rows.
    /// </summary>
    public static LayoutGrid FormCard(string title, IReadOnlyList<UiFormRowDescriptor> rows, float rowHeight = 32f,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, bool strong = false, string objectName = "form-card") {
        IReadOnlyList<UiFormRowDescriptor> effectiveRows = rows ?? Array.Empty<UiFormRowDescriptor>();
        for (int i = 0; i < effectiveRows.Count; i++) {
            if (effectiveRows[i] == null) throw new ArgumentNullException(nameof(rows), "Form rows must not contain null entries.");
        }
        var tracks = new List<LayoutTrack> { Px(UiPageLayout.CardHeaderHeight) };
        tracks.AddRange(effectiveRows.Select(_ => Px(rowHeight)));
        var children = new List<LayoutNode> { CardTitleNode(title, row: 0, col: 0) };
        for (int i = 0; i < effectiveRows.Count; i++) {
            UiFormRowDescriptor item = effectiveRows[i];
            children.Add(LabeledValueNode(item.Label, item.Value, row: i + 1, col: 0));
        }

        return ContentCard(pos, span, row, col, rowSpan, colSpan, strong, objectName,
            rows: tracks, cols: [Fr(1f)], rowGap: 6f, children: children);
    }

    /// <summary>
    /// 标准列表卡片：标题 + 可选操作按钮的列表项。
    /// Standard list card: title plus list items with an optional action button.
    /// </summary>
    public static LayoutGrid ListCard(string title, IReadOnlyList<UiListItemDescriptor> items,
        Action<UiListItemDescriptor> onSelect = null, string actionText = "Open", float rowHeight = 46f,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, bool strong = false, string objectName = "list-card") {
        IReadOnlyList<UiListItemDescriptor> effectiveItems = items ?? Array.Empty<UiListItemDescriptor>();
        for (int i = 0; i < effectiveItems.Count; i++) {
            if (effectiveItems[i] == null) throw new ArgumentNullException(nameof(items), "List items must not contain null entries.");
        }
        var tracks = new List<LayoutTrack> { Px(UiPageLayout.CardHeaderHeight) };
        tracks.AddRange(effectiveItems.Select(_ => Px(rowHeight)));
        var children = new List<LayoutNode> { CardTitleNode(title, row: 0, col: 0) };
        for (int i = 0; i < effectiveItems.Count; i++) {
            UiListItemDescriptor item = effectiveItems[i];
            children.Add(ListItemNode(item, onSelect, actionText, row: i + 1, col: 0));
        }

        return ContentCard(pos, span, row, col, rowSpan, colSpan, strong, objectName,
            rows: tracks, cols: [Fr(1f)], rowGap: 6f, children: children);
    }

    /// <summary>
    /// 标准详情卡片：标题、摘要和属性行。
    /// Standard detail card: title, summary, and property rows.
    /// </summary>
    public static LayoutGrid DetailCard(UiDetailDescriptor detail, float rowHeight = 32f,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, bool strong = false, string objectName = "detail-card") {
        if (detail == null) throw new ArgumentNullException(nameof(detail));
        IReadOnlyList<UiFormRowDescriptor> properties = detail.Properties ?? Array.Empty<UiFormRowDescriptor>();
        for (int i = 0; i < properties.Count; i++) {
            if (properties[i] == null) throw new ArgumentNullException(nameof(detail), "Detail properties must not contain null entries.");
        }
        var tracks = new List<LayoutTrack> { Px(UiPageLayout.CardHeaderHeight), Px(44f) };
        tracks.AddRange(properties.Select(_ => Px(rowHeight)));
        var children = new List<LayoutNode> {
            CardTitleNode(detail.Title, row: 0, col: 0),
            TextNode(detail.Summary, color: MutedWhite, wrap: true, row: 1, col: 0)
        };
        for (int i = 0; i < properties.Count; i++) {
            UiFormRowDescriptor item = properties[i];
            children.Add(LabeledValueNode(item.Label, item.Value, row: i + 2, col: 0));
        }

        return ContentCard(pos, span, row, col, rowSpan, colSpan, strong, objectName,
            rows: tracks, cols: [Fr(1f)], rowGap: 6f, children: children);
    }

    /// <summary>
    /// 标准状态页脚：左侧状态文本，右侧可选按钮。
    /// Standard status footer: status text on the left and an optional button on the right.
    /// </summary>
    public static LayoutGrid StatusFooter(string status, string buttonText = "", UnityAction onClick = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "status-footer") {
        bool hasButton = !string.IsNullOrWhiteSpace(buttonText);
        return FooterCard(pos, span, row, col, rowSpan, colSpan, objectName,
            cols: hasButton ? [Fr(1f), Px(120f)] : [Fr(1f)],
            children: hasButton
                ? [TextNode(status, row: 0, col: 0), ButtonNode(buttonText, onClick, row: 0, col: 1)]
                : [TextNode(status, row: 0, col: 0)]);
    }

    private static LayoutLeaf ListItemNode(UiListItemDescriptor item, Action<UiListItemDescriptor> onSelect,
        string actionText, int? row = null, int? col = null, string objectName = "list-item-node") {
        return Node(row: row, col: col, objectName: objectName, build: (wnd, root) => {
            float h = root.sizeDelta.y;
            float actionWidth = onSelect == null ? 0f : 96f;
            float textWidth = Math.Max(80f, root.sizeDelta.x - actionWidth - 12f);
            Color titleColor = item.Selected ? Orange : White;
            UiPageLayout.AddCenteredText(root, item.Title, UiPageLayout.BodyFontSize,
                titleColor, TextAnchor.MiddleLeft, 0f, 0f, textWidth, h * 0.52f,
                $"{objectName}-title", true);
            UiPageLayout.AddCenteredText(root, item.Summary, UiPageLayout.BodyFontSize - 1,
                MutedWhite, TextAnchor.MiddleLeft, 0f, h * 0.48f, textWidth, h * 0.52f,
                $"{objectName}-summary", true);

            if (onSelect != null) {
                wnd.AddButton(root.sizeDelta.x - actionWidth, h / 2f, actionWidth, root,
                    actionText, UiPageLayout.BodyFontSize, $"{objectName}-button",
                    () => onSelect(item));
            }
        });
    }

    /// <summary>
    /// 标签 + 下拉框节点：左侧标签，右侧 ComboBox 填满剩余空间，整行垂直居中。
    /// </summary>
    public static LayoutLeaf LabeledComboBoxNode(string label, string[] items, ConfigEntry<int> config,
        int fontSize = UiPageLayout.BodyFontSize, Action<UiComboBox> onBuilt = null,
        string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-combo-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                const float gap = 10f;
                Text txt = wnd.AddText2(0f, cy, root, label, fontSize);
                float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
                float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
                var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                    .WithItems(items).WithSize(comboW, 0).WithConfigEntry(config);
                onBuilt?.Invoke(combo);
                if (tipTitle != null) {
                    var tip = wnd.AddTipsButton2(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    public static LayoutLeaf LabeledComboBoxNode(string label, string[] items, int selectedIndex,
        Action<int> onSelChanged, int fontSize = UiPageLayout.BodyFontSize, Action<UiComboBox> onBuilt = null,
        string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-combo-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                const float gap = 10f;
                Text txt = wnd.AddText2(0f, cy, root, label, fontSize);
                float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
                float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
                var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                    .WithItems(items).WithSize(comboW, 0).WithIndex(selectedIndex);
                if (onSelChanged != null) {
                    combo.WithOnSelChanged(onSelChanged);
                }
                onBuilt?.Invoke(combo);
                if (tipTitle != null) {
                    var tip = wnd.AddTipsButton2(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    public static LayoutLeaf ComboBoxNode(int fontSize = UiPageLayout.BodyFontSize, Action<UiComboBox> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "combo-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = root.sizeDelta.x;
                float cellH = root.sizeDelta.y;
                var combo = wnd.AddComboBox(0f, cellH / 2f, root, fontSize).WithSize(cellW, 0f);
                onBuilt?.Invoke(combo);
            },
        };
    }

    public static LayoutLeaf SliderNode<T>(ConfigEntry<T> config, UiWindow.ValueMapper<T> mapper,
        string format = "G", float width = 0f, Action<UiSlider> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "slider-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = root.sizeDelta.x;
                float cellH = root.sizeDelta.y;
                var slider = wnd.AddSlider(0f, cellH / 2f, root, config, mapper, format,
                    width > 0f ? Math.Min(width, cellW) : cellW);
                onBuilt?.Invoke(slider);
            },
        };
    }

    public static LayoutLeaf SliderNode<T>(ConfigEntry<T> config, T[] valueList,
        string format = "G", float width = 0f, Action<UiSlider> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "slider-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = root.sizeDelta.x;
                float cellH = root.sizeDelta.y;
                var slider = wnd.AddSlider(0f, cellH / 2f, root, config, valueList, format,
                    width > 0f ? Math.Min(width, cellW) : cellW);
                onBuilt?.Invoke(slider);
            },
        };
    }

    /// <summary>
    /// 标签 + 滑条节点：左侧标签，右侧 Slider 填满剩余空间，整行垂直居中。
    /// 可选 TipsButton 在最右侧。
    /// </summary>
    public static LayoutLeaf LabeledSliderNode<T>(string label, ConfigEntry<T> config, UiWindow.ValueMapper<T> mapper, string format = "G",
        int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UiSlider> onSliderBuilt = null, Action<UIButton> onTipBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "labeled-slider-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = SafeExtent(root.sizeDelta.x);
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                const float gap = 10f;
                Text txt = wnd.AddText2(0f, cy, root, label, fontSize);
                float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
                float sliderW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
                var slider = wnd.AddSlider(labelW + gap, cy, root, config, mapper, format, sliderW);
                onSliderBuilt?.Invoke(slider);
                if (tipTitle != null) {
                    var tip = wnd.AddTipsButton2(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    /// <summary>
    /// 复选框节点：CheckBox 垂直居中、水平靠左。可选 TipsButton 在右侧。
    /// </summary>
    public static LayoutLeaf CheckBoxNode(ConfigEntry<bool> config, string label,
        int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UiCheckBox> onBuilt = null, Action<UIButton> onTipBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "checkbox-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                var cb = wnd.AddCheckBox(0f, cy, root, config, label, fontSize);
                onBuilt?.Invoke(cb);
                if (tipTitle != null) {
                    var tip = wnd.AddTipsButton2(cb.Width + 10f, cy, root, tipTitle, tipContent ?? "");
                    onTipBuilt?.Invoke(tip);
                }
            },
        };
    }

    public static LayoutLeaf CheckBoxNode(bool initialValue, string label,
        int fontSize = UiPageLayout.BodyFontSize,
        Action<UiCheckBox> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "checkbox-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                var cb = UiCheckBox.CreateCheckBox(0f, cy, root, initialValue, label, fontSize);
                onBuilt?.Invoke(cb);
            },
        };
    }

    /// <summary>
    /// 图标按钮节点：垂直居中、水平靠左。
    /// </summary>
    public static LayoutLeaf ImageButtonNode(Proto proto = null, float size = 40f,
        Action<UiImageButton> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "image-button-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellW = root.sizeDelta.x;
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                float x = Math.Max(0f, (cellW - size) / 2f);
                var btn = wnd.AddImageButton(x, cy, root, proto, objectName).WithSize(size, size);
                UiRectTransformUtils.NormalizeRectWithMidLeft(btn, x, cy);
                onBuilt?.Invoke(btn);
            },
        };
    }

    public static LayoutLeaf TipsButtonNode(string tipTitle, string tipContent, Action<UIButton> onBuilt = null,
        (int, int)? pos = null, (int, int)? span = null, int? row = null, int? col = null,
        int? rowSpan = null, int? colSpan = null, string objectName = "tips-button-node") {
        return new() {
            Pos = pos, Span = span, Row = row, Col = col, RowSpan = rowSpan, ColSpan = colSpan,
            ObjectName = objectName,
            BuildAction = (wnd, root) => {
                float cellH = root.sizeDelta.y;
                float cy = cellH / 2f;
                var tip = wnd.AddTipsButton2(0f, cy, root, tipTitle, tipContent);
                onBuilt?.Invoke(tip);
            },
        };
    }

    public static void BuildLayout(UiWindow wnd, RectTransform parent, LayoutGrid root) {
        GridLayoutRuntime.BuildRoot(wnd, parent, root);
    }
}
