using System;
using System.Collections.Generic;
using UnityEngine;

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
        PagerStateOverflowTests();
        PagedListSelectionTests();
        PagedListCrossPageSelectionTests();
        PagedListSelectionFlagsTests();
        PagedListSyncFailureTests();
        PagedListIndependentInstancesTests();
        PagingValidationTests();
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

    private static void PagerStateOverflowTests()
    {
        var pager = new UiPagerState(8);
        pager.SetCount(30);
        True(pager.SetPage(1), "overflow test starts on page one");
        True(pager.Move(int.MaxValue), "huge forward move changes page");
        Equal(3, pager.PageIndex, "huge forward move clamps to last page");
        False(pager.Move(int.MaxValue), "huge forward move on last page is a no-op");
        Equal(3, pager.PageIndex, "last page stays after repeated huge forward move");
        True(pager.SetPage(1), "return to page one before backward overflow");
        True(pager.Move(int.MinValue), "huge backward move changes page");
        Equal(0, pager.PageIndex, "huge backward move clamps to first page");
        False(pager.Move(int.MinValue), "huge backward move on first page is a no-op");
        Equal(0, pager.PageIndex, "first page stays after repeated huge backward move");
        True(pager.SetPage(2), "return to page two");
        True(pager.Move(int.MaxValue - 1), "near-max forward move changes page");
        Equal(3, pager.PageIndex, "near-max forward move lands on last page");

        pager.SetCount(int.MaxValue);
        pager.SetPage(int.MaxValue);
        Equal(268435456, pager.PageCount, "maximum count includes the partial page");
        Equal(7, pager.VisibleCount, "last page has seven valid slots");
        Equal(int.MaxValue - 1, pager.IndexOfSlot(6), "last addressable item");
        Equal(-1, pager.IndexOfSlot(7), "unused slot has no item");
        True(pager.SetCount(int.MinValue), "negative result count clears the last page");
        Equal("0 / 0", pager.ToString(), "clear leaves no phantom pages");
        var empty = new UiPagerState(8);
        False(empty.Move(int.MaxValue), "empty pager ignores huge move");
        Equal(0, empty.PageIndex, "empty pager stays on page zero");
    }

    private static void PagedListCrossPageSelectionTests()
    {
        var items = new List<PagingItem>();
        for (int i = 0; i < 10; i++)
        {
            items.Add(new PagingItem { Key = "k" + i, Version = 1 });
        }

        var state = new UiPagedListState<PagingItem>(4, item => item.Key);
        state.Sync(items);
        True(state.SelectKey("k6"), "select key on second page");
        Equal("k6", state.SelectedKey, "cross-page key selection updates key");
        Equal(6, state.SelectedIndex, "cross-page key selection updates index");
        Equal(1, state.Pager.PageIndex, "cross-page key selection turns to target page");
        Equal(2, state.Pager.SlotOfIndex(state.SelectedIndex), "selected key occupies a visible slot");

        True(state.SelectIndex(9), "select index on third page");
        Equal(2, state.Pager.PageIndex, "cross-page index selection turns to target page");
        Equal(1, state.Pager.SlotOfIndex(state.SelectedIndex), "selected index occupies a visible slot");
        False(state.SelectIndex(9), "reselecting current index is a no-op");
        Equal(2, state.Pager.PageIndex, "no-op selection keeps page");

        True(state.SelectKey("k0"), "select key on first page");
        Equal(0, state.Pager.PageIndex, "cross-page key selection turns back to first page");
        True(state.Pager.Next(), "turn away from selected page");
        Equal(1, state.Pager.PageIndex, "page turns away while selection stays stable");
        Equal(-1, state.Pager.SlotOfIndex(state.SelectedIndex), "selection remains off visible page after manual page turn");
        False(state.SelectIndex(0), "reselecting off-page selected index reports no selection change");
        Equal(0, state.Pager.PageIndex, "reselecting off-page selected item reveals its page");

        True(state.Pager.Next(), "turn away again");
        False(state.SelectKey("k0"), "reselecting off-page selected key reports no selection change");
        Equal(0, state.Pager.PageIndex, "reselecting off-page selected key reveals its page");
    }

    private static void PagedListSelectionFlagsTests()
    {
        var first = new PagingItem { Key = "first", Version = 1 };
        var second = new PagingItem { Key = "second", Version = 1 };
        var state = new UiPagedListState<PagingItem>(2, item => item.Key);

        const UiPagingChange transition = UiPagingChange.Content | UiPagingChange.Empty | UiPagingChange.Selection;
        Equal(UiPagingChange.None, state.Sync(null), "missing source starts empty");
        Equal(UiPagingChange.None, state.Sync(Array.Empty<PagingItem>()), "empty source stays empty");
        Equal(transition, state.Sync(new[] { first }), "first row enables list and detail together");
        Equal("first", state.SelectedKey, "first row selected");
        Equal(UiPagingChange.Selection, state.Sync(new[] { second }), "same-size replacement changes selection at the same index");
        Equal("second", state.SelectedKey, "replacement owns detail");
        Equal(0, state.SelectedIndex, "replacement stays at index zero");
        Equal(transition, state.Sync(null), "disconnected source clears detail and count together");
        Equal(null, state.SelectedKey, "no stale key after disconnect");
        Equal(-1, state.SelectedIndex, "no stale index after disconnect");
    }

    private static void PagedListSyncFailureTests()
    {
        var a = new PagingItem { Key = "a", Version = 1 };
        var b = new PagingItem { Key = "b", Version = 1 };
        var c = new PagingItem { Key = "c", Version = 1 };
        var rejected = new PagingItem { Key = "bad" };
        PagingItem? failing = rejected;
        var state = new UiPagedListState<PagingItem>(2, item =>
            item == failing ? throw new InvalidOperationException("selector failed") : item.Key);
        state.Sync(new[] { a, b, c });
        True(state.SelectKey("c"), "open detail on the partial last page");
        var filtered = new[] { b, rejected };
        ThrowsUi<InvalidOperationException>(() => state.Sync(filtered), "failure after scanning the first candidate");
        Equal(3, state.Items.Count, "failed filtering preserves rows");
        Equal(3, state.Pager.Count, "failed filtering preserves count");
        Equal(2, state.Pager.PageCount, "failed filtering preserves navigation");
        Equal(1, state.Pager.PageIndex, "failed filtering cannot clamp the visible page");
        True(ReferenceEquals(c, state.Items[state.Pager.IndexOfSlot(0)]), "old visible slot still opens C");
        failing = a;
        ThrowsUi<InvalidOperationException>(() => state.SelectIndex(0), "failed jump across pages");
        Equal(1, state.Pager.PageIndex, "failed jump leaves visible page intact");
        Equal("c", state.SelectedKey, "detail still belongs to C");
        Equal(2, state.SelectedIndex, "C remains selected at its old index");
        failing = null;
        Equal(UiPagingChange.Content | UiPagingChange.Page | UiPagingChange.Selection, state.Sync(filtered),
            "retry commits filtering, page clamp and replacement together");
        Equal(2, state.Pager.Count, "retry commits filtered count");
        Equal("b", state.SelectedKey, "first surviving row replaces C");
        True(state.SelectSlot(1) && ReferenceEquals(rejected, state.Items[state.SelectedIndex]), "recovered row is selectable");
        Equal(UiPagingChange.None, state.Sync(filtered), "no deferred changes after retry");
    }

    private static void PagedListIndependentInstancesTests()
    {
        var itemsA = new List<PagingItem>
        {
            new() { Key = "a1" }, new() { Key = "a2" }, new() { Key = "a3" }
        };
        var itemsB = new List<PagingItem> { new() { Key = "b1" }, new() { Key = "b2" } };
        var stateA = new UiPagedListState<PagingItem>(2, item => item.Key);
        var stateB = new UiPagedListState<PagingItem>(1, item => item.Key);
        stateA.Sync(itemsA);
        stateB.Sync(itemsB);
        True(stateA.SelectKey("a3"), "first instance selects its third item");
        Equal(1, stateA.Pager.PageIndex, "first instance turns page");
        Equal(0, stateB.Pager.PageIndex, "second instance page stays put");
        Equal("b1", stateB.SelectedKey, "second instance selection stays put");
        True(stateB.Pager.Next(), "second instance turns independently");
        Equal(1, stateB.Pager.PageIndex, "second instance page advances");
        Equal(1, stateA.Pager.PageIndex, "first instance page is unchanged");
        True(stateA.SelectIndex(0), "first instance returns to first page item");
        Equal(0, stateA.Pager.PageIndex, "first instance page returns to zero");
        Equal(1, stateB.Pager.PageIndex, "second instance page still independent");
    }

    private static void PagingValidationTests()
    {
        var parent = (RectTransform)new GameObject("pager-host").transform;
        foreach (var width in new[] { float.NaN, float.PositiveInfinity, 0f, -1f })
            ThrowsUi<ArgumentOutOfRangeException>(() => Ui.Pager(parent, 0, 0, width), "invalid pager width");
        Equal(0, parent.childCount, "invalid requests cannot leave orphaned controls");
        var pager = Ui.Pager(parent, 0, 0, 0.5f);
        pager.SetCount(1);
        Equal("1 / 1", pager.PageLabel, "finite positive width creates a usable pager after rejection");
        var list = Ui.PagedList(parent, 0, 0, 300, 300, (PagingItem item) => item.Key, (_, _, _) => { });
        list.RefreshInterval = 0.5f;
        foreach (var invalid in new[] { float.NaN, float.NegativeInfinity })
        {
            ThrowsUi<ArgumentOutOfRangeException>(() => list.RefreshInterval = invalid, "invalid update interval");
            Equal(0.5f, list.RefreshInterval, "rejection preserves the existing refresh schedule");
        }
        list.RefreshInterval = 0f;
        list.RefreshInterval = -1f;
        list.Refresh(new[] { new PagingItem { Key = "manual" } });
        Equal("manual", list.SelectedKey, "manual refresh remains available without a positive timer");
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

        state.MarkBound(0, 0, a);
        False(state.NeedsBind(0, 0, a), "cache is warm before invalidation");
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
