using System;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void DropdownOutsideScrollView()
    {
        var canvas = new GameObject("canvas", typeof(Canvas));
        var panel = new GameObject("panel");
        panel.transform.SetParent(canvas.transform);
        var control = new GameObject("control", typeof(UiComboBox));
        control.transform.SetParent(panel.transform);
        var box = control.AddComponent<UIComboBox>();
        var list = (RectTransform)new GameObject("list").transform;
        list.SetParent(control.transform);
        list.sizeDelta = new Vector2(90, 30);
        list.anchoredPosition = new Vector2(17, -31);
        list.localScale = new Vector3(2, 3, 1);
        box.m_DropDownList = list;
        box.isDroppedDown = true;
        OverlayPortalRuntime.OnComboBoxStateChanged(box);
        True(list.parent != control.transform && list.parent?.parent == canvas.transform, "dropdown escapes sibling panels without a scroll view");
        box.isDroppedDown = false;
        OverlayPortalRuntime.OnComboBoxStateChanged(box);
        True(list.parent == control.transform, "closing restores the control parent");
        Equal(90f, list.sizeDelta.x, "restores original dropdown width");
        Equal(new Vector2(17, -31), list.anchoredPosition, "close restores the local offset");
        Equal(3f, list.localScale.y, "portal scaling does not leak into the next open");
        box.isDroppedDown = true;
        OverlayPortalRuntime.OnComboBoxStateChanged(box);
        box.isDroppedDown = false;
        OverlayPortalRuntime.OnComboBoxDisabled(box);
        True(list.parent != control.transform, "disable avoids reparenting during destruction");
        box.isDroppedDown = true;
        OverlayPortalRuntime.OnComboBoxStateChanged(box);
        OverlayPortalRuntime.FlushDisabled();
        True(list.parent != control.transform, "old disable cannot close a reopened list");
        box.isDroppedDown = false;
        OverlayPortalRuntime.OnComboBoxDisabled(box);
        OverlayPortalRuntime.FlushDisabled();
        True(list.parent == control.transform, "disabled owner recovers its list on the next update");
    }

    private static void PickerSelectionTests(ModContext a, ModContext b)
    {
        var previous = UIRoot.instance;
        UIRoot.instance = new UIRoot();
        var ui = UIRoot.instance.uiGame;
        try
        {
            var slot = a.RegisterTab("shared", "A");
            b.RegisterTab("shared", "B");
            False(TabSlot.TryGet("shared", out _), "shared short ID is ambiguous");
            var qualified = b.PickSignal().InitialTab(a.Guid + ":shared").Open();
            Equal(slot.Value + 6, ui.signalPicker.InitialType, "qualified page resolves to its owner");
            qualified.Cancel();
            var direct = b.PickSignal().InitialTab(slot).Open();
            Equal(slot.Value + 6, ui.signalPicker.InitialType, "tab handle selects the same page");
            direct.Cancel();
            Reject<ArgumentOutOfRangeException>(() => a.PickSignal().InitialTab(default(TabSlot)));
            var anchor = new GameObject("anchor");
            var position = new Vector2(12, -40);
            int calls = 0;
            int? selected = null;
            PickerHandle? next = null;
            var handle = a.PickSignal().Position(position).Anchor(anchor.transform).Draggable().InitialTab("shared")
                .Filter(id => id == 51042).OnSelected(id =>
                {
                    calls++;
                    selected = id;
                    next = b.PickSignal().InitialTab(TabSlot.Vanilla(2)).OnSelected(value => { calls++; selected = value; }).Open();
                }).Open();
            Equal(slot.Value + 6, ui.signalPicker.InitialType, "signal tab uses the caller's registered slot");
            True(PickerDrag.Root == ui.signalPicker.pickerTrans, "drag targets the signal popup");
            Equal(position, ui.signalPicker.pickerTrans.anchoredPosition, "explicit position wins over the anchor");
            True(PickerSessionRuntime.Tracker.Signal.Filter!(51042), "signal grid accepts matching encoded ID");
            False(PickerSessionRuntime.Tracker.Signal.Filter!(51043), "signal grid rejects a different ID");
            var busy = 0;
            var refused = b.PickSignal().Filter(_ => false).OnSelected(value => { busy++; selected = value; }).Open();
            refused.Cancel();
            Equal(1, busy, "busy rejection retires the second handle once");
            Equal<int?>(null, selected, "busy caller receives cancellation");
            True(handle.IsPending && !refused.IsPending && PickerDrag.Root == ui.signalPicker.pickerTrans,
                "rejected request cannot steal the first session");
            ui.signalPicker.Select(51042);
            True(PickerDrag.Root == null, "completion detaches signal dragging");
            Equal<int?>(51042, selected, "encoded signal ID survives the callback");
            True(!handle.IsPending && next?.IsPending == true && !ui.signalPicker.active, "reentrant open waits until update");
            PickerSessionRuntime.Tick();
            handle.Cancel();
            True(ui.signalPicker.active && ui.signalPicker.InitialType == 3, "stale handle leaves the new vanilla page active");
            UISignalPicker.Close();
            Equal<int?>(null, selected, "vanilla zero becomes null");
            Equal(2, calls, "one result per open");
            a.PickSignal().Filter(_ => false).OnSelected(id => { calls++; selected = id; }).Open();
            ui.signalPicker.Select(51042);
            Equal<int?>(null, selected, "final result respects the filter");
            a.PickSignal().Anchor(anchor.transform).OnSelected(id => { if (id == null) calls++; }).Open();
            anchor.SetActive(false);
            PickerSessionRuntime.Tick();
            False(ui.signalPicker.active, "inactive anchor closes signal picker");
            Equal(4, calls, "filter rejection and anchor loss each return once");

            a.PickItem().ShowLocked().Open();
            b.PickRecipe().ShowLocked().ShowLocked(false).OnSelected(recipe => { if (recipe == null) calls++; }).Open();
            True(UIItemPicker.showAll && !PickerSessionRuntime.Tracker.Recipe.ShowLocked, "lock visibility is scoped per picker");
            UIRecipePicker.Close();
            True(UIItemPicker.showAll && PickerSessionRuntime.Tracker.Item.Active, "recipe teardown preserves the other mod's item picker");
            Equal(5, calls, "recipe cancellation without a vanilla callback returns null once");
            UIItemPicker.Close();
            False(UIItemPicker.showAll || PickerSessionRuntime.Tracker.AnyActive, "closing releases filters and flags");
            PickerHandle? queued = null;
            int cancelled = 0;
            a.PickSignal().OnSelected(_ => queued = b.PickSignal().Draggable()
                .OnSelected(value => { if (value == null) cancelled++; }).Open()).Open();
            ui.signalPicker.Select(51042);
            True(queued?.IsPending == true && !ui.signalPicker.active, "second mod waits for the next frame");
            queued!.Cancel();
            queued.Cancel();
            PickerSessionRuntime.Tick();
            Equal(1, cancelled, "cancelling a deferred request completes it once");
            False(ui.signalPicker.active || PickerSessionRuntime.Tracker.AnyActive || PickerDrag.Root != null,
                "cancelled request cannot reopen or attach dragging on update");
            ui.signalPicker.inited = false;
            var unavailable = a.PickSignal().OnSelected(id => { if (id == null) calls++; }).Open();
            False(unavailable.IsPending, "uninitialized picker retires the call");
            Equal(6, calls, "uninitialized signal picker returns one null");
            Expect<ArgumentOutOfRangeException>(() => a.PickItem().Position(new Vector2(float.NaN, 0)), "nonfinite popup position");
        }
        finally
        {
            PickerSessionRuntime.Reset();
            UIRoot.instance = previous;
        }
    }

    private static void PickerLifetimeTests()
    {
        DropdownOutsideScrollView();
        var canvas = new GameObject("canvas", typeof(Canvas));
        var layer = new GameObject("In Game");
        layer.transform.SetParent(canvas.transform);
        var window = new GameObject("window", typeof(UiWindow));
        window.transform.SetParent(layer.transform);
        var button = new GameObject("anchor");
        button.transform.SetParent(window.transform);
        True(PickerSessionTracker.ResolveOwnerRoot(button.transform) == window.transform, "nearest window owns the popup");
        button.transform.SetParent(layer.transform);
        True(PickerSessionTracker.ResolveOwnerRoot(button.transform) == layer.transform, "vanilla fallback keeps the canvas child");
        var tracker = new PickerSessionTracker();
        var owner = new object();
        var anchor = new object();

        var item = tracker.For(PickerKind.Item);
        var recipe = new PickerHandle();
        tracker.Recipe.Begin(PickerKind.Recipe, owner, anchor, "tab.recipes", 4, recipe);
        True(tracker.For(PickerKind.Recipe).Active && !tracker.For(PickerKind.Signal).Active, "recipe leaves signal picker free");
        Equal(PickerSessionEnd.None, item.Begin(PickerKind.Item, owner, anchor, "tab.items", 3), "item and recipe coexist");
        True(tracker.AnyActive && item.Active, "both requests are live");
        Equal(3, item.InitialPage, "initial item page");
        Equal("tab.items", item.TabId, "item tab identity");
        Equal(PickerSessionEnd.None, item.Observe(true, true), "live caller keeps the picker");
        Equal(PickerSessionEnd.Selected, item.Complete(true), "selection ends the item request");
        Equal(PickerSessionEnd.None, item.Complete(false), "late close cannot replace selection");
        False(item.Active || item.Owner != null || item.Anchor != null || item.TabId != null, "selection releases all ownership");

        foreach (var (finish, expected) in new (Func<PickerSessionEnd>, PickerSessionEnd)[]
        {
            (() => item.Complete(false), PickerSessionEnd.Closed),
            (() => item.Observe(false, true), PickerSessionEnd.OwnerClosed),
            (() => item.Observe(true, false), PickerSessionEnd.TabSwitched)
        })
        {
            Equal(PickerSessionEnd.None, item.Begin(PickerKind.Item, owner, anchor, null, 1), "reopen after cleanup");
            var result = finish();
            Equal(expected, result, "distinguish dismissal, owner loss and page loss");
            False(item.Active, "completed item session is retired");
            Equal(PickerSessionEnd.None, item.Observe(false, false), "late owner cleanup does nothing");
            True(recipe.IsPending && tracker.Recipe.Active, "item cancellation cannot retire the parallel recipe");
        }
        item.Begin(PickerKind.Item, owner, null, null, 0);
        Equal(PickerSessionEnd.None, item.Observe(true, false), "anchorless request survives page loss");
        Equal(PickerSessionEnd.Closed, item.Complete(false), "anchorless request still closes normally");
        var replaced = new PickerHandle();
        var latest = new PickerHandle();
        item.Begin(PickerKind.Item, owner, anchor, null, 0, replaced);
        Equal(PickerSessionEnd.Superseded, item.Begin(PickerKind.Item, owner, anchor, null, 2, latest), "replacement supersedes the old handle");
        True(!replaced.IsPending && latest.IsPending && item.InitialPage == 2, "replacement alone owns the new page");
        tracker.Reset();
        tracker.Reset();
        False(tracker.AnyActive || latest.IsPending || recipe.IsPending, "UI teardown retires all outstanding handles");


        Equal(0, OverlayPortalPlan.ClampSiblingIndex(-1, 4), "negative sibling clamps to zero");
        Equal(3, OverlayPortalPlan.ClampSiblingIndex(9, 4), "stale sibling clamps to last child");
        Equal(2, OverlayPortalPlan.ClampSiblingIndex(2, 4), "valid sibling kept");
        Equal(0, OverlayPortalPlan.ClampSiblingIndex(2, 0), "empty parent clamps to zero");
        True(OverlayPortalPlan.ShouldRaiseTooltip(1, 3), "lower sibling tooltip raised");
        True(!OverlayPortalPlan.ShouldRaiseTooltip(2, 3), "topmost tooltip stays");
        True(!OverlayPortalPlan.ShouldRaiseTooltip(0, 0), "empty parent skips tooltip raise");
    }
}
