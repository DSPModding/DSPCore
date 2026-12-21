#nullable enable
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSPCore;

// A standalone pager may own a wheel target outside its own hierarchy.
internal sealed class UiPagerWheelBinding : MonoBehaviour
{
    private UiPagingWheel? wheel;

    internal void Attach(RectTransform area, Action<int> step)
    {
        if (wheel != null && wheel.Area == area) return;
        Detach();
        wheel = UiPagingWheel.Attach(area, step);
        wheel.enabled = isActiveAndEnabled;
    }

    internal void Detach()
    {
        if (wheel == null) return;
        wheel.Release();
        wheel = null;
    }

    private void OnEnable() { if (wheel != null) wheel.enabled = true; }
    private void OnDisable() { if (wheel != null) wheel.enabled = false; }
    private void OnDestroy() => Detach();
}

// Let Unity route scrolls to the frontmost hit and its nearest handler, including nested ScrollRects.
internal sealed class UiPagingWheel : MonoBehaviour, IScrollHandler
{
    internal float Threshold = 0.1f;
    internal RectTransform? Area;
    internal Action<int>? OnStep;
    private GameObject? surface;

    internal static UiPagingWheel Attach(RectTransform area, Action<int> onStep)
    {
        var wheel = area.gameObject.AddComponent<UiPagingWheel>();
        wheel.Area = area;
        wheel.OnStep = onStep;
        // Cards and plain RectTransforms may have no raycast target in the gaps between rows.
        var surface = new GameObject("paging-wheel", typeof(RectTransform), typeof(Image));
        surface.transform.SetParent(area, false);
        surface.AddComponent<UIScrollZone>();
        surface.transform.SetSiblingIndex(0);
        UiRectTransformUtils.NormalizeRectWithMargin(surface.transform, 0f, 0f, 0f, 0f);
        var image = surface.GetComponent<Image>()!;
        image.color = Color.clear;
        image.raycastTarget = true;
        wheel.surface = surface;
        return wheel;
    }

    private void OnEnable()
    {
        if (surface != null) surface.SetActive(true);
    }

    private void OnDisable()
    {
        if (surface != null) surface.SetActive(false);
    }

    internal void Release()
    {
        OnStep = null;
        enabled = false;
        // Unity skips OnDestroy for objects that have never been active.
        RemoveSurface();
        Destroy(this);
    }

    private void OnDestroy()
    {
        OnStep = null;
        RemoveSurface();
    }

    private void RemoveSurface()
    {
        if (surface == null) return;
        surface.SetActive(false);
        Destroy(surface);
        surface = null;
    }

    public void OnScroll(PointerEventData eventData)
    {
        var step = OnStep;
        if (step == null || !isActiveAndEnabled || eventData.used || Area == null) return;
        var delta = eventData.scrollDelta.y;
        if (float.IsNaN(Threshold) || float.IsInfinity(Threshold) || Threshold <= 0f ||
            float.IsNaN(delta) || float.IsInfinity(delta) || Math.Abs(delta) < Threshold) return;
        if (UiInputField.HasInputFocus()) return;
        var hit = eventData.pointerCurrentRaycast.gameObject;
        if (hit == null) return;
        for (Transform? node = hit.transform; node != null; node = node.parent)
        {
            var scroll = node.GetComponent<ScrollRect>();
            if (scroll != null && scroll.isActiveAndEnabled) return;
            if (node != Area) continue;
            eventData.Use();
            step(delta > 0f ? -1 : 1);
            return;
        }
    }
}
