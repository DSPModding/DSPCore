using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 下拉浮层与提示框置顶的运行时实现。
/// Runtime implementation that portals dropdown overlays and raises tooltips to the top layer.
/// </summary>
internal static class OverlayPortalRuntime
{
    private sealed class DropdownPortalState
    {
        internal RectTransform? Parent;
        internal RectTransform Dropdown = null!;
        internal bool RestorePending;
        internal DropdownRectSnapshot Snapshot;
    }

    private static readonly Dictionary<UIComboBox, DropdownPortalState> DropdownStates = new();

    private static readonly Queue<UIComboBox> Disabled = new();

    internal static void Reset()
    {
        Disabled.Clear();
        foreach (var state in DropdownStates.Values)
            if (state.Dropdown != null) Object.Destroy(state.Dropdown.gameObject);
        DropdownStates.Clear();
    }

    internal static void FlushDisabled()
    {
        for (int i = Disabled.Count; i > 0 && Disabled.Count != 0; i--)
        {
            var box = Disabled.Dequeue();
            if (!DropdownStates.TryGetValue(box, out var state)) continue;
            state.RestorePending = false;
            if (box == null || !box.isDroppedDown) Restore(box!);
        }
    }

    internal static void OnComboBoxStateChanged(UIComboBox comboBox)
    {
        if (comboBox == null)
        {
            return;
        }

        var dropdown = comboBox.m_DropDownList;
        if (dropdown == null)
        {
            return;
        }

        if (comboBox.isDroppedDown)
        {
            if (comboBox.GetComponent<UiComboBox>() != null || comboBox.GetComponent<UiCornerComboBox>() != null)
                MoveToOverlay(comboBox, dropdown);
        }
        else
        {
            Restore(comboBox);
        }
    }

    internal static void OnComboBoxDisabled(UIComboBox comboBox)
    {
        if (ReferenceEquals(comboBox, null))
        {
            return;
        }

        // Unity forbids reparenting while the original hierarchy is being disabled.
        if (DropdownStates.TryGetValue(comboBox, out var state) && !state.RestorePending)
        {
            state.RestorePending = true;
            Disabled.Enqueue(comboBox);
        }
    }

    internal static void BringTooltipToTop(Component? tip)
    {
        if (tip == null)
        {
            return;
        }

        var layer = FindCanvasChild(tip.transform);
        if (layer == null)
        {
            return;
        }

        var parent = layer.parent;
        if (parent == null || !OverlayPortalPlan.ShouldRaiseTooltip(layer.GetSiblingIndex(), parent.childCount))
        {
            return;
        }

        layer.SetAsLastSibling();
    }

    private static void MoveToOverlay(UIComboBox comboBox, RectTransform dropdown)
    {
        var host = FindPortalHost(comboBox.transform);
        if (host == null)
        {
            dropdown.SetAsLastSibling();
            return;
        }

        if (!DropdownStates.ContainsKey(comboBox))
        {
            DropdownStates[comboBox] = new DropdownPortalState
            {
                Parent = dropdown.parent as RectTransform,
                Dropdown = dropdown,
                Snapshot = Capture(dropdown)
            };
            dropdown.SetParent(GetOrCreateLayer(host), true);
        }

        var layer = dropdown.parent;
        if (layer != null)
        {
            layer.SetAsLastSibling();
        }

        dropdown.SetAsLastSibling();
    }

    private static void Restore(UIComboBox comboBox)
    {
        if (!DropdownStates.TryGetValue(comboBox, out var state))
        {
            return;
        }

        DropdownStates.Remove(comboBox);
        var comboTransform = state.Dropdown;
        if (comboTransform == null) return;
        if (comboBox == null || state.Parent == null || comboBox.m_DropDownList != comboTransform)
        {
            Object.Destroy(comboTransform.gameObject);
            return;
        }
        comboTransform.SetParent(state.Parent, false);
        comboTransform.SetSiblingIndex(
            OverlayPortalPlan.ClampSiblingIndex(state.Snapshot.SiblingIndex, state.Parent.childCount));

        Apply(comboTransform, state.Snapshot);
    }

    private static Transform? FindPortalHost(Transform source)
    {
        var cursor = source;
        while (cursor != null)
        {
            if (cursor != source && cursor.GetComponent<Canvas>() != null) return cursor;
            var scroll = cursor.GetComponent<ScrollRect>();
            if (scroll != null)
            {
                var parent = scroll.transform.parent;
                return parent != null ? parent : scroll.transform;
            }

            cursor = cursor.parent;
        }

        return null;
    }

    private static Transform? FindCanvasChild(Transform source)
    {
        var cursor = source;
        while (cursor.parent != null && cursor.parent.GetComponent<Canvas>() == null)
        {
            cursor = cursor.parent;
        }

        return cursor;
    }

    private static RectTransform GetOrCreateLayer(Transform host)
    {
        if (host.Find(OverlayPortalPlan.DropdownLayerName) is RectTransform existing)
        {
            return existing;
        }

        var obj = new GameObject(OverlayPortalPlan.DropdownLayerName, typeof(RectTransform));
        var layer = (RectTransform)obj.transform;
        layer.SetParent(host, false);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.pivot = new Vector2(0.5f, 0.5f);
        layer.offsetMin = Vector2.zero;
        layer.offsetMax = Vector2.zero;
        layer.localScale = Vector3.one;
        layer.SetAsLastSibling();
        return layer;
    }

    private static DropdownRectSnapshot Capture(RectTransform rect)
    {
        return new DropdownRectSnapshot(
            rect.GetSiblingIndex(),
            rect.anchorMin.x, rect.anchorMin.y,
            rect.anchorMax.x, rect.anchorMax.y,
            rect.pivot.x, rect.pivot.y,
            rect.anchoredPosition.x, rect.anchoredPosition.y,
            rect.sizeDelta.x, rect.sizeDelta.y,
            rect.offsetMin.x, rect.offsetMin.y,
            rect.offsetMax.x, rect.offsetMax.y,
            rect.localScale.x, rect.localScale.y, rect.localScale.z);
    }

    private static void Apply(RectTransform rect, in DropdownRectSnapshot snapshot)
    {
        rect.anchorMin = new Vector2(snapshot.AnchorMinX, snapshot.AnchorMinY);
        rect.anchorMax = new Vector2(snapshot.AnchorMaxX, snapshot.AnchorMaxY);
        rect.pivot = new Vector2(snapshot.PivotX, snapshot.PivotY);
        rect.anchoredPosition = new Vector2(snapshot.AnchoredX, snapshot.AnchoredY);
        rect.sizeDelta = new Vector2(snapshot.SizeX, snapshot.SizeY);
        rect.offsetMin = new Vector2(snapshot.OffsetMinX, snapshot.OffsetMinY);
        rect.offsetMax = new Vector2(snapshot.OffsetMaxX, snapshot.OffsetMaxY);
        rect.localScale = new Vector3(snapshot.ScaleX, snapshot.ScaleY, snapshot.ScaleZ);
    }
}
