#nullable enable
using System;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 指针悬停在指定矩形上滚动滚轮时上报翻页方向。
/// Reports a page step when the mouse wheel turns while the pointer is inside the area.
/// </summary>
internal sealed class UiPagingWheel : MonoBehaviour
{
    private const float DefaultThreshold = 0.1f;

    /// <summary>判定滚轮转动的阈值。Threshold that counts as a wheel turn.</summary>
    public float Threshold = DefaultThreshold;

    /// <summary>滚轮监听区域；为空时使用自身矩形。Wheel area; uses its own rect when omitted.</summary>
    public RectTransform? Area;

    /// <summary>翻页方向回调，-1 为上一页，1 为下一页。Page step callback; -1 turns back and 1 turns forward.</summary>
    public Action<int>? OnStep;

    private void Update()
    {
        Action<int>? onStep = OnStep;
        if (onStep == null) return;
        if (float.IsNaN(Threshold) || float.IsInfinity(Threshold) || Threshold <= 0f) return;
        RectTransform? area = Area != null ? Area : transform as RectTransform;
        if (area == null || !area.gameObject.activeInHierarchy) return;
        Vector2 delta = Input.mouseScrollDelta;
        if (float.IsNaN(delta.y) || float.IsInfinity(delta.y) || delta.y == 0f) return;
        if (delta.y > -Threshold && delta.y < Threshold) return;
        if (!UIRoot.ScreenPointIntoRect(Input.mousePosition, area, out Vector2 point)) return;
        if (!area.rect.Contains(point)) return;
        onStep(delta.y > 0f ? -1 : 1);
    }
}
