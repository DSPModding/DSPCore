#nullable enable
using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 一次刷新带来的可见变化标记。
/// Visible change flags produced by one refresh.
/// </summary>
[Flags]
internal enum UiPagingChange
{
    /// <summary>没有任何可见变化。No visible change.</summary>
    None = 0,

    /// <summary>条目数量发生变化。Item count changed.</summary>
    Content = 1,

    /// <summary>当前页发生越界回收或翻页。Current page was clamped or turned.</summary>
    Page = 2,

    /// <summary>选中键或选中下标发生变化。Selected key or index changed.</summary>
    Selection = 4,

    /// <summary>空态在空与非空之间切换。Empty state toggled between empty and non-empty.</summary>
    Empty = 8,
}

/// <summary>
/// 分页控件的尺寸与间隔参数校验。
/// Parameter validation shared by paging controls.
/// </summary>
internal static class UiPagingValidation
{
    internal static void RequirePositiveFinite(float value, string paramName)
    {
        if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
        {
            throw new ArgumentOutOfRangeException(paramName);
        }
    }

    internal static void RequireFinite(float value, string paramName)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            throw new ArgumentOutOfRangeException(paramName);
        }
    }
}

/// <summary>
/// 分页位置状态，负责页数、越界回收和翻页计算。
/// Page window state that owns page count, out-of-range clamping, and page turns.
/// </summary>
internal sealed class UiPagerState
{
    /// <summary>默认每页条目数。Default items per page.</summary>
    public const int DefaultPageSize = 8;

    private int count;

