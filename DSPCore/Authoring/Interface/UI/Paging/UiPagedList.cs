#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>设置分页列表的节点、每页容量和空态提示。Configures a paged list's node, page size and empty state.</summary>
public class UiPagedListOptions
{
    internal UiPagedListOptions() { }

    /// <summary>可选的根节点名称。Optional name for the root node.</summary>
    public string? ObjectName { get; set; }

    /// <summary>每页条目数，必须为正。Positive number of entries per page.</summary>
    public int PageSize { get; set; } = UiPagerState.DefaultPageSize;

    /// <summary>可选的空列表提示或本地化键。Optional empty-list hint or localization key.</summary>
    public string? EmptyText { get; set; }
}

/// <summary>
/// DSPCore UI 短入口门面。
/// Short entry facade for DSPCore UI controls.
/// </summary>
public static partial class Ui
{
    /// <summary>
    /// 创建分页列表控件，复用固定槽位渲染当前页，并保持稳定键选中。
    /// Creates a paged list control that reuses fixed slots for the current page and keeps stable-key selection.
    /// </summary>
    /// <typeparam name="T">条目类型。Item type.</typeparam>
    /// <param name="parent">父节点。Parent node.</param>
    /// <param name="left">距父节点左上角向右偏移。Left offset from the parent's top-left corner.</param>
    /// <param name="top">距父节点左上角向下偏移。Top offset from the parent's top-left corner.</param>
    /// <param name="width">列表宽度。List width.</param>
    /// <param name="height">列表高度，包含底部分页条。List height, including the pager strip.</param>
    /// <param name="keySelector">条目稳定键选择器。Stable key selector for items.</param>
    /// <param name="bind">把条目写入槽位的回调，参数为完整列表下标、条目和槽位。Callback that writes an item into a slot; receives the full-list index, item, and slot.</param>
    /// <param name="configure">可选分页设置。Optional paging configuration.</param>
    /// <returns>分页列表控件。Paged list control.</returns>
    public static UiPagedList<T> PagedList<T>(RectTransform parent, float left, float top, float width,
        float height, Func<T, string> keySelector, Action<int, T, UiPagedSlot> bind,
        Action<UiPagedListOptions>? configure = null)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
        if (bind == null) throw new ArgumentNullException(nameof(bind));
        UiPagingValidation.RequirePositiveFinite(width, nameof(width));
        UiPagingValidation.RequirePositiveFinite(height, nameof(height));
        var options = new UiPagedListOptions();
        configure?.Invoke(options);
        if (options.PageSize < 1) throw new ArgumentOutOfRangeException(nameof(options.PageSize));
        return UiPagedList<T>.Create(parent, options.ObjectName ?? "paged-list", left, top, width, height, keySelector, bind,
            options.PageSize, options.EmptyText);
    }
}

/// <summary>
/// 分页列表的一个可复用槽位，暴露标题、副标题、状态、图标和进度条。
/// One reusable paged-list slot exposing title, subtitle, status, icon, and progress bar.
/// </summary>
public sealed class UiPagedSlot
{
    internal UiPagedSlot(RectTransform root, Text title, Text subtitle, Text status, Image icon, UiProgressBar progress)
    {
        Root = root;
        Title = title;
        Subtitle = subtitle;
        Status = status;
        Icon = icon;
        Progress = progress;
    }

    /// <summary>槽位卡片根节点。Slot card root node.</summary>
    public RectTransform Root { get; }

    /// <summary>标题文本。Title text.</summary>
    public Text Title { get; }

    /// <summary>副标题文本。Subtitle text.</summary>
    public Text Subtitle { get; }

    /// <summary>状态文本。Status text.</summary>
    public Text Status { get; }

    /// <summary>图标图像，默认关闭。Icon image; disabled by default.</summary>
    public Image Icon { get; }

    /// <summary>进度条控件，默认隐藏。Progress bar control; hidden by default.</summary>
    public UiProgressBar Progress { get; }

    /// <summary>槽位承载的完整列表下标，未占用时为 -1。Full-list index carried by the slot; -1 when unoccupied.</summary>
    public int Index { get; internal set; } = -1;

    /// <summary>槽位是否处于选中态。Whether the slot is selected.</summary>
    public bool Selected { get; private set; }

    /// <summary>
    /// 切换槽位选中描边。
    /// Switches the slot selection border.
    /// </summary>
    /// <param name="selected">是否选中。Whether the slot is selected.</param>
    public void SetSelected(bool selected)
    {
        if (Selected == selected) return;
        Selected = selected;
        UiPageLayout.SetCardState(Root, selected ? CardVisualState.Selected : CardVisualState.Normal);
    }

