using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void TooltipBindingFailureBoundaries()
    {
        var buttonObject = new GameObject("tip-button");
        var button = buttonObject.AddComponent<UIButton>();
        int calls = 0;
        UiTooltipExtensions.BindTooltip(button, _ => calls++, richTitle: true);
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
        MethodInfo? update = typeof(UiPagingWheel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        True(update != null, "wheel update hook exists");

        Input.mouseScrollDelta = Vector2.zero;
        wheel.Threshold = 0f;
        update!.Invoke(wheel, null);
        Equal(0, steps.Count, "zero threshold ignores wheel");

        wheel.Threshold = -0.1f;
        update.Invoke(wheel, null);
        Equal(0, steps.Count, "negative threshold ignores wheel");

        wheel.Threshold = float.NaN;
        update.Invoke(wheel, null);
        Equal(0, steps.Count, "NaN threshold ignores wheel");

        wheel.Threshold = float.PositiveInfinity;
        update.Invoke(wheel, null);
        Equal(0, steps.Count, "infinite threshold ignores wheel");

        wheel.Threshold = 0.1f;
        Input.mouseScrollDelta = new Vector2(0f, 0f);
        update.Invoke(wheel, null);
        Equal(0, steps.Count, "zero scroll delta ignores wheel");

        Input.mouseScrollDelta = new Vector2(0f, float.NaN);
        update.Invoke(wheel, null);
        Equal(0, steps.Count, "NaN scroll delta ignores wheel");

        Input.mouseScrollDelta = new Vector2(0f, 0.05f);
        update.Invoke(wheel, null);
        Equal(0, steps.Count, "below-threshold scroll ignores wheel");

        Input.mouseScrollDelta = new Vector2(0f, -1f);
        update.Invoke(wheel, null);
        Equal(1, steps.Count, "wheel down steps");
        Equal(1, steps[0], "wheel down advances");

        Input.mouseScrollDelta = new Vector2(0f, 1f);
        update.Invoke(wheel, null);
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
