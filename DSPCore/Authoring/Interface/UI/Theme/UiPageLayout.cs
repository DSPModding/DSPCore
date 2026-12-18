#nullable disable
using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;
using static DSPCore.UiStyle;

namespace DSPCore;

/// <summary>
/// 贴合原版戴森球计划视觉语言的页面布局骨架：直角半透明底板、1px 细分割线、扁平导航行与细滚动条。
/// Vanilla-DSP-styled page layout scaffold featuring sharp rectilinear translucent surfaces, 1px hairline dividers, flat nav rows, and slim scrollbars.
/// </summary>
public static class UiPageLayout {
    public const float DesignWidth = 1082f;
    public const float DesignHeight = 767f;
    public const float HeaderHeight = 64f;
    public const float FooterHeight = 52f;
    public const float Gap = 14f;
    public const float InnerGap = 12f;

    /// <summary>字号四档：页标题 / 分区标题 / 正文 / 辅助说明。</summary>
    public const int PageTitleFontSize = 20;
    public const int CardTitleFontSize = 15;
    public const int BodyFontSize = 13;
    public const int HintFontSize = 12;

    /// <summary>区块默认内边距 (左,上,右,下)。</summary>
    public const float CardPaddingLeft = 16f;
    public const float CardPaddingTop = 12f;
    public const float CardPaddingRight = 16f;
    public const float CardPaddingBottom = 14f;

    /// <summary>区块内统一边距：DSL 底层容器默认内边距。</summary>
    public const float CardInnerPadding = 10f;

    /// <summary>区块顶部标题带高度。</summary>
    public const float CardHeaderHeight = 28f;

    /// <summary>强调条 / 导航选中条宽度。</summary>
    public const float StrongAccentWidth = 3f;

    public static readonly Color TransparentColor = new(0f, 0f, 0f, 0f);

    /// <summary>原版风格面板底色：深蓝灰半透明直角底板。Vanilla-style translucent deep blue-slate panel fill.</summary>
    public static readonly Color PanelBackdropColor = new(0.05f, 0.08f, 0.12f, 0.90f);

    /// <summary>原版风格侧栏微提亮底色。Subtle sidebar tint matching vanilla tutorial/option panes.</summary>
    public static readonly Color SidebarFillColor = new(0.03f, 0.06f, 0.10f, 0.28f);

    /// <summary>默认区块填充：克制的深蓝灰半透明平面。Restrained translucent rectilinear surface fill.</summary>
    public static readonly Color CardFillColor = new(0.06f, 0.09f, 0.13f, 0.34f);

    /// <summary>页头底色：极轻透明带，避免双重框感。Subtle header band tint without boxed chrome.</summary>
    public static readonly Color HeaderFillColor = new(0.05f, 0.08f, 0.12f, 0.20f);

    /// <summary>页脚底色。Subtle footer band tint.</summary>
    public static readonly Color FooterFillColor = HeaderFillColor;

    /// <summary>原版风格细分割线颜色（浅青白）。Vanilla-style 1px hairline divider color.</summary>
    public static readonly Color DividerColor = new(1f, 1f, 1f, 0.14f);

    /// <summary>列表行间极细分割线颜色。Subtle row separator color.</summary>
    public static readonly Color RowDividerColor = new(1f, 1f, 1f, 0.07f);

    /// <summary>页头/强调分隔线颜色（原版青蓝）。Vanilla cyan accent divider color.</summary>
    public static readonly Color HeaderBorderColor = new(0.38f, 0.78f, 1f, 0.36f);
    public static readonly Color CardBorderColor = new(0.68f, 0.84f, 0.96f, 0.16f);
    public static readonly Color CardBorderColorStrong = new(0.45f, 0.80f, 1f, 0.34f);
    public static readonly Color FooterBorderColor = DividerColor;

    /// <summary>强调条颜色：原版琥珀橙。Amber accent strip color.</summary>
    public static readonly Color StrongAccentColor = new(1f, 0.65f, 0.18f, 0.95f);

    /// <summary>导航选中指示条颜色：原版青蓝。Vanilla cyan active indicator bar color.</summary>
    public static readonly Color NavAccentColor = new(0.38f, 0.82f, 1f, 0.95f);

