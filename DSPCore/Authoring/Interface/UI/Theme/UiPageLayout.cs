#nullable disable
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;
using static DSPCore.UiStyle;

namespace DSPCore;

/// <summary>
/// 统一页面卡片骨架，负责把各页面收敛为"圆角 + 填充 + 描边 + 标题带"的一致版式。
/// Unified page card, scroll area, and progress bar scaffold for DSPCore UI pages.
/// </summary>
public static class UiPageLayout {
    public const float DesignWidth = 1082f;
    public const float DesignHeight = 767f;
    public const float HeaderHeight = 72f;
    public const float FooterHeight = 56f;
    public const float Gap = 16f;
    public const float InnerGap = 14f;

    /// <summary>字号四档：页标题 / 卡标题 / 正文 / 辅助说明。</summary>
    public const int PageTitleFontSize = 20;
    public const int CardTitleFontSize = 15;
    public const int BodyFontSize = 13;
    public const int HintFontSize = 12;

    /// <summary>卡内默认内边距 (左,上,右,下)。</summary>
    public const float CardPaddingLeft = 18f;
    public const float CardPaddingTop = 14f;
    public const float CardPaddingRight = 18f;
    public const float CardPaddingBottom = 18f;

    /// <summary>卡内统一边距：DSL 底层 ContentCard / ScrollableContentCard / FooterCard / Header 默认内边距。</summary>
    public const float CardInnerPadding = 10f;

    /// <summary>卡顶部标题带高度，CardHeader 约定用这一高度。</summary>
    public const float CardHeaderHeight = 28f;

    /// <summary>强调卡左侧橙色条宽度。</summary>
    public const float StrongAccentWidth = 3f;

    public static readonly Color TransparentColor = new(0f, 0f, 0f, 0f);

    /// <summary>卡片默认填充：深灰半透明，让卡片从黑色背景浮起。</summary>
    public static readonly Color CardFillColor = new(30f / 255f, 35f / 255f, 40f / 255f, 0.4f);

    /// <summary>Header 填充：稍亮一点，强化页顶存在感。</summary>
    public static readonly Color HeaderFillColor = new(36f / 255f, 42f / 255f, 48f / 255f, 0.45f);

    /// <summary>Footer 填充：与普通卡一致。</summary>
    public static readonly Color FooterFillColor = CardFillColor;

    public static readonly Color HeaderBorderColor = new(0.40f, 0.73f, 1f, 0.58f);
    public static readonly Color CardBorderColor = new(1f, 1f, 1f, 0.18f);
    public static readonly Color CardBorderColorStrong = new(0.72f, 0.86f, 1f, 0.32f);
    public static readonly Color FooterBorderColor = new(1f, 1f, 1f, 0.20f);

    /// <summary>强调卡左侧竖条颜色：与页面主题橙一致。</summary>
    public static readonly Color StrongAccentColor = new(1f, 0.65f, 0.18f, 0.95f);

    /// <summary>卡标题下方分隔线颜色。</summary>
    public static readonly Color CardHeaderSeparatorColor = new(1f, 1f, 1f, 0.14f);

    /// <summary>选中态：比普通卡更亮的蓝白色描边，配合 hover/激活态使用。</summary>
    public static readonly Color CardBorderColorSelected = new(1f, 0.78f, 0.32f, 0.72f);

    /// <summary>鼠标悬停态：普通卡基础上亮度抬升的描边。</summary>
    public static readonly Color CardBorderColorHover = new(1f, 1f, 1f, 0.36f);

    /// <summary>空态提示文本颜色：比正文再低一档的灰白，避免抢视觉。</summary>
    public static readonly Color EmptyStateTextColor = new(1f, 1f, 1f, 0.45f);

    /// <summary>进度条轨道默认颜色。Default progress bar track color.</summary>
    public static readonly Color ProgressTrackColor = new(1f, 1f, 1f, 0.10f);

    /// <summary>进度条主填充默认颜色。Default progress bar fill color.</summary>
    public static readonly Color ProgressFillColor = new(0.32f, 0.76f, 0.92f, 0.92f);

    /// <summary>自动隐藏滚动条轨道颜色。Default auto-hiding scrollbar track color.</summary>
    public static readonly Color ScrollbarTrackColor = new(1f, 1f, 1f, 0.08f);

    /// <summary>自动隐藏滚动条滑块颜色。Default auto-hiding scrollbar handle color.</summary>
    public static readonly Color ScrollbarHandleColor = new(0.72f, 0.82f, 0.88f, 0.62f);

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

