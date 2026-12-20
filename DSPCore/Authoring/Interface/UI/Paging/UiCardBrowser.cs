#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// DSPCore UI 短入口门面。
/// Short entry facade for DSPCore UI controls.
/// </summary>
public static partial class Ui
{
    /// <summary>
    /// 创建卡片浏览控件：窄分页列表加宽详情区，选中变化时重绑详情并回顶。
    /// Creates a card browser with a narrow paged list plus a wide detail area; the detail rebinds and scrolls to top when the selection changes.
    /// </summary>
    /// <typeparam name="T">条目类型。Item type.</typeparam>
    /// <param name="parent">父节点。Parent node.</param>
    /// <param name="objectName">节点名称。Node name.</param>
    /// <param name="left">距父节点左上角向右偏移。Left offset from the parent's top-left corner.</param>
    /// <param name="top">距父节点左上角向下偏移。Top offset from the parent's top-left corner.</param>
    /// <param name="width">控件总宽度。Total control width.</param>
    /// <param name="height">控件总高度。Total control height.</param>
    /// <param name="keySelector">条目稳定键选择器。Stable key selector for items.</param>
    /// <param name="bindList">把条目写入列表槽位的回调。Callback that writes an item into a list slot.</param>
    /// <param name="bindDetail">把选中条目写入详情区的回调。Callback that writes the selected item into the detail area.</param>
    /// <param name="pageSize">每页条目数。Items per page.</param>
    /// <param name="listWidth">左侧列表宽度。Width of the left list.</param>
    /// <param name="emptyText">空态文案；为空时使用默认文案。Empty-state text; defaults to the built-in text when omitted.</param>
    /// <returns>卡片浏览控件。Card browser control.</returns>
    public static UiCardBrowser<T> CardBrowser<T>(RectTransform parent, string objectName, float left, float top, float width,
        float height, Func<T, string> keySelector, Action<int, T, UiPagedSlot> bindList, Action<T, UiCardDetail> bindDetail,
        int pageSize = UiPagerState.DefaultPageSize, float listWidth = 270f, string? emptyText = null)
    {
        return CardBrowser(parent, objectName, left, top, width, height, 0f, 0f, keySelector, bindList, bindDetail,
            pageSize, listWidth, emptyText);
    }

    /// <summary>在列表和详情上下预留固定高度的通栏插槽，零高度省略对应节点。Reserves fixed full-width slots above and below the list and detail, omitting zero-height slots.</summary>
    public static UiCardBrowser<T> CardBrowser<T>(RectTransform parent, string objectName, float left, float top, float width,
        float height, float headerHeight, float footerHeight, Func<T, string> keySelector, Action<int, T, UiPagedSlot> bindList,
        Action<T, UiCardDetail> bindDetail, int pageSize = UiPagerState.DefaultPageSize, float listWidth = 270f, string? emptyText = null)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
        if (bindList == null) throw new ArgumentNullException(nameof(bindList));
        if (bindDetail == null) throw new ArgumentNullException(nameof(bindDetail));
        if (!IsFinite(left)) throw new ArgumentOutOfRangeException(nameof(left));
        if (!IsFinite(top)) throw new ArgumentOutOfRangeException(nameof(top));
        if (!IsFinite(width) || width <= 0f) throw new ArgumentOutOfRangeException(nameof(width));
        if (!IsFinite(height) || height <= 0f) throw new ArgumentOutOfRangeException(nameof(height));
        if (!IsFinite(headerHeight) || headerHeight < 0f || headerHeight >= height) throw new ArgumentOutOfRangeException(nameof(headerHeight));
        if (!IsFinite(footerHeight) || footerHeight < 0f || headerHeight + footerHeight >= height) throw new ArgumentOutOfRangeException(nameof(footerHeight));
        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (!IsFinite(listWidth) || listWidth <= 0f || listWidth + UiCardBrowser<T>.Gap >= width) {
            throw new ArgumentOutOfRangeException(nameof(listWidth));
        }
        return new UiCardBrowser<T>(parent, objectName ?? "card-browser", left, top, width, height, keySelector, bindList,
            bindDetail, pageSize, listWidth, emptyText, headerHeight, footerHeight);
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

/// <summary>
/// 卡片浏览控件的详情区，提供标题、正文与回顶入口。
/// Detail area of a card browser exposing title, body, and scroll-to-top.
/// </summary>
public sealed class UiCardDetail
{
    internal UiCardDetail(RectTransform root, RectTransform content, Text title, Text body)
    {
        Root = root;
        Content = content;
        Title = title;
        Body = body;
    }

