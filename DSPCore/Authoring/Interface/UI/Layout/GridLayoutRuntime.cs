#nullable disable
﻿using System;
using System.Collections.Generic;
using UnityEngine;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 声明式网格布局的 RectTransform 构建与定位运行时。
/// </summary>
internal static class GridLayoutRuntime {
    public static RectTransform CreateContainerRect(string objectName, RectTransform parent, LayoutRect rect) {
        var obj = new GameObject(objectName, typeof(RectTransform));
        RectTransform trans = obj.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(trans, rect.Left, rect.Top, parent);
        trans.sizeDelta = new(rect.Width, rect.Height);
        return trans;
    }

    public static void BuildRoot(UiWindow wnd, RectTransform parent, LayoutGrid root) {
        float width = parent.rect.width;
        float height = parent.rect.height;
        if (!IsFinite(width) || width <= 0f || !IsFinite(height) || height <= 0f) {
            width = parent.sizeDelta.x;
            height = parent.sizeDelta.y;
        }
        if (!IsFinite(width) || width <= 0f) width = 0f;
        if (!IsFinite(height) || height <= 0f) height = 0f;
        LayoutRect rootRect = new(0f, 0f, width, height);

        if (root.RootFactory != null) {
            root.Build(wnd, parent, rootRect);
            return;
        }
        root.OnBuilt?.Invoke(parent);
        BuildChildren(wnd, parent, rootRect.Inset(root.Margin).Inset(root.Padding),
            root.Rows, root.Cols, root.RowGap, root.ColumnGap, root.Children);
    }

    public static void BuildChildren(UiWindow wnd, RectTransform parent, LayoutRect rect,
        IReadOnlyList<LayoutTrack> rows,
        IReadOnlyList<LayoutTrack> cols, float rowGap, float columnGap, IReadOnlyList<LayoutNode> children) {
        IReadOnlyList<LayoutTrack> effectiveRows = rows.Count > 0 ? rows : [1];
        IReadOnlyList<LayoutTrack> effectiveCols = cols.Count > 0 ? cols : [1];
        float safeRowGap = NormalizeGap(rowGap);
        float safeColumnGap = NormalizeGap(columnGap);
        float[] rowHeights = ResolveTracks(rect.Height, effectiveRows, safeRowGap);
        float[] colWidths = ResolveTracks(rect.Width, effectiveCols, safeColumnGap);

        for (int i = 0; i < children.Count; i++) {
            LayoutNode child = children[i];
            LayoutPlacement placement = child.ResolvePlacement();
            ValidatePlacement(placement, effectiveRows.Count, effectiveCols.Count, child.ObjectName);
            LayoutRect childRect = ResolveChildRect(rect, placement, rowHeights, colWidths, safeRowGap, safeColumnGap);
            child.Build(wnd, parent, childRect);
        }
    }

    private static float[] ResolveTracks(float totalSize, IReadOnlyList<LayoutTrack> tracks, float gap) {
        int count = tracks.Count;
        var resolved = new float[count];
        double pxTotal = 0d;
        double frTotal = 0d;
        for (int i = 0; i < count; i++) {
            LayoutTrack track = tracks[i];
            float value = NormalizeTrackValue(track.Value);
            if (track.Kind == LayoutTrackKind.Px) {
                pxTotal += value;
            } else {
                frTotal += value;
            }
        }

        double gapTotal = Math.Max(0, count - 1) * (double)NormalizeGap(gap);
        double remaining = Math.Max(0d, NormalizeTotalSize(totalSize) - pxTotal - gapTotal);
        for (int i = 0; i < count; i++) {
            LayoutTrack track = tracks[i];
            float value = NormalizeTrackValue(track.Value);
            resolved[i] = track.Kind switch {
                LayoutTrackKind.Px => value,
                LayoutTrackKind.Fr when frTotal > 0d => (float)(remaining * value / frTotal),
                _ => 0f,
            };
        }

        return resolved;
    }

    private static LayoutRect ResolveChildRect(LayoutRect parentRect, LayoutPlacement placement, float[] rowHeights,
        float[] colWidths, float rowGap, float columnGap) {
        float safeRowGap = NormalizeGap(rowGap);
        float safeColumnGap = NormalizeGap(columnGap);
        float left = parentRect.Left;
        for (int i = 0; i < placement.Col; i++) {
            left += colWidths[i] + safeColumnGap;
        }

        float top = parentRect.Top;
        for (int i = 0; i < placement.Row; i++) {
            top += rowHeights[i] + safeRowGap;
        }

        float width = 0f;
        for (int i = 0; i < placement.ColSpan; i++) {
            width += colWidths[placement.Col + i];
        }
        width += Math.Max(0, placement.ColSpan - 1) * safeColumnGap;

        float height = 0f;
        for (int i = 0; i < placement.RowSpan; i++) {
            height += rowHeights[placement.Row + i];
        }
        height += Math.Max(0, placement.RowSpan - 1) * safeRowGap;
        return new(left, top, width, height);
    }

    private static void ValidatePlacement(LayoutPlacement placement, int rowCount, int colCount, string objectName) {
        if (placement.Row < 0 || placement.Col < 0) {
            throw new InvalidOperationException($"{objectName} 的 row/col 不能为负数。");
        }

        if (placement.RowSpan <= 0 || placement.ColSpan <= 0) {
            throw new InvalidOperationException($"{objectName} 的 rowSpan/colSpan 必须大于 0。");
        }

        if (placement.Row >= rowCount) {
            throw new InvalidOperationException($"{objectName} 的 row 超出 Grid 行范围。");
        }

        if (placement.Col >= colCount) {
            throw new InvalidOperationException($"{objectName} 的 col 超出 Grid 列范围。");
        }

        if (placement.RowSpan > rowCount - placement.Row) {
            throw new InvalidOperationException($"{objectName} 的 rowSpan 超出 Grid 行范围。");
        }

        if (placement.ColSpan > colCount - placement.Col) {
            throw new InvalidOperationException($"{objectName} 的 colSpan 超出 Grid 列范围。");
        }
    }

    private static bool IsFinite(float value) {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static float NormalizeTrackValue(float value) {
        if (!IsFinite(value) || value <= 0f) return 0f;
        return value;
    }

    private static float NormalizeGap(float gap) {
        if (!IsFinite(gap) || gap <= 0f) return 0f;
        return gap;
    }

    private static float NormalizeTotalSize(float value) {
        if (!IsFinite(value) || value <= 0f) return 0f;
        return value;
    }
}