    public static HeaderRefs CreatePageHeader(UiWindow wnd, RectTransform parent, string title, string summary = "",
        string objectName = "page-header", float width = DesignWidth, float height = HeaderHeight) {
        RectTransform header = CreateCard(parent, objectName, 0f, 0f, width, height, HeaderFillColor,
            HeaderBorderColor);

        const float padX = 22f;
        float innerWidth = width - padX * 2f;
        float titleHeight = height * 0.5f;
        float summaryHeight = height - titleHeight;

        Text titleText = AddCenteredText(header, title, PageTitleFontSize, UiTextTone.Title, TextAnchor.MiddleLeft,
            padX, 0f, innerWidth, titleHeight, $"{objectName}-title", wrap: false);
        Text summaryText = AddCenteredText(header, summary, BodyFontSize, UiTextTone.Body, TextAnchor.MiddleLeft,
            padX, titleHeight, innerWidth, summaryHeight, $"{objectName}-summary", wrap: true);

        return new(header, titleText, summaryText);
    }

    /// <summary>
    /// 创建一段填充给定矩形并按 anchor 对齐的 Text。用于在 fr 网格单元里放一段居中文字的统一入口。
    /// Creates an aligned Text filling the specified rectangle.
    /// </summary>
    public static Text AddCenteredText(RectTransform parent, string label, int fontSize, Color color,
        TextAnchor anchor, float left, float top, float width, float height, string objectName, bool wrap = false) {
        Text text = UiWindow.AddText(0f, 0f, parent, label, fontSize, objectName);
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
    /// 创建一条可动态更新的横向圆角进度条，并返回填充图像。
    /// Creates a rounded horizontal progress bar and returns its fill Image.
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
    /// 构造一张卡：圆角填充 + 1 px 描边。可选强调态（左侧一条橙色侧条）。
    /// Creates a rounded card with fill, 1px border, and optional left accent strip.
    /// </summary>
    public static RectTransform CreateCard(RectTransform parent, string objectName, float left, float top, float width,
        float height, Color fillColor, Color borderColor, bool strong = false) {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, left, top, parent);
        rect.sizeDelta = new Vector2(width, height);

        Image fillImage = obj.GetComponent<Image>();
        fillImage.sprite = UiRoundedSpriteFactory.GetFillSprite();
        fillImage.type = Image.Type.Sliced;
        fillImage.color = fillColor;
        fillImage.raycastTarget = false;

        AddBorderOverlay(rect, borderColor);
        if (strong) {
            AddStrongAccent(rect);
        }

        return rect;
    }