    /// <summary>详情卡片根节点。Detail card root node.</summary>
    public RectTransform Root { get; }

    /// <summary>详情滚动内容根节点。Scroll content root of the detail area.</summary>
    public RectTransform Content { get; }

    /// <summary>详情标题文本。Detail title text.</summary>
    public Text Title { get; }

    /// <summary>详情正文文本。Detail body text.</summary>
    public Text Body { get; }

    /// <summary>
    /// 写入详情标题，文本未变化时不改写。
    /// Writes the detail title and skips the write when unchanged.
    /// </summary>
    /// <param name="value">标题文本。Title text.</param>
    public void SetTitle(string? value) => UiPagingWidgets.SetText(Title, value);

    /// <summary>
    /// 写入详情正文，文本未变化时不改写。
    /// Writes the detail body and skips the write when unchanged.
    /// </summary>
    /// <param name="value">正文文本。Body text.</param>
    public void SetBody(string? value) => UiPagingWidgets.SetText(Body, value);

    /// <summary>把详情滚动区恢复到顶部。Resets the detail scroll area to the top.</summary>
    public void ScrollToTop() => UiPageLayout.ScrollToTop(Content);
}

/// <summary>
/// 卡片浏览控件：左侧复用槽位分页列表，右侧滚动详情；选中变化时重绑详情并回顶。
/// Card browser control: a slot-reusing paged list on the left and a scrolling detail area on the right; the detail rebinds and scrolls to top when the selection changes.
/// </summary>
/// <typeparam name="T">条目类型。Item type.</typeparam>
public sealed class UiCardBrowser<T>
{
    internal const float Gap = 16f;
    private const float DetailPadding = 18f;
    private const float DetailTextInset = 20f;
    private const float TitleBodyGap = 12f;

    private readonly RectTransform root;
    private readonly UiPagedList<T> list;
    private readonly UiCardDetail detail;
    private readonly Action<T, UiCardDetail> bindDetail;
    private readonly UiPagedListState<T> state;
    private readonly float innerWidth;
    private readonly float viewportHeight;
    private string emptyText;
    private string? renderedKey;
    private int renderedVersion = -1;
    private bool renderedEmpty = true;
    private bool detailDirty;
    private int renderGeneration;

    internal UiCardBrowser(RectTransform parent, string objectName, float left, float top, float width, float height,
        Func<T, string> keySelector, Action<int, T, UiPagedSlot> bindList, Action<T, UiCardDetail> bindDetail,
        int pageSize, float listWidth, string? emptyText, float headerHeight, float footerHeight)
    {
        this.bindDetail = bindDetail;
        this.emptyText = string.IsNullOrEmpty(emptyText) ? UiPagedList<T>.DefaultEmptyText : emptyText!;
        root = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>()!;
        UiRectTransformUtils.NormalizeRectWithTopLeft(root, left, top, parent);
        root.sizeDelta = new Vector2(width, height);

        RectTransform CreateSlot(string suffix, float offset, float slotHeight)
        {
            var slot = new GameObject(objectName + suffix, typeof(RectTransform)).GetComponent<RectTransform>()!;
            UiRectTransformUtils.NormalizeRectWithTopLeft(slot, 0f, offset, root);
            slot.sizeDelta = new Vector2(width, slotHeight);
            return slot;
        }

        if (headerHeight > 0f) Header = CreateSlot("-header", 0f, headerHeight);
        if (footerHeight > 0f) Footer = CreateSlot("-footer", height - footerHeight, footerHeight);
        float detailHeight = height - (headerHeight + footerHeight);
        list = UiPagedList<T>.Create(root, objectName + "-list", 0f, headerHeight, listWidth, detailHeight, keySelector, bindList,
            pageSize, this.emptyText);
        state = list.State;

        float detailWidth = width - listWidth - Gap;
        RectTransform detailCard = UiPageLayout.CreateContentCard(root, objectName + "-detail", listWidth + Gap, headerHeight,
            detailWidth, detailHeight);
        viewportHeight = detailHeight - DetailPadding * 2f;
        if (viewportHeight < 1f) viewportHeight = 1f;
        innerWidth = detailWidth - DetailPadding * 2f - DetailTextInset;
        if (innerWidth < 1f) innerWidth = 1f;

        RectTransform content = UiPageLayout.CreateScrollableArea(detailCard, objectName + "-detail-scroll",
            DetailPadding, DetailPadding, detailWidth - DetailPadding * 2f, viewportHeight, viewportHeight);
        Text title = UiPageLayout.AddCenteredText(content, string.Empty, UiPageLayout.CardTitleFontSize,
            UiTextTone.Title, TextAnchor.UpperLeft, 0f, 0f, innerWidth, 24f, objectName + "-detail-title", wrap: true);
        title.fontStyle = FontStyle.Bold;
        title.supportRichText = false;
        title.resizeTextForBestFit = false;
        Text body = UiPageLayout.AddCenteredText(content, string.Empty, UiPageLayout.BodyFontSize, UiTextTone.Body,
            TextAnchor.UpperLeft, 0f, 0f, innerWidth, viewportHeight, objectName + "-detail-body", wrap: true);
        body.resizeTextForBestFit = false;
        detail = new UiCardDetail(detailCard, content, title, body);
        detail.SetBody(this.emptyText);
        MeasureDetail();
        list.AfterRender = OnAfterRender;
        list.OnEmpty = ShowEmpty;
    }