    /// <summary>导航行选中背景色。Selected navigation row fill color.</summary>
    public static readonly Color NavSelectedFillColor = new(0.34f, 0.72f, 0.98f, 0.20f);

    /// <summary>导航行悬停背景色。Hovered navigation row fill color.</summary>
    public static readonly Color NavHoverFillColor = new(0.34f, 0.72f, 0.98f, 0.10f);

    /// <summary>分区标题下方细分隔线颜色。Section header underline color.</summary>
    public static readonly Color CardHeaderSeparatorColor = new(1f, 1f, 1f, 0.15f);

    /// <summary>选中态边线颜色。Selected border color.</summary>
    public static readonly Color CardBorderColorSelected = new(0.42f, 0.82f, 1f, 0.72f);

    /// <summary>鼠标悬停态边线颜色。Hover border color.</summary>
    public static readonly Color CardBorderColorHover = new(0.75f, 0.90f, 1f, 0.38f);

    /// <summary>空态提示文本颜色。Empty-state muted label color.</summary>
    public static readonly Color EmptyStateTextColor = new(1f, 1f, 1f, 0.45f);

    /// <summary>进度条轨道默认颜色。Default progress bar track color.</summary>
    public static readonly Color ProgressTrackColor = new(0.04f, 0.07f, 0.11f, 0.65f);

    /// <summary>进度条主填充默认颜色。Default progress bar fill color.</summary>
    public static readonly Color ProgressFillColor = new(0.34f, 0.78f, 0.96f, 0.92f);

    /// <summary>自动隐藏滚动条轨道颜色。Default auto-hiding scrollbar track color.</summary>
    public static readonly Color ScrollbarTrackColor = new(1f, 1f, 1f, 0.05f);

    /// <summary>自动隐藏滚动条滑块颜色。Default auto-hiding scrollbar handle color.</summary>
    public static readonly Color ScrollbarHandleColor = new(0.58f, 0.78f, 0.92f, 0.50f);

    /// <summary>
    /// 主面板页头根节点与标题文本引用。
    /// Root RectTransform and title/summary text references for a page header.
    /// </summary>
    public readonly struct HeaderRefs {
        public readonly RectTransform Root;
        public readonly Text Title;
        public readonly Text Summary;

        public HeaderRefs(RectTransform root, Text title, Text summary) {
            Root = root;
            Title = title;
            Summary = summary;
        }
    }

    /// <summary>
    /// 创建贴合原版风格的扁平页头带（无圆角边框，底部由 1px 青蓝细线分隔）。
    /// Creates a flat vanilla-DSP header band with a crisp 1px bottom hairline divider and no rounded frame.
    /// </summary>
    public static HeaderRefs CreatePageHeader(UiWindow wnd, RectTransform parent, string title, string summary = "",
        string objectName = "page-header", float width = DesignWidth, float height = HeaderHeight) {
        RectTransform header = CreateFlatPanel(parent, objectName, 0f, 0f, width, height, HeaderFillColor, showFrame: false);
        AddHorizontalDivider(header, 0f, height - 1f, width, HeaderBorderColor, 1f, $"{objectName}-divider");

        const float padX = 16f;
        float innerWidth = width - padX * 2f;
        bool hasSummary = !string.IsNullOrWhiteSpace(summary);
        float titleHeight = hasSummary ? height * 0.52f : height - 2f;
        float summaryHeight = Math.Max(0f, height - titleHeight - 2f);

        Text titleText = AddCenteredText(header, title, PageTitleFontSize, UiTextTone.Title, TextAnchor.MiddleLeft,
            padX, 0f, innerWidth, titleHeight, $"{objectName}-title", wrap: false);
        Text summaryText = AddCenteredText(header, summary ?? string.Empty, BodyFontSize, UiTextTone.Muted, TextAnchor.MiddleLeft,
            padX, titleHeight - 2f, innerWidth, Math.Max(18f, summaryHeight), $"{objectName}-summary", wrap: true);

        return new(header, titleText, summaryText);
    }

