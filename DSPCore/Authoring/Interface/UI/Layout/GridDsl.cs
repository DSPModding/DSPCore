#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiPageLayout;

namespace DSPCore;

/// <summary>创建和定位声明式网格节点。Creates and positions declarative grid nodes.</summary>
public static partial class GridDsl {
    /// <summary>创建固定像素轨道。Creates a fixed pixel track.</summary>
    public static LayoutTrack Px(float value) {
        return LayoutTrack.Px(value);
    }

    /// <summary>创建按权重分配剩余空间的轨道。Creates a weighted track sharing the remaining space.</summary>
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

    /// <summary>创建非负的边距。Creates nonnegative edge insets.</summary>
    public static LayoutInsets Inset(float all) {
        return new(all);
    }

    /// <summary>创建非负的边距。Creates nonnegative edge insets.</summary>
    public static LayoutInsets Inset(float horizontal, float vertical) {
        return new(horizontal, vertical);
    }

    /// <summary>创建非负的边距。Creates nonnegative edge insets.</summary>
    public static LayoutInsets Inset(float left, float top, float right, float bottom) {
        return new(left, top, right, bottom);
    }

    /// <summary>将子节点放在从零开始的行列位置。Places a child at zero-based row and column indices.</summary>
    public static T At<T>(this T node, int row, int col) where T : LayoutNode {
        node.Position = (row, col);
        return node;
    }

    /// <summary>设置节点占用的行数与列数。Sets the number of rows and columns occupied by the node.</summary>
    public static T Span<T>(this T node, int rowSpan, int colSpan) where T : LayoutNode {
        node.Extent = (rowSpan, colSpan);
        return node;
    }

    /// <summary>设置节点外边距。Sets the node's outer margins.</summary>
    public static T Margin<T>(this T node, LayoutInsets insets) where T : LayoutNode {
        node.OuterInsets = insets;
        return node;
    }

    /// <summary>为四边设置相同的外边距。Sets the same margin on all sides.</summary>
    public static T Margin<T>(this T node, float all) where T : LayoutNode => node.Margin(Inset(all));

    /// <summary>设置内容内边距，保留强调条所需空间。Sets content padding while preserving space for an accent strip.</summary>
    public static T Padding<T>(this T node, LayoutInsets insets) where T : LayoutNode {
        node.InnerInsets = insets;
        return node;
    }

    /// <summary>为四边设置相同的内边距。Sets the same padding on all sides.</summary>
    public static T Padding<T>(this T node, float all) where T : LayoutNode => node.Padding(Inset(all));

    /// <summary>指定构建时的节点名称。Sets the node name used at build time.</summary>
    public static T Name<T>(this T node, string name) where T : LayoutNode {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A node name is required.", nameof(name));
        node.ObjectName = name;
        return node;
    }

    /// <summary>创建网格，省略的行列各占一份剩余空间。Creates a grid with one flexible track per omitted axis.</summary>
    public static LayoutGrid Grid(IReadOnlyList<LayoutTrack> rows = null, IReadOnlyList<LayoutTrack> cols = null,
        IReadOnlyList<LayoutNode> children = null, float rowGap = 0f, float columnGap = 0f) {
        return new LayoutGrid("layout-grid") {
            Rows = rows ?? Array.Empty<LayoutTrack>(), Cols = cols ?? Array.Empty<LayoutTrack>(),
            RowGap = rowGap, ColumnGap = columnGap, Children = children ?? Array.Empty<LayoutNode>(),
        };
    }

    /// <summary>创建可自定义内容的容器节点。Creates a container for custom content.</summary>
    public static LayoutLeaf<RectTransform> Node(Action<UiWindow, RectTransform> build = null) {
        return new("layout-node", (window, root, _) => {
            build?.Invoke(window, root);
            return root;
        });
    }

    /// <summary>创建带默认内边距的内容卡片。Creates a content card with default padding.</summary>
    public static LayoutGrid ContentCard(IReadOnlyList<LayoutTrack> rows = null, IReadOnlyList<LayoutTrack> cols = null,
        IReadOnlyList<LayoutNode> children = null, float rowGap = 0f, float columnGap = 0f, bool strong = false) {
        var grid = Grid(rows, cols, children, rowGap, columnGap).Name("content-card").Padding(UiPageLayout.CardInnerPadding);
        if (strong) grid.AccentInset = UiPageLayout.StrongAccentWidth + 9f;
        grid.RootFactory = (parent, rect, name) => UiPageLayout.CreateContentCard(parent, name, rect.Left, rect.Top,
            rect.Width, rect.Height, strong);
        return grid;
    }