    /// <summary>控件根节点。Control root node.</summary>
    public RectTransform Root => root;

    /// <summary>固定头部插槽，未预留时为空。Fixed header slot or null when omitted.</summary>
    public RectTransform? Header { get; }

    /// <summary>固定底部插槽，未预留时为空。Fixed footer slot or null when omitted.</summary>
    public RectTransform? Footer { get; }

    /// <summary>左侧分页列表。Left paged list.</summary>
    public UiPagedList<T> List => list;

    /// <summary>右侧详情区。Right detail area.</summary>
    public UiCardDetail Detail => detail;

    /// <summary>当前选中条目的稳定键，空态为 null。Stable key of the selected item; null when empty.</summary>
    public string? SelectedKey => state.SelectedKey;

    /// <summary>当前选中条目在完整列表中的下标，空态为 -1。Full-list index of the selected item; -1 when empty.</summary>
    public int SelectedIndex => state.SelectedIndex;

    /// <summary>当前是否没有任何条目。Whether the list currently has no items.</summary>
    public bool IsEmpty => state.IsEmpty;

    /// <summary>空态文案。Empty-state text.</summary>
    public string EmptyText
    {
        get => emptyText;
        set
        {
            emptyText = string.IsNullOrEmpty(value) ? UiPagedList<T>.DefaultEmptyText : value;
            list.EmptyText = emptyText;
            if (renderedEmpty) {
                detail.SetBody(emptyText);
                MeasureDetail();
            }
        }
    }

    /// <summary>可选的条目版本选择器，用于跳过未变化的列表槽位与详情绑定。Optional item version selector used to skip unchanged list slots and detail binds.</summary>
    public Func<T, int>? VersionSelector
    {
        get => state.VersionSelector;
        set
        {
            list.VersionSelector = value;
            detailDirty = true;
            renderGeneration++;
        }
    }

    /// <summary>可选的数据源；设置后配合刷新间隔做增量刷新。Optional data source used with the refresh interval for incremental refresh.</summary>
    public Func<IReadOnlyList<T>>? Source
    {
        get => list.Source;
        set => list.Source = value;
    }

    /// <summary>自动刷新间隔（秒），不大于 0 时只在调用方刷新时更新。Auto refresh interval in seconds; values at or below 0 refresh only when the caller pushes data.</summary>
    public float RefreshInterval
    {
        get => list.RefreshInterval;
        set => list.RefreshInterval = value;
    }

    /// <summary>选中变化后的回调，参数为新的稳定键。Callback raised after the selection changes; receives the new stable key.</summary>
    public event Action<string?>? SelectionChanged
    {
        add => list.SelectionChanged += value;
        remove => list.SelectionChanged -= value;
    }

