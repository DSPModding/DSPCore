using System;
using System.Collections.Generic;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class PagingItem
    {
        public string Key = string.Empty;
        public int Version;
        public string Title = string.Empty;
    }

    private static void PagingTests()
    {
        PagerStateTests();
        PagedListSelectionTests();
        PagedListSlotReuseTests();
    }

    private static void PagerStateTests()
    {
        var pager = new UiPagerState(8);
        True(pager.IsEmpty, "new pager is empty");
        Equal(0, pager.PageCount, "empty page count");
        Equal("0 / 0", pager.ToString(), "empty page label");
        False(pager.CanGoPrevious, "empty pager cannot go back");
        False(pager.CanGoNext, "empty pager cannot go forward");
        Equal(-1, pager.IndexOfSlot(0), "empty pager has no slot");
        Equal(-1, pager.SlotOfIndex(0), "empty pager has no index slot");

        False(pager.SetCount(20), "initial count keeps page zero");
        Equal(3, pager.PageCount, "20 items in pages of 8");
        Equal(8, pager.VisibleCount, "full first page");
        Equal("1 / 3", pager.ToString(), "first page label");
        True(pager.CanGoNext, "first page can go forward");

        True(pager.Next(), "turn to page two");
        Equal(1, pager.PageIndex, "page index advances");
        Equal(8, pager.FirstIndex, "second page first index");
        Equal(8, pager.IndexOfSlot(0), "slot zero maps to index eight");
        Equal(15, pager.IndexOfSlot(7), "slot seven maps to index fifteen");
        Equal(0, pager.SlotOfIndex(8), "index eight sits on slot zero");
        Equal(-1, pager.SlotOfIndex(7), "index seven is off the second page");
        Equal(-1, pager.SlotOfIndex(16), "index sixteen is off the second page");

        True(pager.Next(), "turn to last page");
        Equal(2, pager.PageIndex, "last page index");
        Equal(4, pager.VisibleCount, "last page holds four items");
        Equal("3 / 3", pager.ToString(), "last page label");
        False(pager.CanGoNext, "last page cannot go forward");
        False(pager.Next(), "next on last page does nothing");
        Equal(2, pager.PageIndex, "page stays on last page");
        Equal(-1, pager.IndexOfSlot(4), "slot four is out of range on last page");
        Equal(3, pager.SlotOfIndex(19), "last item sits on slot three");

        True(pager.SetCount(3), "shrinking clamps the page back");
        Equal(0, pager.PageIndex, "page clamps to first page");
        Equal(1, pager.PageCount, "three items fit one page");
        Equal(3, pager.VisibleCount, "clamped page shows three items");
        False(pager.SetCount(3), "same count keeps the page");

        False(pager.SetCount(0), "clearing count keeps page zero");
        True(pager.IsEmpty, "zero count is empty");
        Equal("0 / 0", pager.ToString(), "cleared page label");

        pager.SetCount(30);
        False(pager.SetPage(-5), "negative page clamps to zero without moving");
        True(pager.SetPage(99), "out-of-range page clamps to last page");
        Equal(3, pager.PageIndex, "clamped to last page");
        False(pager.Move(0), "zero step never moves");
        True(pager.Move(-2), "backward step");
        Equal(1, pager.PageIndex, "backward step lands on page one");
        pager.Reset();
        Equal(0, pager.Count, "reset clears count");
        Equal(0, pager.PageIndex, "reset clears page");
    }

    private static void PagedListSelectionTests()
    {
        var items = new List<PagingItem>();
        for (int i = 0; i < 10; i++)
        {
            items.Add(new PagingItem { Key = "k" + i, Version = 1, Title = "Item " + i });
        }

        var state = new UiPagedListState<PagingItem>(4, item => item.Key);
        UiPagingChange change = state.Sync(items);
        True((change & UiPagingChange.Content) != 0, "first sync reports content");
        True((change & UiPagingChange.Empty) != 0, "first sync leaves empty state");
        True((change & UiPagingChange.Selection) != 0, "first sync selects the first item");
        Equal("k0", state.SelectedKey, "first item selected by stable key");
        Equal(0, state.SelectedIndex, "first item index");
        False(state.IsEmpty, "ten items are not empty");
        Equal(UiPagingChange.None, state.Sync(items), "identical sync reports no change");

        True(state.SelectSlot(2), "select slot two");
        Equal("k2", state.SelectedKey, "slot two selects third item");
        Equal(2, state.SelectedIndex, "slot two selects index two");
        False(state.SelectSlot(2), "reselecting the same slot is a no-op");
        False(state.SelectSlot(4), "out-of-range slot keeps selection");
        False(state.SelectSlot(-1), "negative slot keeps selection");
        False(state.SelectKey("missing"), "unknown key keeps selection");
        Equal("k2", state.SelectedKey, "selection survives out-of-range requests");

        True(state.Pager.Next(), "turn to second page");
        Equal(4, state.Pager.IndexOfSlot(0), "second page starts at index four");
        Equal(-1, state.Pager.SlotOfIndex(state.SelectedIndex), "selection stays off the visible page");
        Equal("k2", state.SelectedKey, "page turn keeps stable selection");

        // 越界回收：条目减少后页下标回收到有效范围，选中项仍按稳定键定位。
        change = state.Sync(items.GetRange(0, 5));
        True((change & UiPagingChange.Content) != 0, "shrink reports content");
        False((change & UiPagingChange.Page) != 0, "five items still fit two pages");
        Equal(1, state.Pager.PageIndex, "page one remains valid");
        Equal("k2", state.SelectedKey, "selection key survives shrink");
        Equal(2, state.SelectedIndex, "selection index follows the key");

        // 越界回收：页下标与选中项同时越界时回到第一页首项。
        change = state.Sync(items.GetRange(0, 2));
        True((change & UiPagingChange.Page) != 0, "page clamps when items shrink below page");
        True((change & UiPagingChange.Selection) != 0, "vanished selection falls back");
        Equal(0, state.Pager.PageIndex, "page returns to first page");
        Equal("k0", state.SelectedKey, "fallback selects first item");
        Equal(0, state.SelectedIndex, "fallback selects index zero");

        // 稳定键选中：条目重排后仍跟随原条目。
        var reordered = new List<PagingItem> { items[1], items[0], items[2] };
        state.Sync(items.GetRange(0, 3));
        state.SelectKey("k0");
        change = state.Sync(reordered);
        Equal("k0", state.SelectedKey, "reorder keeps selected key");
        Equal(1, state.SelectedIndex, "reorder moves selected index");
        True((change & UiPagingChange.Selection) != 0, "moved selection reports selection change");
        False((change & UiPagingChange.Content) != 0, "same count reports no content change");

        True(state.SelectIndex(2), "select by index");
        Equal("k2", state.SelectedKey, "index selection updates key");
        False(state.SelectIndex(9), "out-of-range index keeps selection");
        False(state.SelectIndex(-1), "negative index keeps selection");

        change = state.Sync(Array.Empty<PagingItem>());
        True((change & UiPagingChange.Empty) != 0, "empty sync reports empty");
        True(state.IsEmpty, "empty sync clears items");
        Equal(null, state.SelectedKey, "empty list clears selected key");
        Equal(-1, state.SelectedIndex, "empty list clears selected index");
        Equal(0, state.Pager.PageIndex, "empty list returns to first page");

        change = state.Sync(reordered);
        True((change & UiPagingChange.Empty) != 0, "refill leaves empty state");
        Equal(reordered[0].Key, state.SelectedKey, "refill selects first item");
        Equal(UiPagingChange.None, state.Sync(reordered), "steady sync reports no change");
    }

    private static void PagedListSlotReuseTests()
    {
        var a = new PagingItem { Key = "a", Version = 1 };
        var b = new PagingItem { Key = "b", Version = 1 };
        var c = new PagingItem { Key = "c", Version = 1 };
        var d = new PagingItem { Key = "d", Version = 1 };
        var first = new List<PagingItem> { a, b, c, d };
        var second = new List<PagingItem> { a, b, c, d };

        var state = new UiPagedListState<PagingItem>(2, item => item.Key, item => item.Version);
        state.Sync(first);
        True(state.NeedsBind(0, 0, a), "fresh slot must bind");
        state.MarkBound(0, 0, a);
        False(state.NeedsBind(0, 0, a), "same item and version skips binding");
        a.Version = 2;
        True(state.NeedsBind(0, 0, a), "version bump rebinds slot");
        state.MarkBound(0, 0, a);
        False(state.NeedsBind(0, 0, a), "rebound version skips binding");

        True(state.NeedsBind(1, 1, b), "second slot must bind");
        state.MarkBound(1, 1, b);
        False(state.NeedsBind(1, 1, b), "second slot skips unchanged bind");
        True(state.NeedsBind(1, 1, c), "different key on same index rebinds");

        // 槽位复用：翻页后槽位承载新的完整下标，必须重绑。
        True(state.Pager.Next(), "turn to second page");
        state.Sync(second);
        True(state.NeedsBind(0, 2, c), "page change rebinds slot zero");
        state.MarkBound(0, 2, c);
        False(state.NeedsBind(0, 2, c), "rebound slot skips unchanged bind");
        False(state.NeedsBind(2, 2, c), "out-of-range slot never binds");
        True(state.Pager.Previous(), "return to first page");
        state.Sync(second);
        True(state.NeedsBind(0, 0, a), "returning page rebinds slot zero");

        state.InvalidateSlots();
        True(state.NeedsBind(0, 0, a), "invalidated slots rebind");

        // 未提供版本选择器时保守重绑，内容变化仍会刷新。
        var plain = new UiPagedListState<PagingItem>(2, item => item.Key);
        plain.Sync(first);
        plain.MarkBound(0, 0, a);
        True(plain.NeedsBind(0, 0, a), "no version selector always rebinds");
        Equal(0, plain.VersionOf(a), "missing version selector reports version zero");

        var keyless = new UiPagedListState<string>(2);
        Equal("text", keyless.KeyOf("text"), "missing key selector falls back to item text");
    }
}
