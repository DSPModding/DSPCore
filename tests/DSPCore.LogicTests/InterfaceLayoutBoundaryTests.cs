using BepInEx.Configuration;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void TooltipBindingFailureBoundaries()
    {
        var buttonObject = new GameObject("tip-button");
        var button = buttonObject.AddComponent<UIButton>();
        int calls = 0;
        button.BindTooltip(target => target.tips.tipTitle = $"stock {++calls}", richTitle: true);
        UiTooltipBinding? binding = button.GetComponent<UiTooltipBinding>();
        True(binding != null, "binding installed");
        True(binding!.RichTitle, "rich title flag stored");
        ((IPointerEnterHandler)binding).OnPointerEnter(new PointerEventData());
        Equal(2, calls, "binding and pointer entry each refresh once");

        InterfaceExpectThrows<InvalidOperationException>(
            () => UiTooltipExtensions.BindTooltip(button, _ => throw new InvalidOperationException("refresh"), richTitle: false),
            "initial refresh failure propagates");
        True(ReferenceEquals(binding, button.GetComponent<UiTooltipBinding>()), "failed rebind keeps existing binding");
        True(binding.RichTitle, "failed rebind keeps existing rich title flag");
        ((IPointerEnterHandler)binding).OnPointerEnter(new PointerEventData());
        Equal(3, calls, "failed rebind keeps existing callback");
        Equal("stock 3", button.tips.tipTitle, "hover still updates the original button after a failed replacement");
        int replacements = 0;
        button.BindTooltip(target => target.tips.tipTitle = $"demand {++replacements}", richTitle: false);
        var current = button.GetComponent<UiTooltipBinding>()!;
        ((IPointerEnterHandler)current).OnPointerEnter(new PointerEventData());
        Equal(2, replacements, "retry installs the new refresh for subsequent hovers");
        Equal("demand 2", button.tips.tipTitle, "next hover displays the replacement's current data");
        Equal(3, calls, "old refresh retires after successful retry");
        False(current.RichTitle, "plain tooltip clears rich title mode");

        var freshObject = new GameObject("fresh-tip-button");
        var fresh = freshObject.AddComponent<UIButton>();
        InterfaceExpectThrows<InvalidOperationException>(
            () => UiTooltipExtensions.BindTooltip(fresh, _ => throw new InvalidOperationException("initial")),
            "first refresh failure propagates");
        True(fresh.GetComponent<UiTooltipBinding>() == null, "first refresh failure leaves button unbound");
    }

    private static void PagingWheelThresholdBoundaries()
    {
        Input.Reset();
        var wheelObject = new GameObject("wheel");
        var wheel = wheelObject.AddComponent<UiPagingWheel>();
        var area = (RectTransform)wheelObject.transform;
        area.sizeDelta = new Vector2(100f, 100f);
        wheel.Area = area;
        var steps = new List<int>();
        wheel.OnStep = step => steps.Add(step);
        bool Scroll(float delta)
        {
            var input = new PointerEventData
            {
                pointerCurrentRaycast = new RaycastResult { gameObject = wheelObject },
                scrollDelta = new Vector2(0f, delta)
            };
            wheel.OnScroll(input);
            return input.used;
        }

        foreach (float threshold in new[] { 0f, -0.1f, float.NaN, float.PositiveInfinity })
        {
            wheel.Threshold = threshold;
            False(Scroll(1f), "invalid wheel configuration leaves input available to the game");
            Equal(0, steps.Count, "invalid threshold ignores wheel");
        }
        wheel.Threshold = 0.1f;
        foreach (float delta in new[] { 0f, float.NaN, float.NegativeInfinity, 0.05f })
        {
            Scroll(delta);
            Equal(0, steps.Count, "invalid or below-threshold delta ignores wheel");
        }

        True(Scroll(-0.1f), "exact downward threshold consumes input");
        Equal(1, steps.Count, "wheel down steps");
        Equal(1, steps[0], "wheel down advances");

        True(Scroll(0.1f), "exact upward threshold consumes input");
        Equal(2, steps.Count, "wheel up steps");
        Equal(-1, steps[1], "wheel up retreats");

        Input.Reset();
    }

    private static void NewGameGroupVisibilityReentry()
    {
        var activeGroup = new GameObject("active-group");
        var inactiveGroup = new GameObject("inactive-group");
        inactiveGroup.SetActive(false);
        var hidden = new Dictionary<GameObject, bool>();

        NewGameUiGroupVisibility.Hide(activeGroup, hidden);
        False(activeGroup.activeSelf, "first hide deactivates active vanilla group");
        NewGameUiGroupVisibility.Hide(activeGroup, hidden);
        True(hidden.ContainsKey(activeGroup), "reentry keeps original state tracked");
        True(hidden[activeGroup], "reentry preserves originally visible state");

        NewGameUiGroupVisibility.Hide(inactiveGroup, hidden);
        False(inactiveGroup.activeSelf, "inactive group stays inactive");
        True(hidden.ContainsKey(inactiveGroup), "inactive group tracked");
        False(hidden[inactiveGroup], "inactive original state preserved");

        NewGameUiGroupVisibility.Restore(hidden);
        True(activeGroup.activeSelf, "restore reactivates originally visible group after reentry");
        False(inactiveGroup.activeSelf, "restore keeps originally inactive group hidden");
        Equal(0, hidden.Count, "restore clears tracking");
        NewGameUiGroupVisibility.Restore(hidden);
        True(activeGroup.activeSelf, "repeated restore leaves active group visible");
        activeGroup.SetActive(false);
        inactiveGroup.SetActive(true);
        NewGameUiGroupVisibility.Hide(inactiveGroup, hidden);
        NewGameUiGroupVisibility.Hide(activeGroup, hidden);
        False(inactiveGroup.activeSelf, "second entry hides the newly visible vanilla group");
        NewGameUiGroupVisibility.Restore(hidden);
        True(inactiveGroup.activeSelf && !activeGroup.activeSelf, "second exit restores this entry's vanilla choices");
    }

    private static void LayoutPrimitiveBoundaries()
    {
        Equal(LayoutTrackKind.Fr, LayoutTrack.Fr(2f).Kind, "fr kind");
        Equal(2f, LayoutTrack.Px(2f).Value, "px value");

        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutTrack(LayoutTrackKind.Fr, -1f), "negative track");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => LayoutTrack.Px(float.NaN), "NaN track");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => LayoutTrack.Fr(float.PositiveInfinity), "infinite track");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutTrack((LayoutTrackKind)99, 1f), "invalid track kind");

        var insets = new LayoutInsets(1f, 2f, 3f, 4f);
        Equal(1f, insets.Left, "insets left");
        Equal(4f, insets.Bottom, "insets bottom");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutInsets(-1f), "negative insets");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutInsets(0f, float.NaN), "NaN insets");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutInsets(0f, 0f, float.PositiveInfinity, 0f), "infinite insets");

        var rect = new LayoutRect(1f, 2f, 300f, 400f);
        var inset = rect.Inset(insets);
        Equal(2f, inset.Left, "inset rect left");
        Equal(4f, inset.Top, "inset rect top");
        Equal(296f, inset.Width, "inset rect width");
        Equal(394f, inset.Height, "inset rect height");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutRect(-1f, 0f, 10f, 10f), "negative rect left");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutRect(0f, -1f, 10f, 10f), "negative rect top");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutRect(0f, 0f, float.NaN, 10f), "NaN rect width");
        InterfaceExpectThrows<ArgumentOutOfRangeException>(() => new LayoutRect(0f, 0f, 10f, float.PositiveInfinity), "infinite rect height");
    }

    private static void GridDslBoundaryCases()
    {
        InterfaceExpectThrows<ArgumentNullException>(() => GridDsl.FormCard("t", new UiFormRowDescriptor[] { null! }), "null form row");
        InterfaceExpectThrows<ArgumentNullException>(() => GridDsl.ListCard("t", new UiListItemDescriptor[] { null! }), "null list item");
        InterfaceExpectThrows<ArgumentNullException>(() => GridDsl.DetailCard(null!), "null detail");
        InterfaceExpectThrows<ArgumentNullException>(
            () => GridDsl.DetailCard(new UiDetailDescriptor("t", "s", new UiFormRowDescriptor[] { null! })),
            "null detail property");

        True(GridDsl.FormCard("t", null!) != null, "null form rows remain an empty card");
        True(GridDsl.ListCard("t", null!) != null, "null list items remain an empty card");
        True(GridDsl.DetailCard(new UiDetailDescriptor("t", "s", null)) != null, "null detail properties remain valid");

        UiPageLayout.ResetObservations();
        var valueRoot = new RectTransform { sizeDelta = new Vector2(200f, 30f) };
        var valueNode = GridDsl.LabeledValueNode("label", "value", labelWidth: -40);
        valueNode.Build(null!, valueRoot, new LayoutRect(0f, 0f, 200f, 30f));

        float labelWidth = -1f;
        float valueWidth = -1f;
        for (int i = 0; i < UiPageLayout.TextRequests.Count; i++)
        {
            var request = UiPageLayout.TextRequests[i];
            if (request.ObjectName.EndsWith("-label")) labelWidth = request.Width;
            if (request.ObjectName.EndsWith("-value")) valueWidth = request.Width;
        }
        Equal(0f, labelWidth, "negative label width collapses to zero");
        True(valueWidth >= 80f, "value column keeps minimum width");

        var layout = DspCore.Bind("layout.boundaries", ModKind.Standard).OptionsSection("layout");
        var comboConfig = layout.BindExisting(new ConfigFile().Bind("layout", "combo", 0));
        var comboRoot = new RectTransform { sizeDelta = new Vector2(200f, 30f) };
        UiComboBox? builtCombo = null;
        var comboNode = GridDsl.LabeledComboBoxNode(comboConfig, new string('W', 1000), new[] { "A", "B" })
            .OnBuilt(combo => builtCombo = combo);
        comboNode.Build(new UiWindow(), comboRoot, new LayoutRect(0f, 0f, 200f, 30f));
        True(builtCombo != null, "combo node built");
        True(!float.IsNaN(builtCombo!.Width) && !float.IsInfinity(builtCombo.Width) && builtCombo.Width >= 0f,
            "long label combo width stays non-negative and finite");
        Equal(80f, builtCombo.Width, "long label reserves a usable combo width");

        var sliderConfig = layout.BindExisting(new ConfigFile().Bind("layout", "slider", 0L));
        var sliderRoot = new RectTransform { sizeDelta = new Vector2(200f, 30f) };
        UiSlider? builtSlider = null;
        var sliderNode = GridDsl.LabeledSliderNode<long>(sliderConfig, new string('W', 1000), null!)
            .OnBuilt(slider => builtSlider = slider);
        sliderNode.Build(new UiWindow(), sliderRoot, new LayoutRect(0f, 0f, 200f, 30f));
        True(builtSlider != null, "slider node built");
        float sliderWidth = builtSlider!.RectTrans.sizeDelta.x;
        True(!float.IsNaN(sliderWidth) && !float.IsInfinity(sliderWidth) && sliderWidth >= 0f,
            "long label slider width stays non-negative and finite");
        Equal(80f, sliderWidth, "long label reserves a usable slider width");
    }

    private static void PageLayoutMetricBoundaries()
    {
        var fill = new Image();
        fill.rectTransform.anchorMax = new Vector2(0.25f, 1f);
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            InterfaceExpectThrows<ArgumentOutOfRangeException>(() => UiPageLayout.SetProgress(fill, invalid), "invalid progress");
        Equal(0.25f, fill.rectTransform.anchorMax.x, "invalid progress keeps existing fill anchor");
        UiPageLayout.SetProgress(fill, 0.5f);
        Equal(0.5f, fill.rectTransform.anchorMax.x, "finite progress updates fill anchor");
        UiPageLayout.SetProgress(null!, 0.5f);

        UiPageLayout.ResetObservations();
        var stretched = new RectTransform { sizeDelta = new Vector2(0f, 100f) };
        stretched.rect = new Rect(0f, 0f, 400f, 100f);
        UiPageLayout.AddCardHeader(stretched, "Header");
        Equal(368f, UiPageLayout.LastDividerWidth, "stretched parent header separator uses resolved rect width");

        var regular = new RectTransform { sizeDelta = new Vector2(300f, 100f) };
        UiPageLayout.AddCardHeader(regular, "Header");
        Equal(268f, UiPageLayout.LastDividerWidth, "regular parent header separator uses sizeDelta width");

        var normal = new Color(0.1f, 0.2f, 0.3f, 1f);
        var hover = new Color(0.4f, 0.5f, 0.6f, 1f);
        var tint = new NavRowHoverTint
        {
            Target = new Image(),
            NormalColor = normal,
            HoverColor = hover
        };
        tint.OnPointerEnter(new PointerEventData());
        Equal(hover, tint.Target.color, "nav row hover color");
        tint.OnPointerExit(new PointerEventData());
        Equal(normal, tint.Target.color, "nav row exit restores normal color");
        tint.OnPointerEnter(new PointerEventData());
        var onDisable = typeof(NavRowHoverTint).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
        True(onDisable != null, "nav row has disable hook");
        onDisable!.Invoke(tint, null);
        Equal(normal, tint.Target.color, "disabling nav row clears stuck hover color");
    }

    private static void InterfaceExpectThrows<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }

        throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + message);
    }
}