    /// <summary>
    /// 设置槽位图标，sprite 为空时关闭图标。
    /// Sets the slot icon; a null sprite disables the icon.
    /// </summary>
    /// <param name="sprite">图标贴图。Icon sprite.</param>
    /// <param name="tint">可选着色。Optional tint.</param>
    public void SetIcon(Sprite? sprite, Color? tint = null)
    {
        Icon.sprite = sprite;
        Icon.color = tint ?? Color.white;
        Icon.enabled = sprite != null;
    }

    /// <summary>关闭槽位图标。Disables the slot icon.</summary>
    public void ClearIcon()
    {
        Icon.sprite = null;
        Icon.enabled = false;
    }

    /// <summary>
    /// 显示进度条并写入 0 到 1 的进度。
    /// Shows the progress bar and writes a 0-to-1 progress value.
    /// </summary>
    /// <param name="value">进度值。Progress value.</param>
    /// <param name="tint">可选填充色。Optional fill color.</param>
    public void SetProgress(float value, Color? tint = null)
    {
        UiPagingWidgets.SetActive(Progress.gameObject, true);
        Progress.SetFillColor(tint ?? UiPageLayout.ProgressFillColor);
        Progress.SetProgress(value);
    }

    /// <summary>隐藏进度条。Hides the progress bar.</summary>
    public void HideProgress()
    {
        UiPagingWidgets.SetActive(Progress.gameObject, false);
    }
}

/// <summary>
/// 分页列表控件，复用固定槽位渲染当前页，支持稳定键选中、越界回收、空态、滚轮翻页和可选增量刷新。
/// Paged list control that reuses fixed slots for the current page and supports stable-key selection, out-of-range recovery, empty state, wheel paging, and optional incremental refresh.
/// </summary>
/// <typeparam name="T">条目类型。Item type.</typeparam>
public sealed class UiPagedList<T>
{
    internal static string DefaultEmptyText => UiLabels.Empty;
    private const float CardPadding = 8f;
    private const float FooterHeight = 44f;
    private const float SlotGap = 4f;

    private UiPagedListState<T> state = null!;
    private UiPagedSlot[] slots = Array.Empty<UiPagedSlot>();
    private UiPager pager = null!;
    private Text emptyHint = null!;
    private RectTransform root = null!;
    private Action<int, T, UiPagedSlot> bind = null!;
    private UiPagingWheel? wheel;
    private string? emptyText;
    private int renderedSelectedSlot = -1;
    private bool renderedEmpty = true;
    private float nextRefresh;
    private float refreshInterval;
    private bool wheelPaging = true;
    private bool rendering;
    private bool renderPending;
    private bool selectionChangedPending;

    private UiPagedList()
    {
    }

    /// <summary>列表根卡片。List root card.</summary>
    public RectTransform Root => root;

    /// <summary>分页列表状态。Paged list state.</summary>
    internal UiPagedListState<T> State => state;

    /// <summary>当前选中条目的稳定键，空态为 null。Stable key of the selected item; null when empty.</summary>
    public string? SelectedKey => state.SelectedKey;

    /// <summary>当前选中条目在完整列表中的下标，空态为 -1。Full-list index of the selected item; -1 when empty.</summary>
    public int SelectedIndex => state.SelectedIndex;

    /// <summary>当前条目快照。Current item snapshot.</summary>
    public IReadOnlyList<T> Items => state.Items;

    /// <summary>当前是否没有任何条目。Whether the list currently has no items.</summary>
    public bool IsEmpty => state.IsEmpty;

    /// <summary>当前页下标。Current page index.</summary>
    public int PageIndex => state.Pager.PageIndex;

    /// <summary>总页数。Total page count.</summary>
    public int PageCount => state.Pager.PageCount;

    /// <summary>内置分页条的页码格式或本地化键。Page format or localization key for the built-in pager.</summary>
    public string? PageFormat
    {
        get => pager.PageFormat;
        set => pager.PageFormat = value;
    }

    /// <summary>空态文案。Empty-state text.</summary>
    public string EmptyText
    {
        get => string.IsNullOrEmpty(emptyText) ? DefaultEmptyText : ModResources.Translate(emptyText!, fallback: emptyText!);
        set
        {
            emptyText = value;
            UiPagingWidgets.SetText(emptyHint, EmptyText);
            if (renderedEmpty) OnEmptyTextChanged?.Invoke();
        }
    }

