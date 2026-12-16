using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void PickerLifetimeTests()
    {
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
