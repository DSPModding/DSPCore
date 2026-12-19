using System;
using System.Collections.Generic;
using System.Reflection;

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

        UiPagingChange change = state.Sync(Array.Empty<PagingItem>());
        False((change & UiPagingChange.Selection) != 0, "initial empty sync reports no selection change");
        Equal(UiPagingChange.None, state.Sync(Array.Empty<PagingItem>()), "repeated empty sync reports no change");

        change = state.Sync(new List<PagingItem> { first });
        True((change & UiPagingChange.Selection) != 0, "empty to non-empty reports automatic selection");
        True((change & UiPagingChange.Empty) != 0, "empty to non-empty reports empty state change");
        Equal("first", state.SelectedKey, "empty to non-empty selects first item");

        change = state.Sync(new List<PagingItem> { second });
        True((change & UiPagingChange.Selection) != 0, "deleted selected item reports fallback selection");
        False((change & UiPagingChange.Empty) != 0, "replacement keeps non-empty state");
        Equal("second", state.SelectedKey, "deleted selected item falls back to first item");
        Equal(0, state.SelectedIndex, "fallback selects index zero");

        change = state.Sync(Array.Empty<PagingItem>());
        True((change & UiPagingChange.Selection) != 0, "becoming empty reports selection cleared");
        True((change & UiPagingChange.Empty) != 0, "becoming empty reports empty state change");
        Equal(null, state.SelectedKey, "becoming empty clears selected key");
        Equal(-1, state.SelectedIndex, "becoming empty clears selected index");
    }

    private static void PagedListSyncFailureTests()
    {
        var a = new PagingItem { Key = "a", Version = 1 };
        var b = new PagingItem { Key = "b", Version = 1 };
        var c = new PagingItem { Key = "c", Version = 1 };
        bool failKey = false;
        var state = new UiPagedListState<PagingItem>(2, item =>
        {
            if (failKey) throw new InvalidOperationException("selector failed");
            return item.Key;
        });
        state.Sync(new List<PagingItem> { a, b });
        True(state.SelectIndex(1), "select second item before failure");
        failKey = true;
        bool syncThrew = false;
        try
        {
            state.Sync(new List<PagingItem> { a, b, c });
        }
        catch (InvalidOperationException)
        {
            syncThrew = true;
        }
        True(syncThrew, "failed sync propagates selector exception");
        Equal(2, state.Items.Count, "failed sync keeps previous item snapshot");
        Equal(2, state.Pager.Count, "failed sync keeps previous pager count");
        Equal(1, state.Pager.PageCount, "failed sync keeps previous page count");
        Equal("b", state.SelectedKey, "failed sync keeps selected key");
        Equal(1, state.SelectedIndex, "failed sync keeps selected index");

        bool selectThrew = false;
        try
        {
            state.SelectIndex(1);
        }
        catch (InvalidOperationException)
        {
            selectThrew = true;
        }
        True(selectThrew, "failed selection propagates selector exception");
        Equal("b", state.SelectedKey, "failed selection keeps selected key");
        Equal(1, state.SelectedIndex, "failed selection keeps selected index");

        failKey = false;
        UiPagingChange change = state.Sync(new List<PagingItem> { a, b, c });
        True((change & UiPagingChange.Content) != 0, "retry after selector failure reports content");
        Equal(3, state.Items.Count, "retry after selector failure commits snapshot");
        Equal(3, state.Pager.Count, "retry after selector failure updates pager count");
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
        var validationType = typeof(UiPagerState).Assembly.GetType("DSPCore.UiPagingValidation");
        if (validationType == null) throw new InvalidOperationException("paging validation helper exists");
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo? positive = validationType.GetMethod("RequirePositiveFinite", flags);
        MethodInfo? finite = validationType.GetMethod("RequireFinite", flags);
        if (positive == null || finite == null) throw new InvalidOperationException("paging validation methods exist");
        PagingExpect<ArgumentOutOfRangeException>(() => positive.Invoke(null, new object[] { float.NaN, "width" }), "positive finite rejects NaN");
        PagingExpect<ArgumentOutOfRangeException>(() => positive.Invoke(null, new object[] { float.PositiveInfinity, "width" }), "positive finite rejects infinity");
        PagingExpect<ArgumentOutOfRangeException>(() => positive.Invoke(null, new object[] { 0f, "width" }), "positive finite rejects zero");
        PagingExpect<ArgumentOutOfRangeException>(() => positive.Invoke(null, new object[] { -1f, "width" }), "positive finite rejects negative");
        positive.Invoke(null, new object[] { 0.5f, "width" });
        PagingExpect<ArgumentOutOfRangeException>(() => finite.Invoke(null, new object[] { float.NaN, "value" }), "finite rejects NaN");
        PagingExpect<ArgumentOutOfRangeException>(() => finite.Invoke(null, new object[] { float.NegativeInfinity, "value" }), "finite rejects infinity");
        finite.Invoke(null, new object[] { 0f, "value" });
        finite.Invoke(null, new object[] { -1f, "value" });
        finite.Invoke(null, new object[] { 0.5f, "value" });
    }

    private static void PagingExpect<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TargetInvocationException ex) when (ex.InnerException is TException)
        {
            return;
        }
        catch (Exception ex) when (ex is TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }
        throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, no exception thrown");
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