    /// <summary>
    /// 可选的条目版本选择器；提供后内容未变化的槽位在刷新时跳过绑定。
    /// Optional item version selector; when provided, slots whose content did not change skip binding on refresh.
    /// </summary>
    public Func<T, int>? VersionSelector
    {
        get => state.VersionSelector;
        set
        {
            state.VersionSelector = value;
            state.InvalidateSlots();
        }
    }

    /// <summary>可选的数据源；设置后配合刷新间隔做增量刷新。Optional data source used with the refresh interval for incremental refresh.</summary>
    public Func<IReadOnlyList<T>>? Source { get; set; }

    /// <summary>自动刷新间隔（秒），不大于 0 时只在调用方刷新时更新。Auto refresh interval in seconds; values at or below 0 refresh only when the caller pushes data.</summary>
    public float RefreshInterval
    {
        get => refreshInterval;
        set
        {
            UiPagingValidation.RequireFinite(value, nameof(value));
            refreshInterval = value;
        }
    }

    /// <summary>选中变化后的回调，参数为新的稳定键。Callback raised after the selection changes; receives the new stable key.</summary>
    public event Action<string?>? SelectionChanged;

    /// <summary>是否允许鼠标悬停时滚轮翻页。Whether the mouse wheel turns pages while hovering the list.</summary>
    public bool WheelPaging
    {
        get => wheelPaging;
        set
        {
            wheelPaging = value;
            if (wheel != null) wheel.enabled = value;
        }
    }

    internal Action? OnEmpty { get; set; }
    internal Action? OnEmptyTextChanged { get; set; }
    internal Action? OnLocalizationChanged { get; set; }
    internal Action<int, T>? AfterRender { get; set; }

    internal static UiPagedList<T> Create(RectTransform parent, string objectName, float left, float top, float width,
        float height, Func<T, string> keySelector, Action<int, T, UiPagedSlot> bind, int pageSize, string? emptyText)
    {
        UiPagingValidation.RequirePositiveFinite(width, nameof(width));
        UiPagingValidation.RequirePositiveFinite(height, nameof(height));
        var list = new UiPagedList<T>();
        list.state = new UiPagedListState<T>(pageSize, keySelector);
        list.bind = bind;
        list.emptyText = emptyText;
        list.root = UiPageLayout.CreateContentCard(parent, objectName, left, top, width, height);

        float innerWidth = width - CardPadding * 2f;
        float slotAreaHeight = height - CardPadding * 2f - FooterHeight;
        if (slotAreaHeight < 1f) slotAreaHeight = 1f;
        float slotHeight = (slotAreaHeight - SlotGap * (pageSize - 1)) / pageSize;
        if (slotHeight < 1f) slotHeight = 1f;
        list.slots = new UiPagedSlot[pageSize];
        for (int i = 0; i < pageSize; i++)
        {
            int slotIndex = i;
            float slotTop = CardPadding + i * (slotHeight + SlotGap);
            UiPagedSlot slot = CreateSlot(list.root, $"{objectName}-slot-{i}", CardPadding, slotTop, innerWidth, slotHeight,
                () => list.SelectSlot(slotIndex));
            list.slots[i] = slot;
            UiPagingWidgets.SetActive(slot.Root.gameObject, false);
        }

        list.emptyHint = UiPageLayout.AddCenteredText(list.root, string.Empty, UiPageLayout.BodyFontSize,
            UiTextTone.Muted, TextAnchor.MiddleCenter, CardPadding, CardPadding, innerWidth, slotAreaHeight,
            objectName + "-empty", wrap: true);
        UiPagingWidgets.SetText(list.emptyHint, list.EmptyText);
        UiPagingWidgets.SetActive(list.emptyHint.gameObject, true);

        float footerTop = height - CardPadding - 36f;
        list.pager = new UiPager(list.root, objectName + "-pager", CardPadding, footerTop, innerWidth, list.state.Pager);
        list.pager.PageChanged += _ => list.Render();

        if (list.root.gameObject.AddComponent<UiPagingTicker>() is UiPagingTicker ticker)
        {
            ticker.OnTick = list.Tick;
        }
        list.wheel = UiPagingWheel.Attach(list.root, list.Step);
        UiLocalizationWatcher.Attach(list.root, list.RefreshLocalization);
        return list;
    }

    /// <summary>
    /// 推入一份条目快照并渲染当前页。
    /// Pushes an item snapshot and renders the current page.
    /// </summary>
    /// <param name="items">条目快照；为空时按空列表处理。Item snapshot; null is treated as an empty list.</param>
    /// <returns>本次刷新的可见变化标记。Visible change flags for this refresh.</returns>
    public UiPagingChange Refresh(IReadOnlyList<T> items)
    {
        UiPagingChange change = state.Sync(items);
        if ((change & UiPagingChange.Selection) != 0) selectionChangedPending = true;
        Render();
        return change;
    }