    private static void AddBorderOverlay(RectTransform parent, Color borderColor) {
        var obj = new GameObject("border", typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        Image image = obj.GetComponent<Image>();
        image.sprite = UiRoundedSpriteFactory.GetBorderSprite();
        image.type = Image.Type.Sliced;
        image.color = borderColor;
        image.raycastTarget = false;
    }

    private static void AddStrongAccent(RectTransform parent) {
        var obj = new GameObject("accent-strip", typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(rect, 0f, 6f, parent);
        rect.sizeDelta = new Vector2(StrongAccentWidth, parent.sizeDelta.y - 12f);

        Image image = obj.GetComponent<Image>();
        image.sprite = UiRoundedSpriteFactory.GetFillSprite();
        image.type = Image.Type.Sliced;
        image.color = StrongAccentColor;
        image.raycastTarget = false;
    }

    /// <summary>
    /// 约定卡内顶部 28 px 为标题带：橙色卡标题 + 底部 1 px 分隔线。
    /// Adds a 28px card title header with an orange label and bottom separator line.
    /// </summary>
    public static Text AddCardHeader(UiWindow wnd, RectTransform parent, string title,
        string objectName = "card-header",
        float left = CardPaddingLeft, float right = CardPaddingRight) {
        Text text = UiWindow.AddText(left, 4f, parent, title, CardTitleFontSize, $"{objectName}-title");
        text.supportRichText = true;
        text.color = Orange;

        var separatorObj = new GameObject($"{objectName}-separator", typeof(RectTransform), typeof(Image));
        RectTransform sep = separatorObj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(sep, left, CardHeaderHeight - 1f, parent);
        sep.sizeDelta = new Vector2(parent.sizeDelta.x - left - right, 1f);

        Image sepImg = separatorObj.GetComponent<Image>();
        sepImg.color = CardHeaderSeparatorColor;
        sepImg.raycastTarget = false;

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

    public static RectTransform CreateFooterCard(RectTransform parent, string objectName, float top,
        float width = DesignWidth, float height = FooterHeight) {
        return CreateCard(parent, objectName, 0f, top, width, height, FooterFillColor, FooterBorderColor);
    }

    /// <summary>
    /// 添加一个居中的"暂无内容"空态提示。与常规正文文本共用卡片父节点。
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
    /// 切换卡片 border 颜色以反映选中/悬停/普通三态。
    /// Switches a card's border color between normal, hover, selected, and strong visual states.
    /// </summary>
    public static void SetCardState(RectTransform card, CardVisualState state) {
        if (card == null) {
            return;
        }

        Transform border = card.Find("border");
        if (border == null) {
            return;
        }

        if (!border.TryGetComponent(out Image image)) {
            return;
        }

        image.color = state switch {
            CardVisualState.Selected => CardBorderColorSelected,
            CardVisualState.Hover => CardBorderColorHover,
            CardVisualState.Strong => CardBorderColorStrong,
            _ => CardBorderColor,
        };
    }

    /// <summary>
    /// 构造一张可滚动的圆角卡片，默认启用自动隐藏右侧滚动条。
    /// Creates a scrollable rounded card with an auto-hiding vertical scrollbar by default.
    /// </summary>
    public static RectTransform CreateScrollableContentCard(RectTransform parent, string objectName, float left,
        float top, float width, float height, float contentHeight, bool strong = false) {
        return CreateScrollableContentCard(parent, objectName, left, top, width, height, contentHeight, strong,
            showScrollbar: true);
    }

    /// <summary>
    /// 构造一张可滚动的圆角卡片并显式控制是否启用自动隐藏右侧滚动条。
    /// Creates a scrollable rounded card with explicit control over its auto-hiding vertical scrollbar.
    /// </summary>
    public static RectTransform CreateScrollableContentCard(RectTransform parent, string objectName, float left,
        float top, float width, float height, float contentHeight, bool strong, bool showScrollbar) {
        const float scrollbarWidth = 8f;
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
            Scrollbar scrollbar = CreateVerticalScrollbar(card, $"{objectName}-scrollbar", scrollbarWidth, insetX: 4f, insetY: 4f);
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
    /// 创建带裁剪、鼠标滚轮和自动隐藏右侧滚动条的无边框滚动区域，返回内部 Content RectTransform。
    /// Creates a borderless scrollable area with RectMask2D clipping, wheel support, and an auto-hiding vertical scrollbar.
    /// </summary>
    public static RectTransform CreateScrollableArea(RectTransform parent, string objectName, float left,
        float top, float width, float height, float contentHeight) {
        const float scrollbarWidth = 8f;
        const float scrollbarGap = 5f;

        var rootObject = new GameObject(objectName, typeof(RectTransform), typeof(ScrollRect));
        RectTransform root = rootObject.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(root, left, top, parent);
        root.sizeDelta = new Vector2(width, height);
        rootObject.AddComponent<UIScrollZone>();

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
    /// 将滚动区域或可滚动卡片恢复到顶部。
    /// Resets a scrollable area or scrollable card back to the top.
    /// </summary>
    public static void ScrollToTop(RectTransform contentRoot) {
        ScrollRect scroll = contentRoot?.parent?.parent?.GetComponent<ScrollRect>();
        if (scroll != null) {
            scroll.verticalNormalizedPosition = 1f;
        }
    }

    private static Scrollbar CreateVerticalScrollbar(RectTransform parent, string objectName, float width,
        float insetX, float insetY) {
        Sprite sprite = UiRoundedSpriteFactory.GetFillSprite();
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
        trackImage.sprite = sprite;
        trackImage.type = Image.Type.Sliced;
        trackImage.color = ScrollbarTrackColor;

        var slidingObject = new GameObject("sliding-area", typeof(RectTransform));
        RectTransform slidingRect = slidingObject.GetComponent<RectTransform>();
        slidingRect.SetParent(scrollbarRect, false);
        slidingRect.anchorMin = Vector2.zero;
        slidingRect.anchorMax = Vector2.one;
        slidingRect.offsetMin = Vector2.one;
        slidingRect.offsetMax = -Vector2.one;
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
        handleImage.sprite = sprite;
        handleImage.type = Image.Type.Sliced;
        handleImage.color = ScrollbarHandleColor;

        Scrollbar scrollbar = scrollbarObject.GetComponent<Scrollbar>();
        scrollbar.handleRect = handleRect;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        return scrollbar;
    }
}

/// <summary>
/// 页面卡片视觉状态。
/// Visual states for page card borders.
/// </summary>
public enum CardVisualState {
    Normal,
    Hover,
    Selected,
    Strong,
}