    /// <summary>为内容卡片添加可滚动的逻辑高度。Creates a scrollable card with a logical content height.</summary>
    public static LayoutGrid ScrollableContentCard(float contentHeight, IReadOnlyList<LayoutTrack> rows = null,
        IReadOnlyList<LayoutTrack> cols = null, IReadOnlyList<LayoutNode> children = null,
        float rowGap = 0f, float columnGap = 0f, bool strong = false) {
        var grid = ContentCard(rows, cols, children, rowGap, columnGap, strong).Name("scroll-card");
        grid.ContentHeight = LayoutValueGuard.NonNegativeFinite(contentHeight, nameof(contentHeight));
        grid.RootFactory = (parent, rect, name) => UiPageLayout.CreateScrollableContentCard(parent, name, rect.Left,
            rect.Top, rect.Width, rect.Height, contentHeight, strong);
        return grid;
    }

    /// <summary>创建无边框的滚动网格。Creates a borderless scrolling grid.</summary>
    public static LayoutGrid ScrollableArea(float contentHeight, IReadOnlyList<LayoutTrack> rows = null,
        IReadOnlyList<LayoutTrack> cols = null, IReadOnlyList<LayoutNode> children = null,
        float rowGap = 0f, float columnGap = 0f) {
        var grid = Grid(rows, cols, children, rowGap, columnGap).Name("scroll-area");
        grid.ContentHeight = LayoutValueGuard.NonNegativeFinite(contentHeight, nameof(contentHeight));
        grid.RootFactory = (parent, rect, name) => UiPageLayout.CreateScrollableArea(parent, name, rect.Left,
            rect.Top, rect.Width, rect.Height, contentHeight);
        return grid;
    }

    /// <summary>创建页脚网格。Creates a footer grid.</summary>
    public static LayoutGrid FooterCard(IReadOnlyList<LayoutTrack> rows = null, IReadOnlyList<LayoutTrack> cols = null,
        IReadOnlyList<LayoutNode> children = null, float rowGap = 0f, float columnGap = 0f) {
        var grid = Grid(rows, cols, children, rowGap, columnGap).Name("footer-card").Padding(UiPageLayout.CardInnerPadding);
        grid.RootFactory = (parent, rect, name) => {
            var footer = UiPageLayout.CreateFooterCard(parent, name, rect.Top, rect.Width, rect.Height);
            footer.anchoredPosition = new Vector2(rect.Left, -rect.Top);
            return footer;
        };
        return grid;
    }

    /// <summary>创建可指定颜色和对齐方式的文本节点。Creates a text node with optional color and alignment.</summary>
    public static LayoutLeaf<Text> TextNode(string text, int fontSize = UiPageLayout.BodyFontSize, Color? color = null,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false) {
        return new("text-node", (_, root, name) => UiPageLayout.AddCenteredText(root, text, fontSize,
            color ?? White, anchor, 0f, 0f, root.sizeDelta.x, root.sizeDelta.y, name, wrap));
    }

    /// <summary>创建带标题和摘要的页眉。Creates a page header with a title and summary.</summary>
    public static LayoutLeaf<UiPageLayout.HeaderRefs> Header(string title, string summary = "") {
        return new("page-header", (wnd, parent, objectName) => {
            UiPageLayout.HeaderRefs header = UiPageLayout.CreatePageHeader(wnd, parent, title, summary, objectName,
                parent.sizeDelta.x, parent.sizeDelta.y);
            return header;
        });
    }

    // ==================== 控件节点 ====================

    /// <summary>创建靠左的卡片标题节点。Creates a left-aligned card title.</summary>
    public static LayoutLeaf<Text> CardTitleNode(string title, int fontSize = UiPageLayout.CardTitleFontSize) {
        return new("card-title-node", (wnd, root, objectName) => {
            Text text = UiPageLayout.AddCenteredText(root, title, fontSize,
                Orange, TextAnchor.MiddleLeft, 0f, 0f, root.sizeDelta.x, root.sizeDelta.y,
                objectName);
            return text;
        });
    }

