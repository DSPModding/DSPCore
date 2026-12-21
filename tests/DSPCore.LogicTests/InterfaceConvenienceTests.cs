using System;
using BepInEx.Configuration;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void InterfaceConvenienceTests()
    {
        OptionRuntime.BindForTests();
        var file = new ConfigFile();
        var raw = file.Bind("Display", "Rows", 3, "cfg only");
        var mode = file.Bind("Display", "Mode", TestMode.First, "mode cfg");
        mode.Value = TestMode.Second;
        var section = DspCore.Bind("test.interface.a", ModKind.Standard).OptionsPage("Display", pageId: "display").Section("Display");
        var typed = section.BindExisting(mode);
        var rows = section.BindExisting(raw, new OptionUi { Tooltip = "UI only" });
        var other = DspCore.Bind("test.interface.b", ModKind.Standard).OptionsPage("Display", pageId: "display").Section("Display");
        var otherRows = other.BindInt("Rows", 9, "other");
        var otherMode = other.BindEnum("Mode", TestMode.First, "other");
        True(Options.TryGetOption("test.interface.a", "Display", "Mode", out var modeDescriptor), "enum descriptor");
        Equal(OptionValueKind.Enum, modeDescriptor.Kind, "existing enum uses a dropdown");
        True(OptionRuntime.ResolveTooltip(modeDescriptor) == null, "cfg description is private by default");
        Equal(TestMode.Second, typed.Value, "preexisting enum value survives binding");
        Equal(TestMode.First, otherMode.Value, "same key in another mod stays independent");
        typed.Value = TestMode.First;
        Equal(TestMode.First, mode.Value, "enum writes to the original entry");
        string writes = "";
        using var subscription = rows.OnChanged(value => writes += $"{value}/{raw.Value},");
        raw.Value = 5;
        Equal(5, rows.Value, "external integer changes are live");
        Equal(9, otherRows.Value, "other integer unchanged");
        rows.Value = 6;
        rows.Value = 6;
        otherRows.Value = 7;
        Equal("5/5,6/6,", writes, "external and option writes each publish the committed config once");
        Equal(6, raw.Value, "integer writes to the original entry");
        True(Options.TryGetOption("test.interface.a", "Display", "Rows", out var initial), "initial descriptor");
        Equal("UI only", OptionRuntime.ResolveTooltip(initial), "explicit tooltip");
        rows.Tooltip(null);
        True(Options.TryGetOption("test.interface.a", "Display", "Rows", out var descriptor), "scoped descriptor");
        True(OptionRuntime.ResolveTooltip(descriptor) == null, "clearing the tooltip never reveals cfg text");
        Equal("cfg only", raw.Description.Description, "UI edits leave cfg untouched");

        var slot = new PickerSessionState();
        string actions = "";
        var first = new PickerHandle();
        var second = new PickerHandle();
        slot.Begin(PickerKind.Item, new object(), new object(), "old", 2, first, showLocked: true, filter: _ => false);
        first.OnCancel = () => actions += "stale,";
        first.OnRelease = () => actions += "retire,";
        slot.Begin(PickerKind.Item, null, null, "local", 4, second);
        first.Cancel();
        Equal("retire,", actions, "replacement retires the old handle without closing the new popup");
        True(second.IsPending && slot.Handle == second && slot.InitialPage == 4, "replacement owns its initial tab");
        False(slot.ShowLocked || slot.Filter != null || slot.Owner != null || slot.Anchor != null, "replacement inherits no visibility or lifetime constraints");
        second.OnCancel = () =>
        {
            actions += second.IsPending ? "pending," : "closed,";
            second.Cancel();
            slot.Clear();
        };
        second.Cancel();
        second.Cancel();
        Equal("retire,closed,", actions, "handle is retired before a reentrant cancellation");
        False(slot.Active, "cancellation clears the slot");
        var ownerLost = new PickerHandle();
        var replacement = new PickerHandle();
        slot.Begin(PickerKind.Recipe, new object(), null, null, 1, ownerLost);
        ownerLost.OnCancel = () =>
        {
            slot.Clear();
            slot.Begin(PickerKind.Recipe, null, null, null, 2, replacement);
        };
        Equal(PickerSessionEnd.OwnerClosed, slot.Observe(false, true), "lost owner cancels the recipe");
        ownerLost.Cancel();
        True(slot.Handle == replacement && replacement.IsPending, "owner cleanup preserves a reentrant open");
        slot.Complete(true);
        False(replacement.IsPending, "selection retires the handle");
        replacement.Cancel();
        False(slot.Active, "late cancellation after selection cannot reopen the session");

        var pager = Ui.Pager(new RectTransform(), 0, 0, 400);
        pager.PageFormat = "{0} of {1}";
        Equal("0 of 0", pager.PageLabel, "custom empty label");
        pager.SetCount(pager.State.PageSize + 1);
        string turns = "";
        pager.PageChanged += page => turns += page.PageLabel + ",";
        pager.Next();
        pager.Next();
        pager.Step(0);
        Equal("2 of 2,", turns, "only actual navigation notifies with the refreshed label");
        Equal("2 of 2", pager.PageLabel, "page turn refreshes custom format");
        pager.PageFormat = "{2}";
        Equal("2 / 2", pager.PageLabel, "invalid format falls back on the same page");
        pager.PageFormat = "[{0}]";
        pager.SetCount(1);
        Equal("[1]", pager.PageLabel, "shrink clamps and reformats");

        UiCardBrowser<int> Browser(float header, float footer) => Ui.CardBrowser<int>(new RectTransform(),
            0, 0, 800, 500, i => i.ToString(), (_, _, _) => { }, (_, _) => { }, options =>
            {
                options.ObjectName = "slots";
                options.HeaderHeight = header;
                options.FooterHeight = footer;
            });
        ThrowsUi<ArgumentOutOfRangeException>(() => Browser(float.NaN, 0), "non-finite header");
        ThrowsUi<ArgumentOutOfRangeException>(() => Browser(200, 300), "slots consume all height");
        var browser = Browser(40, 30);
        var header = browser.Header;
        var footer = browser.Footer;
        Equal(40f, UiPageLayout.LastCardTop, "detail starts below header");
        Equal(430f, browser.List.Root.sizeDelta.y, "list excludes both slots");
        Equal(430f, UiPageLayout.LastCardHeight, "detail excludes both slots");
        Equal(800f, header!.sizeDelta.x, "header spans browser");
        Equal(30f, footer!.sizeDelta.y, "footer reserves requested height");
        browser.Refresh(new[] { 1, 2 });
        browser.SelectIndex(1);
        Equal("2", browser.SelectedKey, "selection drives the detail pane");
        browser.Refresh(Array.Empty<int>());
        Equal(-1, browser.SelectedIndex, "empty browser releases selection");
        browser.Refresh(new[] { 3, 2 });
        Equal("3", browser.SelectedKey, "refill starts a new selection even if the old key returns");
        True(ReferenceEquals(header, browser.Header) && ReferenceEquals(footer, browser.Footer), "slots survive empty refresh");
        var plain = Browser(0, 0);
        True(plain.Header == null && plain.Footer == null, "zero heights add no nodes");
    }
}
