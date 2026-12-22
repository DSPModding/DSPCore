using System;
using System.Collections.Generic;
using System.Reflection;
using DSPCore;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ControlsBoundaryTests()
    {
        SideSliderContractAndReentry();
        SliderHandleBounds();
        ProgressBarRejectsNonFinite();
        ComboBoxNullAndShrink();
        ComboOptionBindings();
        ButtonNullLabelMetrics();
        ImageButtonGroupNullAndMembership();
        GridLayoutTrackAndPlacementBounds();
        PagedListWidgetSelectionAndValidation();
        ReentrantVersionedBinding();
    }

    private static UiSideSlider CreateTestSideSlider()
    {
        var ui = new UiSideSlider
        {
            Slider = new Slider(),
            LabelText = new Text(),
            LabelFormat = "G"
        };
        ui.Slider.minValue = 0f;
        ui.Slider.maxValue = 10f;
        ui.Slider.onValueChanged.AddListener(PrivateHandler<float>(ui, "SliderChanged"));
        ui.Value = 0f;
        return ui;
    }

    private static void SideSliderContractAndReentry()
    {
        var ui = CreateTestSideSlider();
        Equal("0", ui.LabelText.text, "side slider initial label");
        UiSlider slider = ui;
        slider.WithFontSize(18);
        Equal(18, ui.LabelText.fontSize, "the shared slider API styles the side label");
        int events = 0;
        ui.OnValueChanged += _ => events++;

        ui.Value = 4f;
        Equal(0, events, "side slider programmatic Value is silent");
        Equal("4", ui.LabelText.text, "side slider programmatic Value updates label");
        ui.Slider.value = 6f;
        Equal(1, events, "side slider user change raises callback");
        Equal("6", ui.LabelText.text, "side slider user change updates label");

        ui.WithMinMaxValue(100f, 200f);
        Equal(100f, ui.Value, "side slider crossing range clamps value");
        Equal(1, events, "side slider range clamp is silent");
        ThrowsUi<ArgumentOutOfRangeException>(() => ui.WithMinMaxValue(8f, 2f), "side slider reversed range rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => ui.WithMinMaxValue(float.NaN, 10f), "side slider NaN min rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => ui.Value = float.NaN, "side slider NaN value rejected");
        var uninitialized = new UiSideSlider();
        ThrowsUi<InvalidOperationException>(() => uninitialized.WithMinMaxValue(0f, 1f), "side slider requires initialized slider");

        ui.WithLabelFormat("F1");
        Equal("100.0", ui.LabelText.text, "side slider format updates label");
        ThrowsUi<FormatException>(() => ui.WithLabelFormat("Q"), "side slider invalid format rejected");
        Equal("F1", ui.LabelFormat, "side slider invalid format keeps old format");
        Equal("100.0", ui.LabelText.text, "side slider invalid format keeps label");

        var reentrant = CreateTestSideSlider();
        int calls = 0;
        bool nested = false;
        reentrant.OnValueChanged += _ =>
        {
            calls++;
            if (!nested)
            {
                nested = true;
                reentrant.Value = 7f;
            }
        };
        reentrant.Slider.value = 4f;
        Equal(1, calls, "programmatic write inside side slider callback does not reenter");
        Equal(7f, reentrant.Value, "side slider callback write applies");
        Equal("7", reentrant.LabelText.text, "side slider callback write updates label");

        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.Slider(new RectTransform(), 0f, 0f, 1f, 0f, 5f, width: -1f, sideLabelWidth: 0f),
            "negative side slider width rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.Slider(new RectTransform(), 0f, 0f, 1f, 0f, 5f, sideLabelWidth: float.NaN),
            "NaN side slider text width rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.Slider(new RectTransform(), 0f, 0f, 5f, 10f, 0f, sideLabelWidth: 0f),
            "reversed side slider range rejected before creation");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.Slider(new RectTransform(), 0f, 0f, float.NaN, 0f, 10f, sideLabelWidth: 0f),
            "NaN side slider value rejected before creation");
    }

    private static void SliderHandleBounds()
    {
        var ui = CreateTestSlider();
        ui.Slider.handleRect = new RectTransform { sizeDelta = new Vector2(20f, 10f) };
        ui.HandleSlideArea = new RectTransform
        {
            offsetMin = new Vector2(0f, 0f),
            offsetMax = new Vector2(10f, 0f)
        };

        ThrowsUi<ArgumentOutOfRangeException>(() => ui.WithSmallerHandle(-1f), "negative handle reduction rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => ui.WithSmallerHandle(float.NaN), "NaN handle reduction rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => ui.WithSmallerHandle(1f, -1f), "negative vertical handle reduction rejected");
        Equal(20f, ui.Slider.handleRect.sizeDelta.x, "rejected handle reduction keeps width");
        Equal(10f, ui.Slider.handleRect.sizeDelta.y, "rejected handle reduction keeps height");
        Equal(0f, ui.HandleSlideArea.offsetMin.x, "rejected handle reduction keeps area min");

        ui.WithSmallerHandle(50f, 50f);
        Equal(0f, ui.Slider.handleRect.sizeDelta.x, "handle reduction clamps width at zero");
        Equal(0f, ui.Slider.handleRect.sizeDelta.y, "handle reduction clamps height at zero");
        Equal(-10f, ui.HandleSlideArea.offsetMin.x, "handle reduction expands slide area min by half shrink");
        Equal(20f, ui.HandleSlideArea.offsetMax.x, "handle reduction expands slide area max by half shrink");
        ui.WithSmallerHandle(8f, 2f);
        Equal(-10f, ui.HandleSlideArea.offsetMin.x, "repeated styling cannot expand the hit area past a collapsed handle");
        Equal(20f, ui.HandleSlideArea.offsetMax.x, "collapsed handle keeps the right edge fixed");

        var withoutHandle = CreateTestSlider();
        withoutHandle.Slider.handleRect = null!;
        withoutHandle.WithSmallerHandle(5f);
        True(withoutHandle.Slider.handleRect == null, "missing handle rect is not recreated");
    }

    private static void ProgressBarRejectsNonFinite()
    {
        var bar = Ui.ProgressBar(new RectTransform(), 0f, 0f, 120f, 6f, objectName: "test-progress");
        bar.Progress = 0.5f;
        Equal(0.5f, bar.Progress, "finite progress is applied");
        float before = bar.FillImage.rectTransform.anchorMax.x;
        ThrowsUi<ArgumentOutOfRangeException>(() => bar.Progress = float.NaN, "NaN progress rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => bar.Progress = float.PositiveInfinity, "infinite progress rejected");
        Equal(before, bar.FillImage.rectTransform.anchorMax.x, "rejected progress leaves anchorMax untouched");
        Equal(0.5f, bar.Progress, "invalid samples leave the reported value consistent with the fill");
        bar.Progress = 2f;
        Equal(1f, bar.Progress, "progress clamps above one");
        Equal(1f, bar.FillImage.rectTransform.anchorMax.x, "overflow paints a full bar");
        bar.Progress = -1f;
        Equal(0f, bar.Progress, "progress clamps below zero");
        Equal(0f, bar.FillImage.rectTransform.anchorMax.x, "underflow clears the old fill");
    }

    private static UIComboBox ReadRawCombo(UiComboBox control) => control.GetComponent<UIComboBox>()!;

    private static void ComboBoxNullAndShrink()
    {
        var combo = Ui.ComboBox(new RectTransform(), 0f, 0f);
        var corner = Ui.ComboBox(new RectTransform(), 0f, 0f, corner: true);
        int selections = 0;
        combo.OnSelChanged += _ => selections++;
        corner.OnSelChanged += _ => selections++;
        void ReplaceChoices(UIComboBox raw, Action<string[]> replace, Action<int> select, Func<IReadOnlyList<string>> labels)
        {
            replace(new[] { "a", "b", "c" });
            select(2);
            Equal(2, raw.itemIndex, "last original choice selected");
            Equal("c", labels()[2], "display order matches the supplied keys");
            replace(new[] { "x", "y" });
            Equal(1, raw.itemIndex, "shrink clamps to the last remaining choice");
            Equal("y", labels()[raw.itemIndex], "selected label comes from the replacement");
            replace(new[] { "x" });
            Equal(0, raw.itemIndex, "single remaining choice");
            Equal(1, raw.DropDownCount, "dropdown height follows the remaining choices");
            replace(null!);
            Equal(0, labels().Count, "null clears all choices");
            Equal(0, raw.itemIndex, "empty dropdown resets its index");
            replace(new[] { "new", "another" });
            Equal("new", labels()[raw.itemIndex], "refill cannot resurrect an old selection");
        }
        ReplaceChoices(ReadRawCombo(combo), items => combo.WithItems(items), i => combo.WithIndex(i), () => combo.Items);
        ReplaceChoices(ReadRawCombo(corner), items => corner.WithItems(items), i => corner.WithIndex(i), () => corner.Items);
        string[] many = { "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        combo.WithItems(many);
        corner.WithItems(many);
        Equal(8, ReadRawCombo(combo).DropDownCount, "standard template limits the visible rows");
        Equal(9, ReadRawCombo(corner).DropDownCount, "corner template fits the supplied rows");
        Equal(0, selections, "synchronizing either dropdown never submits a user choice");
        combo.BindOption((OptionEntry<int>)null!);
        corner.BindOption((OptionEntry<int>)null!);
    }

    private static void ComboOptionBindings()
    {
        var first = DspCore.Bind("ui.combo.first", ModKind.Standard).OptionsSection("Display");
        var second = DspCore.Bind("ui.combo.second", ModKind.Standard).OptionsSection("Display");
        var choices = new[] { new OptionChoice("a", "First"), new OptionChoice("b", "Second") };
        var mode = first.BindChoice("Mode", "a", choices, "Mode");
        var other = second.BindChoice("Mode", "a", choices, "Mode");
        var combo = Ui.ComboBox(new RectTransform(), 0f, 0f);
        var corner = Ui.ComboBox(new RectTransform(), 0f, 0f, corner: true);
        var raw = ReadRawCombo(combo);
        var rawCorner = ReadRawCombo(corner);
        var changes = new List<string>();
        int selections = 0;
        combo.BindOption(mode, changes.Add);
        corner.BindOption(mode);
        corner.OnSelChanged += _ => selections++;
        Equal("Second", rawCorner.Items[1], "corner dropdown uses the display name");
        rawCorner.itemIndex = 1;
        rawCorner.onItemIndexChange.Invoke();
        Equal("b", mode.Value, "corner dropdown writes the raw value");
        Equal("a", other.Value, "same key in a different mod stays isolated");
        Equal(1, raw.itemIndex, "the other control follows the shared option");
        Equal(1, changes.Count, "binding fires only for actual changes");
        Equal("b", changes[0], "option callback receives the raw value");
        var index = first.BindInt("Index", 0, "Index");
        corner.BindOption(index);
        rawCorner.itemIndex = 1;
        rawCorner.onItemIndexChange.Invoke();
        Equal(1, index.Value, "integer binding writes an index");
        var entry = first.BindEnum("Enum", TestMode.Second, "Enum");
        corner.BindOption(entry);
        Equal(1, rawCorner.itemIndex, "enum value maps to a zero-based index");
        rawCorner.itemIndex = 0;
        rawCorner.onItemIndexChange.Invoke();
        Equal(TestMode.First, entry.Value, "enum binding writes the enum value");
        Equal(1, index.Value, "rebinding removes the previous integer listener");
        Equal(3, selections, "only user selection raises dropdown events");
        combo.BindOption(other, changes.Add);
        Equal(0, raw.itemIndex, "rebinding reads owner B's current value");
        mode.Value = "a";
        mode.Value = "b";
        Equal(0, raw.itemIndex, "A cannot move B's dropdown after rebinding");
        Equal(1, changes.Count, "A cannot invoke the detached callback");
        raw.itemIndex = 1;
        raw.onItemIndexChange.Invoke();
        Equal("b", other.Value, "user selection now commits to B");
        SequenceEqual(new[] { "b", "b" }, changes, "one notification per owner despite identical raw values");
        changes.Clear();
        combo.Unbind();
        other.Value = "a";
        Equal(1, raw.itemIndex, "unbound dropdown no longer follows B");
        Equal(0, changes.Count, "unbound B cannot notify");
        combo.BindOption(mode, changes.Add);
        mode.Value = "a";
        combo.Unbind();
        mode.Value = "b";
        Equal(1, changes.Count, "unbound string callback stays detached");
        combo.BindOption(mode, changes.Add);
        combo.BindOption((OptionEntry<string>)null!);
        mode.Value = "a";
        Equal(1, changes.Count, "null string binding also detaches the callback");
        typeof(UiComboBox).GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(corner, null);
        entry.Value = TestMode.Second;
        Equal(0, rawCorner.itemIndex, "destroy removes enum listener");

        var owner = new GameObject("window", typeof(RectTransform), typeof(UiWindow));
        var nested = new GameObject("content", typeof(RectTransform));
        nested.transform.SetParent(owner.transform, false);
        var bound = Ui.ComboBox((RectTransform)nested.transform, 0, 0, corner: true).BindOption(mode);
        mode.Value = "b";
        Equal(1, ReadRawCombo(bound).itemIndex, "nested corner control receives option edits");
        owner.GetComponent<UiWindow>()!._Free();
        mode.Value = "a";
        Equal(1, ReadRawCombo(bound).itemIndex, "window free releases the nested control subscription");
        ReadRawCombo(bound).onItemIndexChange.Invoke();
        Equal("a", mode.Value, "a released control cannot write into its former option");
    }

    private static void ButtonNullLabelMetrics()
    {
        var flat = new UiFlatButton
        {
            RectTrans = new RectTransform { sizeDelta = new Vector2(100f, 20f) }
        };
        Equal(100f, flat.Width, "flat button missing label keeps rect width");
        Equal(20f, flat.Height, "flat button missing label keeps rect height");
        flat.WithLabelText("label");
        flat.WithSize(80f, 18f);
        Equal(80f, flat.Width, "flat button size updates width");

        var check = new UiCheckButton
        {
            RectTrans = new RectTransform { sizeDelta = new Vector2(100f, 20f) }
        };
        check.WithSize(80f, 16f);
        Equal(80f, check.Width, "check button missing label keeps rect width");
        Equal(16f, check.Height, "check button missing label keeps rect height");
    }

    private static void ImageButtonGroupNullAndMembership()
    {
        var group = new UiImageButtonGroup();
        group.AddButton(null!);
        group.RemoveButton(null!);
        group.OnButtonSelected(null!);
        group.ToggleButton(null!);
        group.SelectButton(null!);
        Equal(0, group.GetSelectedButtons().Count, "null operations keep empty group clean");

        var first = new UiImageButton();
        var second = new UiImageButton();
        var outsider = new UiImageButton();
        group.AddButton(first);
        group.AddButton(second);
        group.AddButton(first);
        True(group.GetSelectedButton() == null, "duplicate add leaves group without initial selection");
        first.Selected = true;
        second.Selected = true;
        False(first.Selected, "single-selection group deselects previous button");
        True(second.Selected, "single-selection group keeps latest button selected");
        True(ReferenceEquals(second, group.GetSelectedButton()), "group reports selected button");
        Equal(1, group.GetSelectedButtons().Count, "single-selection group reports one selected button after duplicate add");

        group.ToggleButton(outsider);
        False(outsider.Selected, "toggle ignores non-member button");
        group.SelectButton(outsider);
        False(outsider.Selected, "select ignores non-member button");
        group.RemoveButton(second);
        True(second.Group == null, "removing member clears its group");

        var multi = new UiImageButtonGroup(false);
        var m1 = new UiImageButton();
        var m2 = new UiImageButton();
        multi.AddButton(m1);
        multi.AddButton(m2);
        multi.ToggleButton(m1);
        multi.ToggleButton(m2);
        Equal(2, multi.GetSelectedButtons().Count, "multi-selection group allows multiple selected buttons");
        multi.ClearSelection();
        Equal(0, multi.GetSelectedButtons().Count, "clear selection clears multi-selection group");
    }

    private static void GridLayoutTrackAndPlacementBounds()
    {
        ThrowsUi<ArgumentOutOfRangeException>(() => GridDsl.Fr(float.NaN), "NaN fr track rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => GridDsl.Px(float.PositiveInfinity), "infinite px track rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => GridDsl.Px(-5f), "negative track rejected");
        Equal(2f, GridDsl.Fr(2f).Value, "valid fr track keeps value");

        var parent = new GameObject("layout-parent", typeof(RectTransform)).GetComponent<RectTransform>()!;
        parent.sizeDelta = new Vector2(240f, 120f);
        int built = 0;
        var valid = GridDsl.Grid(
            rows: new[] { GridDsl.Px(60f), GridDsl.Fr(1f) },
            cols: new[] { GridDsl.Fr(1f), GridDsl.Px(80f) },
            rowGap: 4f,
            columnGap: 4f,
            children: new[]
            {
                GridDsl.Node((_, _) => built++).At(0, 0),
                GridDsl.Node((_, _) => built++).At(1, 1)
            });
        GridLayoutRuntime.BuildRoot(null!, parent, valid);
        Equal(2, built, "valid grid builds each child once");

        int callbacks = 0;
        RectTransform? content = null;
        var leaf = GridDsl.Node().Name("full").Span(1, 2).At(0, 0).Margin(2f).Padding(3f, 1f)
            .OnBuilt(rect => { content = rect; callbacks++; });
        var full = GridDsl.Grid(cols: new[] { GridDsl.Px(60), GridDsl.Fr(1) }, children: new[] { leaf })
            .OnBuilt(root => { True(ReferenceEquals(root, parent), "plain grid uses supplied root"); callbacks++; });
        GridDsl.BuildLayout(new UiWindow(), parent, full);
        Equal(2, callbacks, "grid and typed leaf callbacks each run once");
        Equal(230f, content!.sizeDelta.x, "span applies margin and padding once");
        Equal(114f, content.sizeDelta.y, "vertical margins and padding are independent");
        var missing = GridDsl.Grid(children: new[] { GridDsl.Node().Span(1, 1) });
        ThrowsUi<InvalidOperationException>(() => GridLayoutRuntime.BuildRoot(null!, parent, missing), "span requires a position");

        var zeroSpan = GridDsl.Grid(rows: new[] { GridDsl.Px(50f) }, cols: new[] { GridDsl.Px(50f) },
            children: new[] { GridDsl.Node((_, _) => built++).At(0, 0).Span(0, 1) });
        ThrowsUi<InvalidOperationException>(() => GridLayoutRuntime.BuildRoot(null!, parent, zeroSpan),
            "zero row span is rejected before indexing");

        var rowOverflow = GridDsl.Grid(rows: new[] { GridDsl.Px(50f) }, cols: new[] { GridDsl.Px(50f) },
            children: new[] { GridDsl.Node((_, _) => built++).At(1, 0) });
        ThrowsUi<InvalidOperationException>(() => GridLayoutRuntime.BuildRoot(null!, parent, rowOverflow),
            "row beyond track count is rejected");

        var colSpanOverflow = GridDsl.Grid(rows: new[] { GridDsl.Px(50f) }, cols: new[] { GridDsl.Px(50f) },
            children: new[] { GridDsl.Node((_, _) => built++).At(0, 0).Span(1, 2) });
        ThrowsUi<InvalidOperationException>(() => GridLayoutRuntime.BuildRoot(null!, parent, colSpanOverflow),
            "col span beyond track count is rejected");

        var invalidGaps = GridDsl.Grid(
            rows: new[] { GridDsl.Px(10f), GridDsl.Fr(1f) },
            cols: new[] { GridDsl.Px(10f) },
            rowGap: float.NaN,
            columnGap: -3f,
            children: new[] { GridDsl.Node((_, _) => built++).At(0, 0) });
        GridLayoutRuntime.BuildRoot(null!, parent, invalidGaps);
        Equal(3, built, "non-finite or negative gaps no longer corrupt layout construction");
    }

    private static void ReentrantVersionedBinding()
    {
        var items = new[] { new PagingItem { Key = "a", Version = 1 } };
        var rendered = new List<int>();
        UiPagedList<PagingItem>? list = null;
        list = Ui.PagedList(new RectTransform(), 0, 0, 300, 300,
            (PagingItem item) => item.Key, (_, item, _) =>
            {
                rendered.Add(item.Version);
                if (item.Version != 1) return;
                item.Version++;
                list!.Refresh(items);
            }, o => { o.ObjectName = "versioned"; o.PageSize = 2; o.EmptyText = "empty"; });
        list.VersionSelector = item => item.Version;
        list.Refresh(items);
        list.Refresh(items);
        SequenceEqual(new[] { 1, 2 }, rendered, "a reentrant update must render before the new version is cached");
    }

    private static void PagedListWidgetSelectionAndValidation()
    {
        var parent = new GameObject("paged-list-parent", typeof(RectTransform)).GetComponent<RectTransform>()!;
        parent.sizeDelta = new Vector2(320f, 300f);
        var list = Ui.PagedList(parent, 0f, 0f, 280f, 300f,
            (PagingItem item) => item.Key, (_, _, _) => { },
            o => { o.ObjectName = "test-list"; o.PageSize = 2; o.EmptyText = "empty"; });
        var seen = new List<string?>();
        var visible = new List<string>();
        list.SelectionChanged += key =>
        {
            seen.Add(key);
            visible.Add($"{list.SelectedKey}/{list.SelectedIndex}/{list.PageIndex}");
        };
        var items = new List<PagingItem>
        {
            new() { Key = "a" },
            new() { Key = "b" },
            new() { Key = "c" }
        };
        list.Refresh(items);
        Equal("a", list.SelectedKey, "initial paged list selects first key");
        Equal(1, seen.Count, "initial refresh raises selection callback");
        Equal("a", seen[0], "initial selection callback key");

        list.Refresh(items);
        Equal(1, seen.Count, "steady refresh does not re-raise selection");

        list.Select("c");
        Equal("c", list.SelectedKey, "cross-page select updates selected key");
        Equal(1, list.PageIndex, "cross-page select turns to target page");
        Equal(2, seen.Count, "cross-page select raises selection callback");

        list.SelectIndex(0);
        Equal("a", list.SelectedKey, "cross-page index selection updates key");
        Equal(0, list.PageIndex, "cross-page index selection turns back to target page");
        Equal(3, seen.Count, "cross-page index selection raises selection callback");

        list.Refresh(new List<PagingItem> { new() { Key = "b" } });
        Equal("b", list.SelectedKey, "removed selection falls back during widget refresh");
        Equal(4, seen.Count, "removed selection fallback raises selection callback");
        Equal("b", seen[3], "fallback selection callback key");

        list.Refresh(Array.Empty<PagingItem>());
        True(list.IsEmpty, "empty refresh marks list empty");
        Equal(null, list.SelectedKey, "empty refresh clears selected key");
        Equal(5, seen.Count, "becoming empty raises selection callback");
        Equal(null, seen[4], "becoming empty callback carries null key");

        list.Refresh(new List<PagingItem> { new() { Key = "z" } });
        Equal("z", list.SelectedKey, "empty-to-nonempty refresh selects first key");
        Equal(6, seen.Count, "empty-to-nonempty raises selection callback");
        Equal("z", seen[5], "empty-to-nonempty callback key");
        SequenceEqual(new[] { "a/0/0", "c/2/1", "a/0/0", "b/0/0", "/-1/0", "z/0/0" }, visible,
            "callbacks observe the committed key, row and page including removal and refill");

        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.PagedList(parent, 0f, 0f, float.NaN, 100f,
            (PagingItem item) => item.Key, (_, _, _) => { }), "paged list rejects NaN width");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.PagedList(parent, 0f, 0f, 100f, float.PositiveInfinity,
            (PagingItem item) => item.Key, (_, _, _) => { }), "paged list rejects non-finite height");
        ThrowsUi<ArgumentOutOfRangeException>(() => list.RefreshInterval = float.NaN, "paged list rejects NaN refresh interval");
        ThrowsUi<ArgumentOutOfRangeException>(() => list.RefreshInterval = float.NegativeInfinity,
            "paged list rejects infinite refresh interval");
    }
}