    /// <summary>创建填满单元格宽度的按钮。Creates a button spanning the cell width.</summary>
    public static LayoutLeaf<UIButton> ButtonNode(string text, Action onClick = null,
        int fontSize = UiPageLayout.BodyFontSize) {
        return new("button-node", (wnd, root, objectName) => {
            float w = root.sizeDelta.x;
            float h = root.sizeDelta.y;
            UIButton btn = wnd.AddButton(0f, h / 2f, w, root, text, fontSize, objectName, onClick);
            return btn;
        });
    }

    /// <summary>
    /// 标签和值组成的一行，适合表单和详情属性。
    /// A label/value row for forms and detail properties.
    /// </summary>
    public static LayoutLeaf<Text> LabeledValueNode(string label, string value, int labelWidth = 180,
        int fontSize = UiPageLayout.BodyFontSize) {
        return new("labeled-value-node", (_, root, objectName) => {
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
            return valueText;
        });
    }

    /// <summary>
    /// 标准表单卡片：标题 + 多行标签和值。
    /// Standard form card: title plus label/value rows.
    /// </summary>
    public static LayoutGrid FormCard(string title, IReadOnlyList<UiFormRowDescriptor> rows, float rowHeight = 32f, bool strong = false) {
        IReadOnlyList<UiFormRowDescriptor> effectiveRows = rows ?? Array.Empty<UiFormRowDescriptor>();
        for (int i = 0; i < effectiveRows.Count; i++) {
            if (effectiveRows[i] == null) throw new ArgumentNullException(nameof(rows), "Form rows must not contain null entries.");
        }
        var tracks = new List<LayoutTrack> { Px(UiPageLayout.CardHeaderHeight) };
        tracks.AddRange(effectiveRows.Select(_ => Px(rowHeight)));
        var children = new List<LayoutNode> { CardTitleNode(title).At(0, 0) };
        for (int i = 0; i < effectiveRows.Count; i++) {
            UiFormRowDescriptor item = effectiveRows[i];
            children.Add(LabeledValueNode(item.Label, item.Value).At(i + 1, 0));
        }

        return ContentCard(strong: strong,
            rows: tracks, cols: [Fr(1f)], rowGap: 6f, children: children).Name("form-card");
    }

    /// <summary>
    /// 标准列表卡片：标题 + 可选操作按钮的列表项。
    /// Standard list card: title plus list items with an optional action button.
    /// </summary>
    public static LayoutGrid ListCard(string title, IReadOnlyList<UiListItemDescriptor> items,
        Action<UiListItemDescriptor> onSelect = null, string actionText = null, float rowHeight = 46f, bool strong = false) {
        IReadOnlyList<UiListItemDescriptor> effectiveItems = items ?? Array.Empty<UiListItemDescriptor>();
        for (int i = 0; i < effectiveItems.Count; i++) {
            if (effectiveItems[i] == null) throw new ArgumentNullException(nameof(items), "List items must not contain null entries.");
        }
        var tracks = new List<LayoutTrack> { Px(UiPageLayout.CardHeaderHeight) };
        tracks.AddRange(effectiveItems.Select(_ => Px(rowHeight)));
        var children = new List<LayoutNode> { CardTitleNode(title).At(0, 0) };
        for (int i = 0; i < effectiveItems.Count; i++) {
            UiListItemDescriptor item = effectiveItems[i];
            children.Add(ListItemNode(item, onSelect, actionText).At(i + 1, 0));
        }

        return ContentCard(strong: strong,
            rows: tracks, cols: [Fr(1f)], rowGap: 6f, children: children).Name("list-card");
    }

    /// <summary>
    /// 标准详情卡片：标题、摘要和属性行。
    /// Standard detail card: title, summary, and property rows.
    /// </summary>
    public static LayoutGrid DetailCard(UiDetailDescriptor detail, float rowHeight = 32f, bool strong = false) {
        if (detail == null) throw new ArgumentNullException(nameof(detail));
        IReadOnlyList<UiFormRowDescriptor> properties = detail.Properties ?? Array.Empty<UiFormRowDescriptor>();
        for (int i = 0; i < properties.Count; i++) {
            if (properties[i] == null) throw new ArgumentNullException(nameof(detail), "Detail properties must not contain null entries.");
        }
        var tracks = new List<LayoutTrack> { Px(UiPageLayout.CardHeaderHeight), Px(44f) };
        tracks.AddRange(properties.Select(_ => Px(rowHeight)));
        var children = new List<LayoutNode> {
            CardTitleNode(detail.Title).At(0, 0),
            TextNode(detail.Summary, color: MutedWhite, wrap: true).At(1, 0)
        };
        for (int i = 0; i < properties.Count; i++) {
            UiFormRowDescriptor item = properties[i];
            children.Add(LabeledValueNode(item.Label, item.Value).At(i + 2, 0));
        }

        return ContentCard(strong: strong,
            rows: tracks, cols: [Fr(1f)], rowGap: 6f, children: children).Name("detail-card");
    }