    /// <summary>
    /// 创建分页状态。
    /// Creates pager state.
    /// </summary>
    /// <param name="pageSize">每页条目数，必须大于 0。Items per page; must be positive.</param>
    public UiPagerState(int pageSize = DefaultPageSize)
    {
        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));
        PageSize = pageSize;
    }

    /// <summary>每页条目数。Items per page.</summary>
    public int PageSize { get; }

    /// <summary>当前条目总数。Current total item count.</summary>
    public int Count => count;

    /// <summary>当前页下标，从 0 开始。Current zero-based page index.</summary>
    public int PageIndex { get; private set; }

    /// <summary>总页数，空列表为 0。Total page count; 0 when empty.</summary>
    public int PageCount => count <= 0 ? 0 : 1 + (count - 1) / PageSize;

    /// <summary>当前是否没有任何条目。Whether there are no items at all.</summary>
    public bool IsEmpty => count == 0;

    /// <summary>当前页第一条在完整列表中的下标。Index of the first item on the current page.</summary>
    public int FirstIndex => PageIndex * PageSize;

    /// <summary>当前页可见条目数。Number of visible items on the current page.</summary>
    public int VisibleCount
    {
        get
        {
            int remaining = count - FirstIndex;
            if (remaining <= 0) return 0;
            return remaining < PageSize ? remaining : PageSize;
        }
    }

    /// <summary>是否可以翻到上一页。Whether a previous page exists.</summary>
    public bool CanGoPrevious => PageIndex > 0;

    /// <summary>是否可以翻到下一页。Whether a next page exists.</summary>
    public bool CanGoNext => PageIndex + 1 < PageCount;

    /// <summary>
    /// 更新条目总数并把页下标收回到有效范围。
    /// Updates the item count and clamps the page index back into range.
    /// </summary>
    /// <param name="newCount">新条目总数，负数按 0 处理。New item count; negative values are treated as 0.</param>
    /// <returns>页下标是否因此改变。Whether the page index changed.</returns>
    public bool SetCount(int newCount)
    {
        if (newCount < 0) newCount = 0;
        int previousPage = PageIndex;
        count = newCount;
        PageIndex = Clamp(PageIndex);
        return previousPage != PageIndex;
    }

    /// <summary>
    /// 跳到指定页，越界时收回到有效范围。
    /// Jumps to a page and clamps out-of-range targets.
    /// </summary>
    /// <param name="page">目标页下标。Target page index.</param>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool SetPage(int page)
    {
        int clamped = Clamp(page);
        if (clamped == PageIndex) return false;
        PageIndex = clamped;
        return true;
    }

    /// <summary>
    /// 相对当前页翻页。
    /// Turns pages relative to the current page.
    /// </summary>
    /// <param name="delta">翻页步数，负数向前。Page step; negative turns back.</param>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool Move(int delta)
    {
        if (delta == 0) return false;
        int last = PageCount - 1;
        if (last < 0) return false;
        long target = (long)PageIndex + delta;
        if (target < 0) target = 0;
        else if (target > last) target = last;
        return SetPage((int)target);
    }

    /// <summary>翻到上一页。Turns to the previous page.</summary>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool Previous() => SetPage(PageIndex - 1);

    /// <summary>翻到下一页。Turns to the next page.</summary>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool Next() => SetPage(PageIndex + 1);

    /// <summary>
    /// 把页内槽位换算成完整列表下标，槽位越界返回 -1。
    /// Maps a page slot to a full-list index, or -1 when the slot is out of range.
    /// </summary>
    /// <param name="slot">页内槽位下标。Slot index within the page.</param>
    /// <returns>完整列表下标或 -1。Full-list index or -1.</returns>
    public int IndexOfSlot(int slot)
    {
        if (slot < 0 || slot >= VisibleCount) return -1;
        return FirstIndex + slot;
    }

    /// <summary>
    /// 把完整列表下标换算成页内槽位，不在当前页返回 -1。
    /// Maps a full-list index to a page slot, or -1 when the index is not on the current page.
    /// </summary>
    /// <param name="index">完整列表下标。Full-list index.</param>
    /// <returns>页内槽位或 -1。Slot index or -1.</returns>
    public int SlotOfIndex(int index)
    {
        int slot = index - FirstIndex;
        if (slot < 0 || slot >= VisibleCount) return -1;
        return slot;
    }

    /// <summary>
    /// 清空条目并回到第一页。
    /// Clears items and returns to the first page.
    /// </summary>
    public void Reset()
    {
        count = 0;
        PageIndex = 0;
    }

    /// <summary>
    /// 生成页码文本，空态为 <c>0 / 0</c>。
    /// Formats the page label; the empty state is <c>0 / 0</c>.
    /// </summary>
    /// <returns>页码文本。Page label text.</returns>
    public override string ToString()
    {
        return PageCount == 0 ? "0 / 0" : $"{PageIndex + 1} / {PageCount}";
    }

    private int Clamp(int page)
    {
        int last = PageCount - 1;
        if (last < 0) return 0;
        if (page < 0) return 0;
        return page > last ? last : page;
    }
}

/// <summary>
/// 分页列表状态，负责稳定键选中、越界回收、空态以及槽位复用与增量绑定判断。
/// Paged list state that owns stable-key selection, out-of-range recovery, empty state, slot reuse, and incremental bind decisions.
/// </summary>
/// <typeparam name="T">条目类型。Item type.</typeparam>
internal sealed class UiPagedListState<T>
{
    private readonly string?[] boundKeys;
    private readonly int[] boundIndices;
    private readonly int[] boundVersions;
    private IReadOnlyList<T> items = Array.Empty<T>();
    private string? selectedKey;
    private int selectedIndex = -1;
    private bool empty = true;

    /// <summary>
    /// 创建分页列表状态。
    /// Creates paged list state.
    /// </summary>
    /// <param name="pageSize">每页条目数。Items per page.</param>
    /// <param name="keySelector">条目稳定键选择器；为空时退回条目文本。Stable key selector; falls back to the item text when omitted.</param>
    /// <param name="versionSelector">可选的条目版本选择器，用于跳过未变化的槽位绑定。Optional item version selector used to skip unchanged slot binds.</param>
    public UiPagedListState(int pageSize = UiPagerState.DefaultPageSize, Func<T, string>? keySelector = null,
        Func<T, int>? versionSelector = null)
    {
        Pager = new UiPagerState(pageSize);
        KeySelector = keySelector;
        VersionSelector = versionSelector;
        boundKeys = new string?[Pager.PageSize];
        boundIndices = new int[Pager.PageSize];
        boundVersions = new int[Pager.PageSize];
        InvalidateSlots();
    }

