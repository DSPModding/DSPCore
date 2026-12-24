using System;
using System.Collections.Generic;
using System.Threading;
using DSPCore;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class TestUiCheckBox : UiCheckBox
    {
        public void DestroyNow() => OnDestroy();
    }

    private sealed class TestUiCheckButton : UiCheckButton
    {
        public void DestroyNow() => OnDestroy();
    }

    private sealed class CardItem
    {
        public string Key = string.Empty;
        public int Version;
        public string Title = string.Empty;
        public string Body = string.Empty;
    }

    private static void UiControlsReentryTests()
    {
        SliderContractAndReentry();
        ProgressRejectsInvalidValuesBeforeRendering();
        InputFieldCommitsAndReleasesOption();
        CornerSelectionRefreshesLabel();
        CheckBoxBindingAndReentry();
        CheckButtonBindingAndReentry();
        CardBrowserGeometryAndValidation();
        CardBrowserEmptyTextRemeasure();
        CardBrowserInvalidateAndVersionKeepScroll();
        CardBrowserDetailFailureRetries();
        CardBrowserDetailCallbacks();
        CardBrowserReentrantDetailSelection();
    }

    private static Action<T> PrivateHandler<T>(object control, string name)
    {
        var type = control.GetType();
        while (type != null)
        {
            var method = type.GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (method != null) return method.CreateDelegate<Action<T>>(control);
            type = type.BaseType;
        }
        throw new MissingMethodException(name);
    }

    private static void ClickToggle(object control) => PrivateHandler<int>(control, "OnClick")(0);

    private static UiSlider CreateTestSlider()
    {
        var ui = new UiSlider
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

    private static void SliderContractAndReentry()
    {
        var ui = CreateTestSlider();
        Equal("0", ui.LabelText.text, "initial slider label");
        int events = 0;
        float reportedValue = -1f;
        ui.OnValueChanged += value => { reportedValue = value; events++; };

        ui.Value = 4f;
        Equal(0, events, "programmatic Value is silent");
        Equal("4", ui.LabelText.text, "programmatic Value updates label");
        ui.Slider.value = 6f;
        Equal(1, events, "user slider change raises callback");
        Equal(6f, reportedValue, "drag event carries current value");
        Equal("6", ui.LabelText.text, "user slider change updates label");

        ui.Value = 5f;
        ui.WithMinMaxValue(100f, 200f);
        Equal(100f, ui.Value, "crossing range clamps value");
        Equal("100", ui.LabelText.text, "crossing range updates label");
        Equal(1, events, "range clamp is silent");
        ui.WithMinMaxValue(-200f, -100f);
        Equal(-100f, ui.Value, "negative crossing range clamps value");
        Equal("-100", ui.LabelText.text, "negative range updates label");
        Equal(1, events, "negative range clamp is silent");

        var fresh = CreateTestSlider();
        fresh.Value = 50f;
        Equal(10f, fresh.Value, "value before range clamps to max");
        Equal("10", fresh.LabelText.text, "value before range label");

        var guarded = CreateTestSlider();
        guarded.Value = 5f;
        int guardedEvents = 0;
        guarded.OnValueChanged += _ => guardedEvents++;
        ThrowsUi<ArgumentOutOfRangeException>(() => guarded.WithMinMaxValue(8f, 2f), "reversed range rejected");
        Equal(0f, guarded.Slider.minValue, "reversed range keeps min");
        Equal(10f, guarded.Slider.maxValue, "reversed range keeps max");
        Equal(5f, guarded.Value, "reversed range keeps value");
        Equal("5", guarded.LabelText.text, "reversed range keeps label");
        ThrowsUi<ArgumentOutOfRangeException>(() => guarded.WithMinMaxValue(float.NaN, 10f), "NaN min rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => guarded.WithMinMaxValue(0f, float.PositiveInfinity), "infinite max rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => guarded.Value = float.NaN, "NaN value rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => guarded.Value = float.NegativeInfinity, "infinite value rejected");
        Equal(5f, guarded.Value, "invalid value keeps current");
        Equal("5", guarded.LabelText.text, "invalid value keeps label");
        Equal(0, guardedEvents, "rejected inputs do not raise callbacks");

        guarded.WithLabelFormat("F1");
        Equal("5.0", guarded.LabelText.text, "format updates label");
        ThrowsUi<FormatException>(() => guarded.WithLabelFormat("Q"), "invalid format rejected");
        Equal("F1", guarded.LabelFormat, "invalid format keeps old format");
        Equal("5.0", guarded.LabelText.text, "invalid format keeps label");
        guarded.Value = 6f;
        Equal("6.0", guarded.LabelText.text, "old format remains usable");
        guarded.WithLabelFormat(null!);
        Equal("G", guarded.LabelFormat, "null format falls back to G");
        Equal("6", guarded.LabelText.text, "null format updates label");

        var reentrant = CreateTestSlider();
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
        Equal(1, calls, "programmatic write inside callback does not reenter SliderChanged");
        Equal(7f, reentrant.Value, "callback write applies");
        Equal("7", reentrant.LabelText.text, "callback write updates label");

        var threaded = CreateTestSlider();
        bool workerCompleted = false;
        threaded.OnValueChanged += _ =>
        {
            var worker = new Thread(() =>
            {
                threaded.WithEnable(false);
            }) { IsBackground = true };
            worker.Start();
            workerCompleted = worker.Join(2000);
        };
        threaded.Slider.value = 5f;
        True(workerCompleted, "OnValueChanged must run outside the instance lock");
        False(threaded.Slider.interactable, "worker can update slider state");
    }

    private static void ProgressRejectsInvalidValuesBeforeRendering()
    {
        var bar = Ui.ProgressBar(new RectTransform(), 4f, 8f, 150f, 12f, objectName: "ratio");
        bar.Progress = 0.4f;
        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            ThrowsUi<ArgumentOutOfRangeException>(() => bar.Progress = invalid, "nonfinite progress rejected");
            Equal(0.4f, bar.FillImage.rectTransform.anchorMax.x, "failed update keeps the rendered fill");
            ThrowsUi<ArgumentOutOfRangeException>(() => GridDsl.ProgressBarNode(invalid), "invalid node rejected before layout");
        }
        bar.Progress = 2f;
        Equal(1f, bar.FillImage.rectTransform.anchorMax.x, "overfull bar fills the track");
        bar.Progress = -1f;
        Equal(0f, bar.FillImage.rectTransform.anchorMax.x, "negative progress empties the track");
    }

    private static void InputFieldCommitsAndReleasesOption()
    {
        var owner = new GameObject("window", typeof(RectTransform), typeof(UiWindow));
        var nested = new GameObject("content", typeof(RectTransform));
        nested.transform.SetParent(owner.transform, false);
        var name = DspCore.Bind("ui.input", ModKind.Standard).OptionsSection("Preview").BindString("name", "initial");
        int changes = 0;
        int submits = 0;
        var input = Ui.InputField((RectTransform)nested.transform, 4f, 7f, 188f, name, _ => changes++);
        input.OnEndEdit += _ => submits++;
        Equal("initial", input.Field.text, "initial option populates the field");
        Equal(188f, input.Root.sizeDelta.x, "field uses caller width");
        input.Field.text = "draft";
        input.Field.onValueChanged.Invoke("draft");
        Equal("initial", name.Value, "a draft has no option side effects");
        input.Field.wasCanceled = true;
        input.Field.onEndEdit.Invoke("draft");
        Equal("initial", input.Field.text, "cancel restores the accepted value");
        Equal(0, submits, "cancel does not submit");
        input.Field.wasCanceled = false;
        input.Field.onEndEdit.Invoke("accepted");
        Equal("accepted", name.Value, "end edit writes to the bound option");
        Equal(1, changes, "accepted edit changes the option once");
        name.Value = "external";
        Equal("external", input.Field.text, "external changes refresh the visible value");
        Equal(2, changes, "external change reports once");
        Equal(1, submits, "external update does not submit");
        owner.GetComponent<UiWindow>()!._Free();
        name.Value = "after free";
        Equal("external", input.Field.text, "released window stops field updates");
        input.Field.onEndEdit.Invoke("stale edit");
        Equal("after free", name.Value, "released field cannot write back");
        Equal(2, changes, "released field stops option callbacks");
    }

    private static void CornerSelectionRefreshesLabel()
    {
        var corner = Ui.ComboBox(new RectTransform(), 0f, 0f, corner: true);
        var combo = corner.GetComponent<UIComboBox>()!;
        var main = new GameObject("Main Button", typeof(Text));
        main.transform.SetParent(combo.transform, false);
        var label = main.GetComponent<Text>()!;
        int selections = 0;
        corner.OnSelChanged += _ => selections++;
        corner.WithItems("A", "B", "C").WithIndex(2);
        Equal(2, corner.Index, "explicit selection is readable");
        corner.WithIndex(0);
        Equal(0, corner.Index, "silent reset updates the reported index");
        Equal("A", label.text, "silent reset updates the label");
        corner.WithIndex(2).WithItems("A", "B");
        Equal(1, corner.Index, "shrinking choices clamps to the last available index");
        Equal("B", label.text, "programmatic selection refreshes the corner label");
        Equal(0, selections, "programmatic selection stays silent");
        combo.itemIndex = 0;
        combo.onItemIndexChange.Invoke();
        Equal(0, corner.Index, "reported index follows user selection");
        Equal("A", label.text, "user selection refreshes the corner label");
        Equal(1, selections, "user selection notifies once");
        corner.WithIndex(1).WithItems();
        Equal(0, corner.Index, "clearing choices resets the index");
        Equal(1, selections, "reset, shrink and clear do not notify listeners");
        Equal(string.Empty, label.text, "clearing choices clears the label");
    }

    private static void CheckBoxBindingAndReentry()
    {
        var options = DspCore.Bind("ui.checkbox.sources", ModKind.Standard).OptionsSection("UiControlsReentry");
        var optionA = options.BindBool("a", false);
        var optionB = options.BindBool("b", true);
        var checkbox = new TestUiCheckBox
        {
            CheckImage = new Image(),
            UiButton = new UIButton(),
            BoxImage = new Image(),
            LabelText = new Text()
        };
        int checkedEvents = 0;
        checkbox.OnChecked += _ => checkedEvents++;

        checkbox.BindOption(optionA);
        False(checkbox.Checked, "option binding reads initial value");
        False(checkbox.CheckImage.enabled, "option binding syncs visual");
        optionA.Value = true;
        True(checkbox.Checked, "external option change updates checked");
        True(checkbox.CheckImage.enabled, "external option change updates visual");
        checkbox.Checked = false;
        False(optionA.Value, "programmatic Checked writes bound option");
        False(checkbox.CheckImage.enabled, "programmatic Checked updates visual");
        Equal(0, checkedEvents, "programmatic Checked does not raise OnChecked");
        ClickToggle(checkbox);
        True(checkbox.Checked, "click toggles checked");
        True(optionA.Value, "click writes option");
        True(checkbox.CheckImage.enabled, "click updates visual");
        Equal(1, checkedEvents, "click raises OnChecked once");
        optionA.Value = true;
        True(checkbox.Checked, "repeated option event stays in sync");
        Equal(1, checkedEvents, "option event does not raise OnChecked");

        checkbox.Unbind();
        True(checkbox.Checked, "unbinding keeps current checked");
        optionA.Value = false;
        True(checkbox.Checked, "old option no longer updates checkbox");
        optionA.Value = true;
        ClickToggle(checkbox);
        False(checkbox.Checked, "click still toggles after unbind");
        True(optionA.Value, "unbound click cannot overwrite the old option with false");
        Equal(2, checkedEvents, "click raises OnChecked after unbind");

        checkbox.BindOption(optionB);
        True(checkbox.Checked, "rebinding reads new option");
        optionA.Value = false;
        True(checkbox.Checked, "old option after rebind is ignored");
        optionA.Value = true;
        optionB.Value = false;
        False(checkbox.Checked, "new option updates checkbox");
        checkbox.Checked = true;
        True(optionB.Value, "programmatic write updates new option");
        checkbox.BindOption(null!);
        True(checkbox.Checked, "null option keeps current state");
        optionB.Value = false;
        True(checkbox.Checked, "null option unbinds old option");
        checkbox.BindOption(null!).BindOption(null!);

        var bare = new TestUiCheckBox();
        bare.Checked = true;
        True(bare.Checked, "bare checkbox toggles without image");
        ClickToggle(bare);
        False(bare.Checked, "bare click toggles without image");
        bare.BindOption(optionA);
        True(bare.Checked, "bare checkbox binds option without image");
        bare.DestroyNow();

        var option = DspCore.Bind("ui.checkbox", ModKind.Standard).OptionsSection("UiControlsReentry").BindBool("Flag", false, "Flag");
        var optionCheckBox = new TestUiCheckBox { CheckImage = new Image() };
        int optionCallbacks = 0;
        optionCheckBox.BindOption(option, _ => optionCallbacks++);
        False(optionCheckBox.Checked, "option binding reads initial value");
        ClickToggle(optionCheckBox);
        True(optionCheckBox.Checked, "click sets checked");
        True(option.Value, "click writes reactive option");
        True(optionCallbacks >= 1, "option callback fires on click");
        int beforeExternal = optionCallbacks;
        option.Value = false;
        False(optionCheckBox.Checked, "option change updates checkbox");
        True(optionCallbacks > beforeExternal, "option change invokes callback");
        int beforeProgrammatic = optionCallbacks;
        optionCheckBox.Checked = true;
        True(option.Value, "programmatic Checked writes reactive option");
        True(optionCallbacks > beforeProgrammatic, "programmatic write triggers option change callback");
        optionCheckBox.Unbind();
        option.Value = false;
        True(optionCheckBox.Checked, "unbinding option ignores later changes");
        optionCheckBox.BindOption(option).BindOption(null!);
        option.Value = true;
        False(optionCheckBox.Checked, "null option binding detaches the previous option");
        option.Value = false;

        var destroyed = new TestUiCheckBox { CheckImage = new Image() };
        destroyed.BindOption(optionB);
        bool beforeDestroy = destroyed.Checked;
        destroyed.DestroyNow();
        optionB.Value = !beforeDestroy;
        Equal(beforeDestroy, destroyed.Checked, "destroy unsubscribes option");

        var destroyedOption = new TestUiCheckBox { CheckImage = new Image() };
        destroyedOption.BindOption(option);
        bool optionBeforeDestroy = destroyedOption.Checked;
        destroyedOption.DestroyNow();
        option.Value = !optionBeforeDestroy;
        Equal(optionBeforeDestroy, destroyedOption.Checked, "destroy unsubscribes option");
    }

    private static void CheckButtonBindingAndReentry()
    {
        var tank = UIRoot.instance.uiGame.tankWindow;
        UiCheckButton.InitBaseObject();
        var options = DspCore.Bind("ui.toggle.sources", ModKind.Standard).OptionsSection("UiControlsReentry");
        var optionA = options.BindBool("buttonA", false);
        var optionB = options.BindBool("buttonB", true);
        var button = new TestUiCheckButton
        {
            UiButton = new UIButton(),
            LabelText = new Text(),
            RectTrans = new RectTransform()
        };
        int checkedEvents = 0;
        button.OnChecked += _ => checkedEvents++;

        button.BindOption(optionA);
        False(button.Checked, "button option reads initial value");
        Equal(tank.closeMouseOverColor, button.UiButton.transitions[0].mouseoverColor, "button unchecked color");
        optionA.Value = true;
        True(button.Checked, "button external option change updates checked");
        Equal(tank.openNormalColor, button.UiButton.transitions[0].normalColor, "button checked color");
        button.Checked = false;
        False(optionA.Value, "button programmatic Checked writes option");
        Equal(0, checkedEvents, "button programmatic Checked is silent");
        ClickToggle(button);
        True(button.Checked, "button click toggles");
        True(optionA.Value, "button click writes option");
        Equal(1, checkedEvents, "button click raises OnChecked once");

        button.Unbind();
        True(button.Checked, "button unbind keeps state");
        optionA.Value = false;
        True(button.Checked, "button old option ignored");
        optionA.Value = true;
        ClickToggle(button);
        False(button.Checked, "button click after unbind toggles");
        True(optionA.Value, "unbound click cannot overwrite the old option with false");
        Equal(2, checkedEvents, "button OnChecked after unbind");
        button.BindOption(optionB).BindOption(null!);
        button.Checked = false;
        True(optionB.Value, "null option binding stops button writes");

        button.BindOption(optionB);
        True(button.Checked, "button rebind reads new option");
        optionA.Value = false;
        True(button.Checked, "button old option after rebind ignored");
        optionB.Value = false;
        False(button.Checked, "button new option updates");
        button.Checked = true;
        True(optionB.Value, "button programmatic writes new option");

        var bare = new TestUiCheckButton();
        bare.Checked = true;
        True(bare.Checked, "bare button toggles without uiButton");
        ClickToggle(bare);
        False(bare.Checked, "bare click toggles");
        var noTransitions = new TestUiCheckButton
        {
            UiButton = new UIButton { transitions = Array.Empty<UIButton.Transition>() }
        };
        noTransitions.Checked = true;
        True(noTransitions.Checked, "button without transitions toggles");

        var destroyed = new TestUiCheckButton { UiButton = new UIButton(), LabelText = new Text() };
        destroyed.BindOption(optionB);
        bool beforeDestroy = destroyed.Checked;
        destroyed.DestroyNow();
        optionB.Value = !beforeDestroy;
        Equal(beforeDestroy, destroyed.Checked, "destroy unsubscribes button option");

        var option = DspCore.Bind("ui.toggle", ModKind.Standard).OptionsSection("UiControlsReentry").BindBool("Flag", false, "Flag");
        bool clicked = false;
        int changes = 0;
        button.OnChecked += value => clicked = value;
        button.BindOption(option, _ => changes++);
        ClickToggle(button);
        True(clicked && option.Value, "toggle publishes the selected value and updates its option");
        Equal(1, changes, "toggle writes once");
        option.Value = false;
        False(button.Checked, "external change updates toggle");
        True(clicked, "external changes do not raise click events");
        button.DestroyNow();
        option.Value = true;
        False(button.Checked, "destroy releases reactive binding");
        Equal(2, changes, "destroy releases the option callback");

        var unbound = new TestUiCheckButton { UiButton = new UIButton() };
        unbound.BindOption(null!);
        unbound.DestroyNow();
    }

    private static List<CardItem> CreateCardItems()
    {
        return new List<CardItem>
        {
            new CardItem { Key = "a", Version = 1, Title = "A", Body = "body-a" },
            new CardItem { Key = "b", Version = 1, Title = "B", Body = "body-b" },
            new CardItem { Key = "c", Version = 1, Title = "C", Body = "body-c" }
        };
    }

    private static UiCardBrowser<CardItem> CreateCardBrowser(RectTransform parent,
        Action<CardItem, UiCardDetail>? bindDetail = null,
        Action<int, CardItem, UiPagedSlot>? bindList = null, string? emptyText = "empty")
    {
        return Ui.CardBrowser<CardItem>(parent, 10f, 20f, 1000f, 500f, item => item.Key,
            bindList ?? ((index, item, slot) => { }),
            bindDetail ?? ((item, detail) =>
            {
                detail.SetTitle(item.Title);
                detail.SetBody(item.Body);
            }),
            o => { o.ObjectName = "browser"; o.PageSize = 8; o.ListWidth = 270f; o.EmptyText = emptyText; });
    }

    private static void CardBrowserGeometryAndValidation()
    {
        var parent = new RectTransform();
        UiPageLayout.ResetObservations();
        var browser = CreateCardBrowser(parent);
        True(browser != null, "browser created");
        Equal(286f, UiPageLayout.LastCardLeft, "detail left accounts for list width and gap");
        Equal(714f, UiPageLayout.LastCardWidth, "detail width subtracts list width and gap");
        Equal(500f, UiPageLayout.LastCardHeight, "detail height matches browser height");

        var boundary = Ui.CardBrowser<CardItem>(parent, 0f, 0f, 1000f, 500f, item => item.Key,
            (_, _, _) => { }, (_, _) => { },
            o => { o.ObjectName = "boundary"; o.PageSize = 8; o.ListWidth = 983f; o.EmptyText = "empty"; });
        True(boundary != null, "boundary width accepted");
        Equal(1f, UiPageLayout.LastCardWidth, "detail width can be one pixel");

        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, 0f, 0f, float.NaN, 500f,
            item => item.Key, (_, _, _) => { }, (_, _) => { }), "NaN width rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, 0f, 0f, 1000f,
            float.PositiveInfinity, item => item.Key, (_, _, _) => { }, (_, _) => { }),
            "infinite height rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, float.NaN, 0f, 1000f, 500f,
            item => item.Key, (_, _, _) => { }, (_, _) => { }), "NaN left rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, 0f, float.NegativeInfinity,
            1000f, 500f, item => item.Key, (_, _, _) => { }, (_, _) => { }), "infinite top rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, 0f, 0f, 1000f, 500f,
            item => item.Key, (_, _, _) => { }, (_, _) => { }, o => o.ListWidth = float.NaN),
            "NaN list width rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, 0f, 0f, 1000f, 500f,
            item => item.Key, (_, _, _) => { }, (_, _) => { }, o => o.ListWidth = 984f),
            "list width plus gap equal to width rejected");
        ThrowsUi<ArgumentOutOfRangeException>(() => Ui.CardBrowser<CardItem>(parent, 0f, 0f, 1000f, 500f,
            item => item.Key, (_, _, _) => { }, (_, _) => { }, o => o.ListWidth = 990f),
            "list width larger than width rejected");
    }

    private static void CardBrowserEmptyTextRemeasure()
    {
        var browser = CreateCardBrowser(new RectTransform(), emptyText: "empty");
        float initialHeight = browser.Detail.Body.rectTransform.sizeDelta.y;
        Equal("empty", browser.Detail.Body.text, "initial empty text");
        string longText = new string('长', 200);
        browser.EmptyText = longText;
        Equal(longText, browser.Detail.Body.text, "empty text updates body");
        True(browser.Detail.Body.rectTransform.sizeDelta.y > initialHeight, "long empty text remeasures body height");
        browser.EmptyText = "x";
        Equal(16f, browser.Detail.Body.rectTransform.sizeDelta.y, "short empty text remeasures smaller");
        browser.EmptyText = null!;
        Equal(UiPagedList<CardItem>.DefaultEmptyText, browser.EmptyText, "null empty text falls back to default");
        Equal(browser.EmptyText, browser.Detail.Body.text, "default empty text shown");
    }

    private static void CardBrowserInvalidateAndVersionKeepScroll()
    {
        var parent = new RectTransform();
        var items = CreateCardItems();
        int detailBinds = 0;
        var browser = CreateCardBrowser(parent, (item, detail) =>
        {
            detailBinds++;
            detail.SetTitle(item.Title);
            detail.SetBody(item.Body);
        });
        browser.VersionSelector = item => item.Version;
        browser.Refresh(items);
        Equal(1, detailBinds, "initial refresh binds detail once");
        Equal("A", browser.Detail.Title.text, "initial detail title");
        Equal("a", browser.SelectedKey, "initial selected key");

        UiPageLayout.ScrollToTopCalls = 0;
        browser.Invalidate();
        browser.Refresh(items);
        Equal(2, detailBinds, "invalidate rebinds detail for same key");
        Equal(0, UiPageLayout.ScrollToTopCalls, "invalidate same key keeps scroll position");

        UiPageLayout.ScrollToTopCalls = 0;
        browser.VersionSelector = item => item.Version;
        browser.Refresh(items);
        Equal(3, detailBinds, "version selector change rebinds detail for same key");
        Equal(0, UiPageLayout.ScrollToTopCalls, "version selector same key keeps scroll position");

        UiPageLayout.ScrollToTopCalls = 0;
        items[0].Version = 2;
        items[0].Body = "updated production report";
        browser.Refresh(items);
        Equal(4, detailBinds, "version bump rebinds detail");
        Equal("updated production report", browser.Detail.Body.text, "versioned redraw replaces visible content");
        Equal(0, UiPageLayout.ScrollToTopCalls, "version bump same key keeps scroll position");

        UiPageLayout.ScrollToTopCalls = 0;
        browser.Refresh(items);
        Equal(4, detailBinds, "unchanged version skips detail bind");
        Equal(0, UiPageLayout.ScrollToTopCalls, "unchanged refresh keeps scroll");
    }

    private static void CardBrowserDetailFailureRetries()
    {
        var parent = new RectTransform();
        var items = CreateCardItems();
        var attempts = new List<string>();
        bool fail = false;
        var browser = CreateCardBrowser(parent, (item, detail) =>
        {
            attempts.Add(item.Key);
            detail.SetTitle(fail ? "partial" : item.Title);
            if (fail) throw new InvalidOperationException("detail bind failed");
            detail.SetBody(item.Body);
        });
        browser.VersionSelector = item => item.Version;

        void Retry(Action operation, CardItem target, int resets)
        {
            attempts.Clear();
            fail = true;
            ThrowsUi<InvalidOperationException>(operation, "partial render failure reaches the caller");
            Equal(target.Key, browser.SelectedKey, "selection commits before rendering");
            SequenceEqual(new[] { target.Key }, attempts, "failure is surfaced without a hidden retry");
            UiPageLayout.ScrollToTopCalls = 0;
            fail = false;
            browser.Refresh(items);
            Equal(target.Title, browser.Detail.Title.text, "retry replaces the partial title");
            Equal(target.Body, browser.Detail.Body.text, "retry replaces the previous body");
            browser.Refresh(items);
            SequenceEqual(new[] { target.Key, target.Key }, attempts, "only the successful render is cached");
            Equal(resets, UiPageLayout.ScrollToTopCalls, "only a newly rendered selection resets reading position");
        }

        Retry(() => browser.Refresh(items), items[0], 1);
        items[0].Body = "revised without version change";
        browser.Invalidate();
        Retry(() => browser.Refresh(items), items[0], 0);
        Retry(() => browser.Select("b"), items[1], 1);
    }

    private static void CardBrowserDetailCallbacks()
    {
        var parent = new RectTransform();
        var items = CreateCardItems();
        int detailBinds = 0;
        string? observedKey = null;
        string observedTitle = string.Empty;
        UiCardBrowser<CardItem>? browser = null;
        browser = CreateCardBrowser(parent, (item, detail) =>
        {
            detailBinds++;
            detail.SetTitle(item.Title);
            detail.SetBody(item.Body);
        });
        browser.SelectionChanged += key =>
        {
            observedKey = key;
            observedTitle = browser!.Detail.Title.text;
        };
        browser.Refresh(items);
        Equal(1, detailBinds, "refresh binds built-in detail");
        Equal("A", browser.Detail.Title.text, "refresh detail title");
        Equal("a", observedKey, "initial automatic selection notifies the browser");
        Equal("A", observedTitle, "initial detail is ready before the notification");
        True(browser.Select("b"), "selecting another key succeeds");
        Equal("b", observedKey, "selection callback receives new key");
        Equal("B", observedTitle, "built-in detail binds before external selection callback");
        Equal(2, detailBinds, "select rebinds built-in detail once");

        int callbacks = 0;
        browser.SelectionChanged += _ => callbacks++;
        False(browser.Select("b"), "reselecting same key is a no-op");
        Equal(0, callbacks, "no-op selection does not raise callback");
        False(browser.Select("missing"), "missing key selection fails");
        Equal(0, callbacks, "missing key does not raise callback");

        UiPageLayout.ScrollToTopCalls = 0;
        browser.Refresh(Array.Empty<CardItem>());
        True(browser.IsEmpty, "empty refresh marks empty");
        Equal(1, callbacks, "clearing the selection notifies once");
        Equal<string?>(null, browser.SelectedKey, "empty clears selected key");
        Equal(string.Empty, browser.Detail.Title.text, "empty clears detail title");
        Equal("empty", browser.Detail.Body.text, "empty shows empty text");
        True(UiPageLayout.ScrollToTopCalls >= 1, "empty transition scrolls detail to top");
        UiPageLayout.ScrollToTopCalls = 0;
        browser.Refresh(items);
        False(browser.IsEmpty, "refill marks non-empty");
        Equal(2, callbacks, "refilling the list notifies once");
        Equal("a", browser.SelectedKey, "refill selects first item");
        Equal("A", browser.Detail.Title.text, "refill binds detail");
        True(UiPageLayout.ScrollToTopCalls >= 1, "refill scrolls detail to top");
    }

    private static void CardBrowserReentrantDetailSelection()
    {
        var parent = new RectTransform();
        var items = CreateCardItems();
        int detailBinds = 0;
        UiCardBrowser<CardItem>? browser = null;
        bool reentered = false;
        browser = CreateCardBrowser(parent, (item, detail) =>
        {
            detailBinds++;
            detail.SetTitle(item.Title);
            detail.SetBody(item.Body);
            if (!reentered && item.Key == "a")
            {
                reentered = true;
                browser!.Select("b");
            }
        });
        browser.VersionSelector = item => item.Version;
        UiPageLayout.ResetObservations();
        browser.Refresh(items);
        Equal("b", browser.SelectedKey, "reentrant selection wins");
        Equal("B", browser.Detail.Title.text, "reentrant selection renders newer detail");
        Equal(2, detailBinds, "outer bind plus reentrant bind");
        Equal(1, UiPageLayout.ScrollToTopCalls, "outer bind does not overwrite newer scroll commit");
        int beforeRefresh = detailBinds;
        UiPageLayout.ScrollToTopCalls = 0;
        browser.Refresh(items);
        Equal(beforeRefresh, detailBinds, "refresh after reentrant selection does not rebind stale outer key");
        Equal(0, UiPageLayout.ScrollToTopCalls, "refresh after reentrant selection keeps scroll");
    }

    private static void ThrowsUi<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: unexpected {ex.GetType().Name}", ex);
        }
        throw new InvalidOperationException($"{message}: no exception");
    }
}