    /// <summary>
    /// 标准状态页脚：左侧状态文本，右侧可选按钮。
    /// Standard status footer: status text on the left and an optional button on the right.
    /// </summary>
    public static LayoutGrid StatusFooter(string status, string buttonText = "", Action onClick = null) {
        bool hasButton = !string.IsNullOrWhiteSpace(buttonText);
        return FooterCard(
            cols: hasButton ? [Fr(1f), Px(120f)] : [Fr(1f)],
            children: hasButton
                ? [TextNode(status).At(0, 0), ButtonNode(buttonText, onClick).At(0, 1)]
                : [TextNode(status).At(0, 0)]).Name("status-footer");
    }

    private static LayoutLeaf<RectTransform> ListItemNode(UiListItemDescriptor item, Action<UiListItemDescriptor> onSelect,
        string actionText) {
        const string objectName = "list-item-node";
        return Node(build: (wnd, root) => {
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
                    actionText ?? UiLabels.Open, UiPageLayout.BodyFontSize, $"{objectName}-button",
                    () => onSelect(item));
            }
        }).Name(objectName);
    }

    /// <summary>创建带标签和可选提示的下拉框。Creates a dropdown with a label and optional tooltip.</summary>
    public static LayoutLeaf<UiComboBox> LabeledComboBoxNode(string label, string[] items, ConfigEntry<int> config,
        int fontSize = UiPageLayout.BodyFontSize, string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null) {
        return new("labeled-combo-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(0f, cy, root, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
            float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
            var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                .WithItems(items).WithSize(comboW, 0).WithConfigEntry(config);
            if (tipTitle != null) {
                var tip = wnd.AddTipsButton(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return combo;
        });
    }

    /// <summary>创建带标签和可选提示的下拉框。Creates a dropdown with a label and optional tooltip.</summary>
    public static LayoutLeaf<UiComboBox> LabeledComboBoxNode(string label, string[] items, int selectedIndex,
        Action<int> onSelChanged, int fontSize = UiPageLayout.BodyFontSize, string tipTitle = null, string tipContent = null, Action<UIButton> onTipBuilt = null) {
        return new("labeled-combo-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(0f, cy, root, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
            float comboW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
            var combo = wnd.AddComboBox(labelW + gap, cy, root, fontSize)
                .WithItems(items).WithSize(comboW, 0).WithIndex(selectedIndex);
            if (onSelChanged != null) {
                combo.WithOnSelChanged(onSelChanged);
            }
            if (tipTitle != null) {
                var tip = wnd.AddTipsButton(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return combo;
        });
    }

    /// <summary>创建填满单元格宽度的下拉框。Creates a dropdown spanning the cell width.</summary>
    public static LayoutLeaf<UiComboBox> ComboBoxNode(int fontSize = UiPageLayout.BodyFontSize) {
        return new("combo-node", (wnd, root, objectName) => {
            float cellW = root.sizeDelta.x;
            float cellH = root.sizeDelta.y;
            var combo = wnd.AddComboBox(0f, cellH / 2f, root, fontSize).WithSize(cellW, 0f);
            return combo;
        });
    }

    /// <summary>创建双向绑定配置的滑条节点。Creates a slider bound to a configuration entry.</summary>
    public static LayoutLeaf<UiSlider> SliderNode<T>(ConfigEntry<T> config, UiWindow.ValueMapper<T> mapper,
        string format = "G", float width = 0f) {
        return new("slider-node", (wnd, root, objectName) => {
            float cellW = root.sizeDelta.x;
            float cellH = root.sizeDelta.y;
            var slider = wnd.AddSlider(0f, cellH / 2f, root, config, mapper, format,
                width > 0f ? Math.Min(width, cellW) : cellW);
            return slider;
        });
    }

    /// <summary>创建双向绑定配置的滑条节点。Creates a slider bound to a configuration entry.</summary>
    public static LayoutLeaf<UiSlider> SliderNode<T>(ConfigEntry<T> config, T[] valueList,
        string format = "G", float width = 0f) {
        return new("slider-node", (wnd, root, objectName) => {
            float cellW = root.sizeDelta.x;
            float cellH = root.sizeDelta.y;
            var slider = wnd.AddSlider(0f, cellH / 2f, root, config, valueList, format,
                width > 0f ? Math.Min(width, cellW) : cellW);
            return slider;
        });
    }

    /// <summary>
    /// 标签 + 滑条节点：左侧标签，右侧 Slider 填满剩余空间，整行垂直居中。
    /// Builds a labeled slider with an optional tooltip at the right edge.
    /// </summary>
    public static LayoutLeaf<UiSlider> LabeledSliderNode<T>(string label, ConfigEntry<T> config, UiWindow.ValueMapper<T> mapper, string format = "G",
        int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UIButton> onTipBuilt = null) {
        return new("labeled-slider-node", (wnd, root, objectName) => {
            float cellW = SafeExtent(root.sizeDelta.x);
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            const float gap = 10f;
            Text txt = wnd.AddText(0f, cy, root, label, fontSize);
            float labelW = FitLabel(txt, cellW - gap - (tipTitle != null ? 30f : 0f));
            float sliderW = SafeExtent(cellW - labelW - gap - (tipTitle != null ? 30f : 0f));
            var slider = wnd.AddSlider(labelW + gap, cy, root, config, mapper, format, sliderW);
            if (tipTitle != null) {
                var tip = wnd.AddTipsButton(cellW - 24f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return slider;
        });
    }

    /// <summary>
    /// 复选框节点垂直居中、水平靠左，右侧可添加提示。
    /// Builds a left-aligned checkbox with an optional tooltip on its right.
    /// </summary>
    public static LayoutLeaf<UiCheckBox> CheckBoxNode(ConfigEntry<bool> config, string label,
        int fontSize = UiPageLayout.BodyFontSize,
        string tipTitle = null, string tipContent = null,
        Action<UIButton> onTipBuilt = null) {
        return new("checkbox-node", (wnd, root, objectName) => {
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            var cb = wnd.AddCheckBox(0f, cy, root, config, label, fontSize);
            if (tipTitle != null) {
                var tip = wnd.AddTipsButton(cb.Width + 10f, cy, root, tipTitle, tipContent ?? "");
                onTipBuilt?.Invoke(tip);
            }
            return cb;
        });
    }

    /// <summary>创建带标签的勾选框。Creates a labeled checkbox.</summary>
    public static LayoutLeaf<UiCheckBox> CheckBoxNode(bool initialValue, string label,
        int fontSize = UiPageLayout.BodyFontSize) {
        return new("checkbox-node", (wnd, root, objectName) => {
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            var cb = UiCheckBox.CreateCheckBox(0f, cy, root, initialValue, label, fontSize);
            return cb;
        });
    }

    /// <summary>创建在单元格内居中的图标按钮。Creates an image button centered in the cell.</summary>
    public static LayoutLeaf<UiImageButton> ImageButtonNode(Proto proto = null, float size = 40f) {
        return new("image-button-node", (wnd, root, objectName) => {
            float cellW = root.sizeDelta.x;
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            float x = Math.Max(0f, (cellW - size) / 2f);
            var btn = wnd.AddImageButton(x, cy, root, proto, objectName).WithSize(size, size);
            UiRectTransformUtils.NormalizeRectWithMidLeft(btn, x, cy);
            return btn;
        });
    }

    /// <summary>创建显示指定提示的按钮。Creates a button displaying the supplied tooltip.</summary>
    public static LayoutLeaf<UIButton> TipsButtonNode(string tipTitle, string tipContent) {
        return new("tips-button-node", (wnd, root, objectName) => {
            float cellH = root.sizeDelta.y;
            float cy = cellH / 2f;
            var tip = wnd.AddTipsButton(0f, cy, root, tipTitle, tipContent);
            return tip;
        });
    }

    /// <summary>在父容器中构建网格及其子节点。Builds a grid and its children in the parent container.</summary>
    public static void BuildLayout(UiWindow wnd, RectTransform parent, LayoutGrid root) {
        GridLayoutRuntime.BuildRoot(wnd, parent, root);
    }
}