    /// <summary>
    /// 按稳定键选中条目。
    /// Selects an item by its stable key.
    /// </summary>
    /// <param name="key">稳定键。Stable key.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool Select(string key)
    {
        int previousPage = state.Pager.PageIndex;
        bool changed = state.SelectKey(key);
        bool pageChanged = state.Pager.PageIndex != previousPage;
        if (!changed && !pageChanged) return false;
        if (changed) selectionChangedPending = true;
        Render();
        return changed;
    }

    /// <summary>
    /// 按完整列表下标选中条目。
    /// Selects an item by its full-list index.
    /// </summary>
    /// <param name="index">完整列表下标。Full-list index.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool SelectIndex(int index)
    {
        int previousPage = state.Pager.PageIndex;
        bool changed = state.SelectIndex(index);
        bool pageChanged = state.Pager.PageIndex != previousPage;
        if (!changed && !pageChanged) return false;
        if (changed) selectionChangedPending = true;
        Render();
        return changed;
    }

    /// <summary>
    /// 按当前页槽位选中条目。
    /// Selects an item by its current-page slot.
    /// </summary>
    /// <param name="slot">页内槽位下标。Slot index within the page.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool SelectSlot(int slot)
    {
        int previousPage = state.Pager.PageIndex;
        bool changed = state.SelectSlot(slot);
        bool pageChanged = state.Pager.PageIndex != previousPage;
        if (!changed && !pageChanged) return false;
        if (changed) selectionChangedPending = true;
        Render();
        return changed;
    }

    /// <summary>
    /// 清空槽位绑定记录，使下一次刷新重绑所有可见槽位。
    /// Clears slot bind records so the next refresh rebinds every visible slot.
    /// </summary>
    public void Invalidate()
    {
        state.InvalidateSlots();
    }

    /// <summary>
    /// 由控件内部定时器驱动，按刷新间隔拉取数据源。
    /// Driven by the control's internal ticker; pulls the data source at the refresh interval.
    /// </summary>
    internal void Tick()
    {
        Func<IReadOnlyList<T>>? source = Source;
        float interval = RefreshInterval;
        if (source == null || interval <= 0f || float.IsNaN(interval) || float.IsInfinity(interval)) return;
        if (!root.gameObject.activeInHierarchy) return;
        float now = Time.unscaledTime;
        if (now < nextRefresh) return;
        nextRefresh = now + interval;
        Refresh(source());
    }

    private void RefreshLocalization()
    {
        UiPagingWidgets.SetText(emptyHint, EmptyText);
        if (renderedEmpty) OnEmptyTextChanged?.Invoke();
        Invalidate();
        OnLocalizationChanged?.Invoke();
        Render();
    }

    private void Step(int delta)
    {
        if (!wheelPaging) return;
        pager.Step(delta);
    }

    private void Render()
    {
        if (rendering)
        {
            renderPending = true;
            return;
        }

        rendering = true;
        try
        {
            // Bound callbacks may request another selection or refresh. Drain without recursion.
            const int maxPasses = 32;
            for (int pass = 0; pass < maxPasses; pass++)
            {
                renderPending = false;
                RenderOnce();
                if (renderPending) continue;
                if (selectionChangedPending)
                {
                    selectionChangedPending = false;
                    SelectionChanged?.Invoke(state.SelectedKey);
                }
                if (!renderPending && !selectionChangedPending) return;
            }
            throw new InvalidOperationException("Paged list callbacks keep changing the selection or refreshing the list.");
        }
        finally
        {
            rendering = false;
        }
    }

    private bool IsRenderSnapshotCurrent(IReadOnlyList<T> items, int pageIndex, int selectedIndex,
        string? selectedKey)
    {
        return ReferenceEquals(state.Items, items)
            && state.Pager.PageIndex == pageIndex
            && state.SelectedIndex == selectedIndex
            && string.Equals(state.SelectedKey, selectedKey, StringComparison.Ordinal);
    }