    /// <summary>
    /// 添加一条原版风格 1px 横向细分割线。
    /// Adds a crisp vanilla-style horizontal hairline divider.
    /// </summary>
    public static RectTransform AddHorizontalDivider(RectTransform parent, float left, float top, float width,
        Color? color = null, float thickness = 1f, string objectName = "h-divider") {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, left, top, parent);
        rect.sizeDelta = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, thickness));

        Image image = obj.GetComponent<Image>();
        image.color = color ?? DividerColor;
        image.raycastTarget = false;
        return rect;
    }

    /// <summary>
    /// 添加一条原版风格 1px 纵向细分割线（用于分隔左右栏）。
    /// Adds a crisp vanilla-style vertical hairline divider separating left/right panes.
    /// </summary>
    public static RectTransform AddVerticalDivider(RectTransform parent, float left, float top, float height,
        Color? color = null, float thickness = 1f, string objectName = "v-divider") {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, left, top, parent);
        rect.sizeDelta = new Vector2(Mathf.Max(1f, thickness), Mathf.Max(1f, height));

        Image image = obj.GetComponent<Image>();
        image.color = color ?? DividerColor;
        image.raycastTarget = false;
        return rect;
    }

    /// <summary>
    /// 创建原版风格直角半透明平面容器（可选 1px 直角细边框，无圆角）。
    /// Creates a sharp-edged rectilinear translucent panel with an optional 1px hairline border.
    /// </summary>
    public static RectTransform CreateFlatPanel(RectTransform parent, string objectName, float left, float top,
        float width, float height, Color? fillColor = null, bool showFrame = false, Color? frameColor = null) {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, left, top, parent);
        rect.sizeDelta = new Vector2(width, height);

        Image fillImage = obj.GetComponent<Image>();
        fillImage.sprite = null;
        fillImage.color = fillColor ?? TransparentColor;
        fillImage.raycastTarget = false;

        if (showFrame) {
            AddHairlineFrame(rect, frameColor ?? CardBorderColor);
        }

        return rect;
    }

    /// <summary>
    /// 创建无框分区标题行：原版标题文字 + 可选右侧计数 + 底部 1px 细线。
    /// Creates a frameless section header with a title, optional right-aligned count label, and a 1px bottom hairline.
    /// </summary>
    public static Text CreateSectionHeader(RectTransform parent, string title, float left, float top, float width,
        string objectName = "section-header", string countText = null, UiTextTone tone = UiTextTone.Title) {
        const float headerHeight = 28f;
        float titleWidth = string.IsNullOrWhiteSpace(countText) ? width : Mathf.Max(80f, width - 110f);
        Text titleLabel = AddCenteredText(parent, title, CardTitleFontSize, tone, TextAnchor.MiddleLeft,
            left, top, titleWidth, headerHeight - 2f, $"{objectName}-title", wrap: false);

        if (!string.IsNullOrWhiteSpace(countText)) {
            AddCenteredText(parent, countText, HintFontSize, UiTextTone.Muted, TextAnchor.MiddleRight,
                left + width - 104f, top, 104f, headerHeight - 2f, $"{objectName}-count", wrap: false);
        }

        AddHorizontalDivider(parent, left, top + headerHeight - 1f, width, CardHeaderSeparatorColor, 1f, $"{objectName}-line");
        return titleLabel;
    }

    /// <summary>
    /// 创建贴合原版教程/设置侧栏的扁平导航列表项：透明闲置态、淡青选中底色与左侧 3px 青蓝竖条。
    /// Creates a vanilla-style flat sidebar navigation row with a sharp 3px cyan active bar and subtle selection fill.
    /// </summary>
    public static Button CreateNavRow(RectTransform parent, float left, float top, float width, float height,
        string label, bool selected, UnityAction onClick, string objectName = "nav-row", string badgeText = null) {
        var rowObj = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = rowObj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, left, top, parent);
        rect.sizeDelta = new Vector2(width, height);

        Image bg = rowObj.GetComponent<Image>();
        bg.sprite = null;
        bg.color = selected ? NavSelectedFillColor : TransparentColor;
        bg.raycastTarget = true;

        Button button = rowObj.GetComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = selected ? Color.white : new Color(1f, 1f, 1f, 1f);
        colors.pressedColor = new Color(0.85f, 0.94f, 1f, 1f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        if (!selected) {
            var hover = rowObj.AddComponent<NavRowHoverTint>();
            hover.Target = bg;
            hover.NormalColor = TransparentColor;
            hover.HoverColor = NavHoverFillColor;
        }
        if (onClick != null) {
            button.onClick.AddListener(onClick);
        }

        if (selected) {
            var barObj = new GameObject("active-bar", typeof(RectTransform), typeof(Image));
            RectTransform barRect = barObj.GetComponent<RectTransform>();
            NormalizeRectWithTopLeft(barRect, 0f, 3f, rect);
            barRect.sizeDelta = new Vector2(StrongAccentWidth, Mathf.Max(8f, height - 6f));
            Image barImg = barObj.GetComponent<Image>();
            barImg.color = NavAccentColor;
            barImg.raycastTarget = false;
        }

        bool hasBadge = !string.IsNullOrWhiteSpace(badgeText);
        float badgeWidth = hasBadge ? 44f : 0f;
        AddCenteredText(rect, label, BodyFontSize, selected ? UiTextTone.Accent : UiTextTone.Body,
            TextAnchor.MiddleLeft, 14f, 0f, Mathf.Max(40f, width - 22f - badgeWidth), height, $"{objectName}-label", wrap: false);

        if (hasBadge) {
            AddCenteredText(rect, badgeText, HintFontSize, UiTextTone.Muted, TextAnchor.MiddleRight,
                width - badgeWidth - 10f, 0f, badgeWidth, height, $"{objectName}-badge", wrap: false);
        }

        return button;
    }

    /// <summary>
    /// 创建一段填充给定矩形并按 anchor 对齐的 Text。用于在 fr 网格单元里放一段居中文字的统一入口。
    /// Creates an aligned Text filling the specified rectangle.
    /// </summary>
    public static Text AddCenteredText(RectTransform parent, string label, int fontSize, Color color,
        TextAnchor anchor, float left, float top, float width, float height, string objectName, bool wrap = false) {
        Text text = UiWindow.AddText(0f, 0f, parent, label, fontSize, objectName);
        if (fontSize > 0) text.fontSize = fontSize;
        text.supportRichText = true;
        text.color = color;
        text.alignment = anchor;
        if (wrap) {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
        RectTransform rt = text.rectTransform;
        NormalizeRectWithTopLeft(rt, left, top, parent);
        rt.sizeDelta = new Vector2(width, height);
        return text;
    }

    /// <summary>
    /// 创建一段填充给定矩形并按语义色板和材质模式校准的 Text。
    /// Creates an aligned Text filling the specified rectangle using calibrated semantic tone and material mode.
    /// </summary>
    public static Text AddCenteredText(RectTransform parent, string label, int fontSize, UiTextTone tone,
        TextAnchor anchor, float left, float top, float width, float height, string objectName, bool wrap = false,
        UiTextMaterialMode materialMode = UiTextMaterialMode.Default) {
        Text text = AddCenteredText(parent, label, fontSize, UiTextStyle.ResolveColor(tone, materialMode),
            anchor, left, top, width, height, objectName, wrap);
        UiTextStyle.Apply(text, tone, materialMode);
        text.raycastTarget = false;
        return text;
    }

    /// <summary>
    /// 创建一条可动态更新的直角横向进度条，并返回填充图像。
    /// Creates a sharp vanilla-style horizontal progress bar and returns its fill Image.
    /// </summary>
    public static Image CreateProgressBar(RectTransform parent, string objectName, float left, float top,
        float width, float height, Color? fillColor = null, Color? trackColor = null) {
        return UiProgressBar.CreateProgressBar(parent, objectName, left, top, width, height, fillColor, trackColor).FillImage;
    }

    /// <summary>
    /// 更新进度条填充图像的填充比例（0 到 1）。
    /// Updates the fill ratio (0 to 1) of a progress bar fill Image.
    /// </summary>
    public static void SetProgress(Image fillImage, float progress) {
        if (fillImage == null) {
            return;
        }
        RectTransform fillRect = fillImage.rectTransform;
        fillRect.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// 构造一张贴合原版风格的直角平面区块：半透明深蓝灰底板 + 1px 细线框，可选左侧强调竖条。
    /// Creates a sharp vanilla-style rectilinear surface with a 1px hairline border and optional left accent strip.
    /// </summary>
    public static RectTransform CreateCard(RectTransform parent, string objectName, float left, float top, float width,
        float height, Color fillColor, Color borderColor, bool strong = false) {
        RectTransform rect = CreateFlatPanel(parent, objectName, left, top, width, height, fillColor, showFrame: true, frameColor: borderColor);
        if (strong) {
            AddStrongAccent(rect);
        }

        return rect;
    }

    private static void AddHairlineFrame(RectTransform parent, Color borderColor) {
        var frameObj = new GameObject("border", typeof(RectTransform));
        RectTransform frame = frameObj.GetComponent<RectTransform>();
        frame.SetParent(parent, false);
        frame.anchorMin = Vector2.zero;
        frame.anchorMax = Vector2.one;
        frame.offsetMin = Vector2.zero;
        frame.offsetMax = Vector2.zero;
        frame.localScale = Vector3.one;

        CreateEdge(frame, "top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), Vector2.zero, borderColor);
        CreateEdge(frame, "bottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f), borderColor);
        CreateEdge(frame, "left", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, -1f), borderColor);
        CreateEdge(frame, "right", new Vector2(1f, 0f), Vector2.one, new Vector2(-1f, 1f), new Vector2(0f, -1f), borderColor);
    }

    private static void CreateEdge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax, Color color) {
        var edge = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = edge.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        rt.localScale = Vector3.one;
        Image img = edge.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private static void AddStrongAccent(RectTransform parent) {
        var obj = new GameObject("accent-strip", typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, 0f, 0f, parent);
        rect.sizeDelta = new Vector2(StrongAccentWidth, parent.sizeDelta.y);

        Image image = obj.GetComponent<Image>();
        image.sprite = null;
        image.color = StrongAccentColor;
        image.raycastTarget = false;
    }

    /// <summary>
    /// 约定区块顶部 28px 为标题带：标题文字 + 底部 1px 分隔线。
    /// Adds a 28px section title header with a bottom 1px separator line.
    /// </summary>
    public static Text AddCardHeader(UiWindow wnd, RectTransform parent, string title,
        string objectName = "card-header",
        float left = CardPaddingLeft, float right = CardPaddingRight) {
        Text text = UiWindow.AddText(left, 4f, parent, title, CardTitleFontSize, $"{objectName}-title");
        text.supportRichText = true;
        text.color = Orange;

        AddHorizontalDivider(parent, left, CardHeaderHeight - 1f, parent.sizeDelta.x - left - right,
            CardHeaderSeparatorColor, 1f, $"{objectName}-separator");

        return text;
    }

    public static Text AddCardTitle(UiWindow wnd, RectTransform parent, float left, float top, string title,
        int fontSize = CardTitleFontSize, string objectName = "card-title") {
        Text text = UiWindow.AddText(left, top, parent, title, fontSize, objectName);
        text.supportRichText = true;
        text.color = Orange;
        return text;
    }

    public static Text AddCardSummary(UiWindow wnd, RectTransform parent, float left, float top, string textValue = "",
        float width = 360f, int fontSize = BodyFontSize, string objectName = "card-summary") {
        Text text = UiWindow.AddText(left, top, parent, textValue, fontSize, objectName);
        text.supportRichText = true;
        text.color = White;
        text.rectTransform.sizeDelta = new Vector2(width, 24f);
        return text;
    }

    public static RectTransform CreateContentCard(RectTransform parent, string objectName, float left, float top,
        float width, float height, bool strong = false) {
        return CreateCard(parent, objectName, left, top, width, height, CardFillColor,
            strong ? CardBorderColorStrong : CardBorderColor, strong);
    }

    /// <summary>
    /// 创建贴合原版风格的底部操作栏（顶部由 1px 细线分隔，无圆角边框）。
    /// Creates a vanilla-style footer band with a 1px top hairline divider and no rounded frame.
    /// </summary>
    public static RectTransform CreateFooterCard(RectTransform parent, string objectName, float top,
        float width = DesignWidth, float height = FooterHeight) {
        RectTransform footer = CreateFlatPanel(parent, objectName, 0f, top, width, height, FooterFillColor, showFrame: false);
        AddHorizontalDivider(footer, 0f, 0f, width, FooterBorderColor, 1f, $"{objectName}-divider");
        return footer;
    }

    /// <summary>
    /// 添加一个居中的"暂无内容"空态提示。与常规正文文本共用容器父节点。
    /// Adds a centered empty-state hint label.
    /// </summary>
    public static Text AddEmptyStateHint(UiWindow wnd, RectTransform parent, float left, float top, float width,
        float height, string textValue = "暂无内容", string objectName = "empty-state-hint") {
        Text text = UiWindow.AddText(left, top, parent, textValue, BodyFontSize, objectName);
        text.supportRichText = true;
        text.color = EmptyStateTextColor;
        text.alignment = TextAnchor.MiddleCenter;
        text.rectTransform.sizeDelta = new Vector2(width, height);
        return text;
    }

    /// <summary>
    /// 切换区块 border 颜色以反映选中/悬停/普通三态。
    /// Switches a surface's border color between normal, hover, selected, and strong visual states.
    /// </summary>
    public static void SetCardState(RectTransform card, CardVisualState state) {
        if (card == null) {
            return;
        }

        Transform border = card.Find("border");
        if (border == null) {
            return;
        }

        Color color = state switch {
            CardVisualState.Selected => CardBorderColorSelected,
            CardVisualState.Hover => CardBorderColorHover,
            CardVisualState.Strong => CardBorderColorStrong,
            _ => CardBorderColor,
        };

        if (border.TryGetComponent(out Image singleImage)) {
            singleImage.color = color;
            return;
        }

        for (int i = 0; i < border.childCount; i++) {
            if (border.GetChild(i).TryGetComponent(out Image edgeImage)) {
                edgeImage.color = color;
            }
        }
    }

    /// <summary>
    /// 构造一张可滚动的直角平面区块，默认启用自动隐藏右侧细滚动条。
    /// Creates a scrollable sharp-edged surface with an auto-hiding slim vertical scrollbar by default.
    /// </summary>
    public static RectTransform CreateScrollableContentCard(RectTransform parent, string objectName, float left,
        float top, float width, float height, float contentHeight, bool strong = false) {
        return CreateScrollableContentCard(parent, objectName, left, top, width, height, contentHeight, strong,
            showScrollbar: true);
    }

    /// <summary>
    /// 构造一张可滚动的直角平面区块并显式控制是否启用自动隐藏右侧细滚动条。
    /// Creates a scrollable sharp-edged surface with explicit control over its auto-hiding slim vertical scrollbar.
    /// </summary>
    public static RectTransform CreateScrollableContentCard(RectTransform parent, string objectName, float left,
        float top, float width, float height, float contentHeight, bool strong, bool showScrollbar) {
        const float scrollbarWidth = 5f;
        const float scrollbarGap = 4f;
        RectTransform card = CreateContentCard(parent, objectName, left, top, width, height, strong);
        card.gameObject.AddComponent<UIScrollZone>();

        var viewportObj = new GameObject($"{objectName}-viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        RectTransform viewport = viewportObj.GetComponent<RectTransform>();
        viewport.SetParent(card, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(2f, 2f);
        viewport.offsetMax = showScrollbar ? new Vector2(-(scrollbarWidth + scrollbarGap + 4f), -2f) : new Vector2(-2f, -2f);
        viewport.localScale = Vector3.one;

        Image viewportImage = viewportObj.GetComponent<Image>();
        viewportImage.color = TransparentColor;
        viewportImage.raycastTarget = true;

        var contentObj = new GameObject($"{objectName}-content", typeof(RectTransform));
        RectTransform content = contentObj.GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, Mathf.Max(contentHeight, height));
        content.localScale = Vector3.one;

        ScrollRect scroll = card.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.viewport = viewport;
        scroll.content = content;
        if (showScrollbar) {
            Scrollbar scrollbar = CreateVerticalScrollbar(card, $"{objectName}-scrollbar", scrollbarWidth, insetX: 3f, insetY: 3f);
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.verticalScrollbarSpacing = scrollbarGap;
        }
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
        scroll.inertia = true;
        scroll.decelerationRate = 0.135f;
        scroll.verticalNormalizedPosition = 1f;

        return content;
    }

    /// <summary>
    /// 创建带裁剪、鼠标滚轮和自动隐藏右侧细滚动条的无边框滚动区域，返回内部 Content RectTransform。
    /// Creates a borderless scrollable area with RectMask2D clipping, wheel support, and an auto-hiding slim vertical scrollbar.
    /// </summary>
    public static RectTransform CreateScrollableArea(RectTransform parent, string objectName, float left,
        float top, float width, float height, float contentHeight, Color? backgroundColor = null) {
        const float scrollbarWidth = 5f;
        const float scrollbarGap = 5f;

        var rootObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        RectTransform root = rootObject.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(root, left, top, parent);
        root.sizeDelta = new Vector2(width, height);
        rootObject.AddComponent<UIScrollZone>();

        Image rootBg = rootObject.GetComponent<Image>();
        rootBg.color = backgroundColor ?? TransparentColor;
        rootBg.raycastTarget = backgroundColor.HasValue && backgroundColor.Value.a > 0f;

        var viewportObject = new GameObject($"{objectName}-viewport",
            typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.SetParent(root, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = new Vector2(-(scrollbarWidth + scrollbarGap), 0f);
        viewport.localScale = Vector3.one;

        Image viewportImage = viewportObject.GetComponent<Image>();
        viewportImage.color = TransparentColor;
        viewportImage.raycastTarget = true;

        var contentObject = new GameObject($"{objectName}-content", typeof(RectTransform));
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, Mathf.Max(contentHeight, height));
        content.localScale = Vector3.one;

        Scrollbar scrollbar = CreateVerticalScrollbar(root, $"{objectName}-scrollbar", scrollbarWidth, insetX: 0f, insetY: 0f);
        ScrollRect scroll = rootObject.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        scroll.verticalScrollbarSpacing = scrollbarGap;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
        scroll.inertia = true;
        scroll.decelerationRate = 0.135f;
        scroll.verticalNormalizedPosition = 1f;
        return content;
    }

    /// <summary>
    /// 将滚动区域或可滚动区块恢复到顶部。
    /// Resets a scrollable area or scrollable surface back to the top.
    /// </summary>
    public static void ScrollToTop(RectTransform contentRoot) {
        ScrollRect scroll = contentRoot?.parent?.parent?.GetComponent<ScrollRect>();
        if (scroll != null) {
            scroll.verticalNormalizedPosition = 1f;
        }
    }

    private static Scrollbar CreateVerticalScrollbar(RectTransform parent, string objectName, float width,
        float insetX, float insetY) {
        var scrollbarObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        RectTransform scrollbarRect = scrollbarObject.GetComponent<RectTransform>();
        scrollbarRect.SetParent(parent, false);
        scrollbarRect.anchorMin = new Vector2(1f, 0f);
        scrollbarRect.anchorMax = new Vector2(1f, 1f);
        scrollbarRect.pivot = new Vector2(1f, 0.5f);
        scrollbarRect.anchoredPosition = new Vector2(-insetX, 0f);
        scrollbarRect.sizeDelta = new Vector2(width, -insetY * 2f);
        scrollbarRect.localScale = Vector3.one;

        Image trackImage = scrollbarObject.GetComponent<Image>();
        trackImage.sprite = null;
        trackImage.color = ScrollbarTrackColor;

        var slidingObject = new GameObject("sliding-area", typeof(RectTransform));
        RectTransform slidingRect = slidingObject.GetComponent<RectTransform>();
        slidingRect.SetParent(scrollbarRect, false);
        slidingRect.anchorMin = Vector2.zero;
        slidingRect.anchorMax = Vector2.one;
        slidingRect.offsetMin = Vector2.zero;
        slidingRect.offsetMax = Vector2.zero;
        slidingRect.localScale = Vector3.one;

        var handleObject = new GameObject("handle", typeof(RectTransform), typeof(Image));
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.SetParent(slidingRect, false);
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = Vector2.one;
        handleRect.offsetMin = Vector2.zero;
        handleRect.offsetMax = Vector2.zero;
        handleRect.localScale = Vector3.one;

        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.sprite = null;
        handleImage.color = ScrollbarHandleColor;

        Scrollbar scrollbar = scrollbarObject.GetComponent<Scrollbar>();
        scrollbar.handleRect = handleRect;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        return scrollbar;
    }

    private sealed class NavRowHoverTint : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler {
        public Image Target;
        public Color NormalColor;
        public Color HoverColor;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData) {
            if (Target != null) Target.color = HoverColor;
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData) {
            if (Target != null) Target.color = NormalColor;
        }
    }
}

/// <summary>
/// 页面区块视觉状态。
/// Visual states for page surface borders.
/// </summary>
public enum CardVisualState {
    Normal,
    Hover,
    Selected,
    Strong,
}