    /// <summary>是否允许鼠标悬停时滚轮翻页。Whether the mouse wheel turns pages while hovering the list.</summary>
    public bool WheelPaging
    {
        get => list.WheelPaging;
        set => list.WheelPaging = value;
    }

    /// <summary>
    /// 推入一份条目快照并渲染列表与详情。
    /// Pushes an item snapshot and renders both list and detail.
    /// </summary>
    /// <param name="items">条目快照；为空时按空列表处理。Item snapshot; null is treated as an empty list.</param>
    /// <returns>本次刷新的可见变化标记。Visible change flags for this refresh.</returns>
    public UiPagingChange Refresh(IReadOnlyList<T> items)
    {
        return list.Refresh(items);
    }

    private void ShowEmpty()
    {
        renderGeneration++;
        detailDirty = false;
        renderedEmpty = true;
        renderedKey = null;
        renderedVersion = -1;
        detail.SetTitle(string.Empty);
        detail.SetBody(emptyText);
        MeasureDetail();
        detail.ScrollToTop();
    }

    /// <summary>
    /// 按稳定键选中条目。
    /// Selects an item by its stable key.
    /// </summary>
    /// <param name="key">稳定键。Stable key.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool Select(string key) => list.Select(key);

    /// <summary>
    /// 按完整列表下标选中条目。
    /// Selects an item by its full-list index.
    /// </summary>
    /// <param name="index">完整列表下标。Full-list index.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool SelectIndex(int index) => list.SelectIndex(index);

    /// <summary>
    /// 按当前页槽位选中条目。
    /// Selects an item by its current-page slot.
    /// </summary>
    /// <param name="slot">页内槽位下标。Slot index within the page.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool SelectSlot(int slot) => list.SelectSlot(slot);

    /// <summary>
    /// 清空列表槽位与详情的绑定记录，使下一次刷新全部重绑。
    /// Clears list slot and detail bind records so the next refresh rebinds everything.
    /// </summary>
    public void Invalidate()
    {
        list.Invalidate();
        detailDirty = true;
        renderGeneration++;
    }

    private void OnAfterRender(int index, T item)
    {
        string key = state.KeyOf(item);
        int version = state.VersionOf(item);
        bool selectionChanged = !string.Equals(renderedKey, key, StringComparison.Ordinal);
        bool versionChanged = state.VersionSelector != null && renderedVersion != version;
        if (!selectionChanged && !detailDirty && !versionChanged && state.VersionSelector != null) return;
        int token = ++renderGeneration;
        renderedEmpty = false;
        bindDetail(item, detail);
        if (token != renderGeneration) return;
        if (!string.Equals(state.SelectedKey, key, StringComparison.Ordinal)) return;
        MeasureDetail();
        if (token != renderGeneration) return;
        renderedKey = key;
        renderedVersion = version;
        detailDirty = false;
        if (selectionChanged) detail.ScrollToTop();
    }

    private void MeasureDetail()
    {
        RectTransform titleRect = detail.Title.rectTransform;
        titleRect.anchoredPosition = Vector2.zero;
        titleRect.sizeDelta = new Vector2(innerWidth, titleRect.sizeDelta.y);
        bool hasTitle = !string.IsNullOrEmpty(detail.Title.text);
        float titleHeight = hasTitle ? Mathf.Ceil(detail.Title.preferredHeight) : 0f;
        titleRect.sizeDelta = new Vector2(innerWidth, titleHeight);

        RectTransform bodyRect = detail.Body.rectTransform;
        float bodyTop = hasTitle ? titleHeight + TitleBodyGap : 0f;
        bodyRect.anchoredPosition = new Vector2(0f, -bodyTop);
        bodyRect.sizeDelta = new Vector2(innerWidth, bodyRect.sizeDelta.y);
        float bodyHeight = Mathf.Ceil(detail.Body.preferredHeight);
        bodyRect.sizeDelta = new Vector2(innerWidth, bodyHeight);

        float contentHeight = bodyTop + bodyHeight + 20f;
        if (contentHeight < viewportHeight) contentHeight = viewportHeight;
        detail.Content.sizeDelta = new Vector2(detail.Content.sizeDelta.x, contentHeight);
    }
}