    /// <summary>分页位置状态。Page window state.</summary>
    public UiPagerState Pager { get; }

    /// <summary>条目稳定键选择器。Stable key selector for items.</summary>
    public Func<T, string>? KeySelector { get; set; }

    /// <summary>可选的条目版本选择器。Optional item version selector.</summary>
    public Func<T, int>? VersionSelector { get; set; }

    /// <summary>当前条目快照。Current item snapshot.</summary>
    public IReadOnlyList<T> Items => items;

    /// <summary>当前选中条目的稳定键，空态为 null。Stable key of the selected item; null when empty.</summary>
    public string? SelectedKey => selectedKey;

    /// <summary>当前选中条目在完整列表中的下标，空态为 -1。Full-list index of the selected item; -1 when empty.</summary>
    public int SelectedIndex => selectedIndex;

    /// <summary>当前是否没有任何条目。Whether the list currently has no items.</summary>
    public bool IsEmpty => empty;

    /// <summary>物理槽位数量，等于每页条目数。Number of physical slots, equal to the page size.</summary>
    public int SlotCount => Pager.PageSize;

    /// <summary>
    /// 读取条目的稳定键。
    /// Reads the stable key of an item.
    /// </summary>
    /// <param name="item">条目。Item.</param>
    /// <returns>稳定键。Stable key.</returns>
    public string KeyOf(T item)
    {
        if (KeySelector != null) return KeySelector(item);
        return item?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// 读取条目的版本号，未提供版本选择器时固定为 0。
    /// Reads the item version; always 0 when no version selector is provided.
    /// </summary>
    /// <param name="item">条目。Item.</param>
    /// <returns>版本号。Version number.</returns>
    public int VersionOf(T item)
    {
        return VersionSelector != null ? VersionSelector(item) : 0;
    }

    /// <summary>
    /// 同步新条目快照，保持稳定键选中并回收越界页和选中项。
    /// Synchronizes a new item snapshot while keeping stable-key selection and recovering out-of-range pages and selection.
    /// </summary>
    /// <param name="newItems">新条目快照。New item snapshot.</param>
    /// <returns>本次同步的可见变化标记。Visible change flags for this synchronization.</returns>
    public UiPagingChange Sync(IReadOnlyList<T>? newItems)
    {
        IReadOnlyList<T> snapshot = newItems ?? Array.Empty<T>();
        int newCount = snapshot.Count;
        int oldPage = Pager.PageIndex;
        bool countChanged = newCount != Pager.Count;
        bool emptyChanged = (newCount == 0) != empty;
        string? previousKey = selectedKey;
        int previousIndex = selectedIndex;

        string? nextKey;
        int nextIndex;
        bool resetPage = false;
        if (newCount == 0)
        {
            nextKey = null;
            nextIndex = -1;
        }
        else
        {
            int found = IndexOfKey(snapshot, selectedKey);
            if (found < 0)
            {
                // 越界兜底：选中项消失或从未选中时回到第一页首项。
                resetPage = true;
                nextIndex = 0;
                nextKey = KeyOf(snapshot[0]);
            }
            else
            {
                nextIndex = found;
                nextKey = selectedKey;
            }
        }

        items = snapshot;
        Pager.SetCount(newCount);
        if (resetPage) Pager.SetPage(0);
        selectedKey = nextKey;
        selectedIndex = nextIndex;
        empty = newCount == 0;
        UiPagingChange change = UiPagingChange.None;
        if (countChanged) change |= UiPagingChange.Content;
        if (emptyChanged) change |= UiPagingChange.Empty;
        if (Pager.PageIndex != oldPage) change |= UiPagingChange.Page;
        if (previousIndex != selectedIndex || !string.Equals(previousKey, selectedKey, StringComparison.Ordinal))
        {
            change |= UiPagingChange.Selection;
        }
        return change;
    }

    /// <summary>
    /// 按稳定键选中条目。
    /// Selects an item by its stable key.
    /// </summary>
    /// <param name="key">稳定键。Stable key.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool SelectKey(string? key)
    {
        int found = IndexOfKey(key);
        if (found < 0) return false;
        bool changed = found != selectedIndex || !string.Equals(selectedKey, key, StringComparison.Ordinal);
        selectedKey = key;
        selectedIndex = found;
        Pager.SetPage(found / Pager.PageSize);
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
        if (index < 0 || index >= items.Count) return false;
        string key = KeyOf(items[index]);
        bool changed = index != selectedIndex || !string.Equals(selectedKey, key, StringComparison.Ordinal);
        selectedIndex = index;
        selectedKey = key;
        Pager.SetPage(index / Pager.PageSize);
        return changed;
    }

    /// <summary>
    /// 按当前页槽位选中条目，越界槽位不改变选中。
    /// Selects an item by its current-page slot; out-of-range slots keep the selection unchanged.
    /// </summary>
    /// <param name="slot">页内槽位下标。Slot index within the page.</param>
    /// <returns>选中是否改变。Whether the selection changed.</returns>
    public bool SelectSlot(int slot)
    {
        int index = Pager.IndexOfSlot(slot);
        return index >= 0 && SelectIndex(index);
    }

    /// <summary>
    /// 查找稳定键在完整列表中的下标。
    /// Finds the full-list index of a stable key.
    /// </summary>
    /// <param name="key">稳定键。Stable key.</param>
    /// <returns>下标，找不到返回 -1。Index, or -1 when missing.</returns>
    public int IndexOfKey(string? key)
    {
        return IndexOfKey(items, key);
    }

    private int IndexOfKey(IReadOnlyList<T> snapshot, string? key)
    {
        if (key == null) return -1;
        for (int i = 0; i < snapshot.Count; i++)
        {
            if (string.Equals(KeyOf(snapshot[i]), key, StringComparison.Ordinal)) return i;
        }
        return -1;
    }

    /// <summary>
    /// 判断槽位是否需要用当前条目重新绑定。
    /// Decides whether a slot must be bound again for the item it now carries.
    /// </summary>
    /// <param name="slot">物理槽位下标。Physical slot index.</param>
    /// <param name="index">槽位承载的完整列表下标。Full-list index carried by the slot.</param>
    /// <param name="item">槽位承载的条目。Item carried by the slot.</param>
    /// <returns>需要重新绑定时为 true。True when the slot must be bound again.</returns>
    public bool NeedsBind(int slot, int index, T item)
    {
        if (slot < 0 || slot >= boundIndices.Length) return false;
        if (boundIndices[slot] != index) return true;
        if (!string.Equals(boundKeys[slot], KeyOf(item), StringComparison.Ordinal)) return true;
        // 未提供版本来源时无法判断内容是否变化，保守重绑；文本写入由控件按字符串比较去重。
        return VersionSelector == null || boundVersions[slot] != VersionOf(item);
    }

    /// <summary>
    /// 记录槽位已绑定的条目身份。
    /// Records the item identity already bound into a slot.
    /// </summary>
    /// <param name="slot">物理槽位下标。Physical slot index.</param>
    /// <param name="index">槽位承载的完整列表下标。Full-list index carried by the slot.</param>
    /// <param name="item">槽位承载的条目。Item carried by the slot.</param>
    public void MarkBound(int slot, int index, T item)
    {
        if (slot < 0 || slot >= boundIndices.Length) return;
        boundIndices[slot] = index;
        boundKeys[slot] = KeyOf(item);
        boundVersions[slot] = VersionOf(item);
    }

    /// <summary>
    /// 清空槽位绑定记录，使下一次刷新重绑所有可见槽位。
    /// Clears slot bind records so the next refresh rebinds every visible slot.
    /// </summary>
    public void InvalidateSlots()
    {
        for (int i = 0; i < boundIndices.Length; i++)
        {
            boundIndices[i] = -1;
            boundKeys[i] = null;
            boundVersions[i] = 0;
        }
    }
}
