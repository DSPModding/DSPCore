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
        box.m_DropDownList = list;
        box.isDroppedDown = true;
        OverlayPortalRuntime.OnComboBoxStateChanged(box);
        True(list.parent != control.transform && list.parent?.parent == canvas.transform, "dropdown escapes sibling panels without a scroll view");
        box.isDroppedDown = false;
        OverlayPortalRuntime.OnComboBoxStateChanged(box);
        True(list.parent == control.transform, "closing restores the control parent");
        Equal(90f, list.sizeDelta.x, "restores original dropdown width");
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
            var slot = a.AddTab("shared", "A", "");
            b.AddTab("shared", "B", "");
            False(Tabs.TryGetSlot("shared", out _), "shared short ID is ambiguous");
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
                    next = b.PickSignal().InitialTab(2).OnSelected(value => { calls++; selected = value; }).OpenCancelable();
                }).OpenCancelable();
            Equal(slot.Value + 6, ui.signalPicker.InitialType, "signal tab uses the caller's registered slot");
            True(PickerDrag.Root == ui.signalPicker.pickerTrans, "drag targets the signal popup");
            Equal(position, ui.signalPicker.pickerTrans.anchoredPosition, "explicit position wins over the anchor");
            True(PickerSessionRuntime.Tracker.Signal.Filter!(51042), "signal grid accepts matching encoded ID");
            False(PickerSessionRuntime.Tracker.Signal.Filter!(51043), "signal grid rejects a different ID");
            var busy = 0;
            b.PickSignal().OnSelected(value => { if (value == null) busy++; }).Open();
            Equal(1, busy, "a busy picker reports one null to the second caller");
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
            Equal(5, calls, "recipe cancellation without a vanilla callback returns null once");
            UIItemPicker.Close();
            False(UIItemPicker.showAll || PickerSessionRuntime.Tracker.AnyActive, "closing releases filters and flags");
            ui.signalPicker.inited = false;
            var unavailable = a.PickSignal().OnSelected(id => { if (id == null) calls++; }).OpenCancelable();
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

        Equal(PickerSessionEnd.None, tracker.Item.Begin(PickerKind.Item, owner, anchor, "tab.items", 3), "begin item session");
        True(tracker.Item.Active, "item session active");
        True(tracker.AnyActive, "tracker reports active session");
        Equal(3, tracker.Item.InitialPage, "initial page stored");
        Equal("tab.items", tracker.Item.TabId, "tab id stored");
        Equal(PickerSessionEnd.None, tracker.Item.Observe(true, true), "live owner and page keep session");
        True(tracker.Item.Active, "session survives live observe");
        Equal(PickerSessionEnd.Selected, tracker.Item.Complete(true), "complete selected session");
        True(!tracker.Item.Active, "completed session cleared");
        Equal(PickerSessionEnd.None, tracker.Item.Complete(false), "complete twice is ignored");

        Equal(PickerSessionEnd.None, tracker.Item.Begin(PickerKind.Item, owner, anchor, null, 0), "begin cancelled session");
        Equal(PickerSessionEnd.Closed, tracker.Item.Complete(false), "closed session reason");
        True(!tracker.Item.Active, "closed session cleared");

        Equal(PickerSessionEnd.None, tracker.Item.Begin(PickerKind.Item, owner, anchor, null, 1), "begin owned session");
        Equal(PickerSessionEnd.OwnerClosed, tracker.Item.Observe(false, true), "owner window close destroys session");
        True(!tracker.Item.Active, "owner closed clears session");
        Equal(PickerSessionEnd.None, tracker.Item.Observe(false, true), "owner closed observe is idempotent");

        Equal(PickerSessionEnd.None, tracker.Item.Begin(PickerKind.Item, owner, anchor, null, 1), "begin tabbed session");
        Equal(PickerSessionEnd.TabSwitched, tracker.Item.Observe(true, false), "tab switch cancels session");
        True(!tracker.Item.Active, "tab switch clears session");

        Equal(PickerSessionEnd.None, tracker.Item.Begin(PickerKind.Item, owner, null, null, 0), "begin anchorless session");
        Equal(PickerSessionEnd.None, tracker.Item.Observe(true, false), "anchorless session ignores page state");
        Equal(PickerSessionEnd.Closed, tracker.Item.Complete(false), "anchorless session closes");

        Equal(PickerSessionEnd.None, tracker.Item.Begin(PickerKind.Item, owner, anchor, null, 0), "begin first session");
        Equal(PickerSessionEnd.Superseded, tracker.Item.Begin(PickerKind.Item, owner, anchor, null, 2), "second open supersedes first");
        Equal(2, tracker.Item.InitialPage, "superseded session keeps new page");

        Equal(PickerSessionEnd.None, tracker.Recipe.Begin(PickerKind.Recipe, owner, anchor, "tab.recipes", 4), "begin recipe session");
        True(tracker.For(PickerKind.Recipe).Active, "recipe slot selected by kind");
        True(tracker.For(PickerKind.Signal).Active == false, "signal slot stays idle");
        tracker.Reset();
        True(!tracker.AnyActive, "reset clears all slots");

        var snapshot = new DropdownRectSnapshot(3, 0f, 0.5f, 1f, 1f, 0.5f, 0.5f, 12f, -8f, 240f, 32f, 0f, -16f, 240f, 16f, 1f, 1f, 1f);
        Equal(3, snapshot.SiblingIndex, "snapshot keeps sibling index");
        Equal(240f, snapshot.SizeX, "snapshot keeps width");
        Equal(-16f, snapshot.OffsetMinY, "snapshot keeps offset min");
        Equal(1f, snapshot.ScaleZ, "snapshot keeps scale");

        Equal(0, OverlayPortalPlan.ClampSiblingIndex(-1, 4), "negative sibling clamps to zero");
        Equal(3, OverlayPortalPlan.ClampSiblingIndex(9, 4), "stale sibling clamps to last child");
        Equal(2, OverlayPortalPlan.ClampSiblingIndex(2, 4), "valid sibling kept");
        Equal(0, OverlayPortalPlan.ClampSiblingIndex(2, 0), "empty parent clamps to zero");
        True(OverlayPortalPlan.ShouldRaiseTooltip(1, 3), "lower sibling tooltip raised");
        True(!OverlayPortalPlan.ShouldRaiseTooltip(2, 3), "topmost tooltip stays");
        True(!OverlayPortalPlan.ShouldRaiseTooltip(0, 0), "empty parent skips tooltip raise");
    }
}