    private void RenderOnce()
    {
        IReadOnlyList<T> items = state.Items;
        int pageIndex = state.Pager.PageIndex;
        int selectedIndex = state.SelectedIndex;
        string? selectedKey = state.SelectedKey;
        bool empty = items.Count == 0;
        if (renderedEmpty != empty)
        {
            renderedEmpty = empty;
            UiPagingWidgets.SetActive(emptyHint.gameObject, empty);
            if (empty)
            {
                OnEmpty?.Invoke();
                if (renderPending || !IsRenderSnapshotCurrent(items, pageIndex, selectedIndex, selectedKey))
                {
                    renderPending = true;
                    return;
                }
            }
        }

        int pageSize = state.SlotCount;
        for (int i = 0; i < pageSize; i++)
        {
            UiPagedSlot slot = slots[i];
            int index = state.Pager.IndexOfSlot(i);
            if (index < 0)
            {
                if (slot.Index >= 0)
                {
                    slot.Index = -1;
                    UiPagingWidgets.SetActive(slot.Root.gameObject, false);
                }
                continue;
            }
            T item = items[index];
            slot.Index = index;
            UiPagingWidgets.SetActive(slot.Root.gameObject, true);
            if (state.NeedsBind(i, index, item))
            {
                bind(index, item, slot);
                if (renderPending || !IsRenderSnapshotCurrent(items, pageIndex, selectedIndex, selectedKey))
                {
                    renderPending = true;
                    return;
                }
                state.MarkBound(i, index, item);
            }
        }

        if (renderPending || !IsRenderSnapshotCurrent(items, pageIndex, selectedIndex, selectedKey))
        {
            renderPending = true;
            return;
        }

        int selectedSlot = state.Pager.SlotOfIndex(state.SelectedIndex);
        if (selectedSlot != renderedSelectedSlot)
        {
            if (renderedSelectedSlot >= 0 && renderedSelectedSlot < slots.Length)
            {
                slots[renderedSelectedSlot].SetSelected(false);
            }
            if (selectedSlot >= 0 && selectedSlot < slots.Length)
            {
                slots[selectedSlot].SetSelected(true);
            }
            renderedSelectedSlot = selectedSlot;
        }

        pager.Refresh();
        int selected = state.SelectedIndex;
        if (selected >= 0 && selected < items.Count)
        {
            AfterRender?.Invoke(selected, items[selected]);
        }
        if (renderPending || !IsRenderSnapshotCurrent(items, pageIndex, selectedIndex, selectedKey))
        {
            renderPending = true;
        }
    }

    private static UiPagedSlot CreateSlot(RectTransform parent, string objectName, float left, float top, float width,
        float height, Action onClick)
    {
        UiPagingWidgets.ButtonRefs button = UiPagingWidgets.CreateButton(parent, objectName, left, top, width, height, onClick);
        RectTransform root = button.Root;
        float iconSize = Mathf.Min(36f, height - 16f);
        if (iconSize < 12f) iconSize = 12f;
        Image icon = UiPagingWidgets.CreateIcon(root, objectName + "-icon", 8f, (height - iconSize) * 0.5f, iconSize);
        float textLeft = 8f + iconSize + 8f;
        float textWidth = width - textLeft - 10f;
        if (textWidth < 10f) textWidth = 10f;
        Text title = UiPageLayout.AddCenteredText(root, string.Empty, UiPageLayout.BodyFontSize, UiTextTone.Body,
            TextAnchor.MiddleLeft, textLeft, height * 0.06f, textWidth, height * 0.34f, objectName + "-title");
        Text subtitle = UiPageLayout.AddCenteredText(root, string.Empty, UiPageLayout.HintFontSize, UiTextTone.Muted,
            TextAnchor.MiddleLeft, textLeft, height * 0.38f, textWidth, height * 0.30f, objectName + "-subtitle");
        Text status = UiPageLayout.AddCenteredText(root, string.Empty, UiPageLayout.HintFontSize, UiTextTone.Body,
            TextAnchor.MiddleLeft, textLeft, height * 0.68f, textWidth, height * 0.28f, objectName + "-status");
        title.raycastTarget = false;
        subtitle.raycastTarget = false;
        status.raycastTarget = false;
        UiProgressBar progress = UiProgressBar.CreateProgressBar(root, objectName + "-progress", 8f, height - 4f,
            width - 20f, 3f);
        UiPagingWidgets.SetActive(progress.gameObject, false);
        return new UiPagedSlot(root, title, subtitle, status, icon, progress);
    }
}

/// <summary>
/// 每帧驱动分页列表按刷新间隔拉取数据源。
/// Drives a paged list to pull its data source at the refresh interval every frame.
/// </summary>
internal sealed class UiPagingTicker : MonoBehaviour
{
    internal Action? OnTick;

    private void Update()
    {
        OnTick?.Invoke();
    }
}
