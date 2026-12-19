#nullable disable
﻿using System;

namespace DSPCore;

/// <summary>
/// 网格行列轨道的尺寸单位。
/// </summary>
public enum LayoutTrackKind {
    Fr,
    Px,
}

/// <summary>
/// 描述网格行列轨道的单位与数值；数值必须为有限非负数。
/// Describes the unit and value of a grid row/column track; values must be finite and non-negative.
/// </summary>
public readonly struct LayoutTrack {
    public LayoutTrackKind Kind { get; }
    public float Value { get; }

    public LayoutTrack(LayoutTrackKind kind, float value) {
        if (kind != LayoutTrackKind.Fr && kind != LayoutTrackKind.Px)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Layout track kind must be Fr or Px.");
        Kind = kind;
        Value = LayoutValueGuard.NonNegativeFinite(value, nameof(value));
    }

    public static LayoutTrack Fr(float value) {
        return new(LayoutTrackKind.Fr, value);
    }

    public static LayoutTrack Px(float value) {
        return new(LayoutTrackKind.Px, value);
    }

    public static implicit operator LayoutTrack(int value) {
        return Fr(value);
    }

    public static implicit operator LayoutTrack(float value) {
        return Fr(value);
    }
}

/// <summary>
/// 描述布局四边内边距；各边必须为有限非负数。
/// Describes layout padding on all four sides; every edge must be finite and non-negative.
/// </summary>
public readonly struct LayoutInsets {
    public float Left { get; }
    public float Top { get; }
    public float Right { get; }
    public float Bottom { get; }

    public LayoutInsets(float all) : this(all, all, all, all) { }

    public LayoutInsets(float horizontal, float vertical) : this(horizontal, vertical, horizontal, vertical) { }

    public LayoutInsets(float left, float top, float right, float bottom) {
        Left = LayoutValueGuard.NonNegativeFinite(left, nameof(left));
        Top = LayoutValueGuard.NonNegativeFinite(top, nameof(top));
        Right = LayoutValueGuard.NonNegativeFinite(right, nameof(right));
        Bottom = LayoutValueGuard.NonNegativeFinite(bottom, nameof(bottom));
    }

    public static readonly LayoutInsets Zero = new(0f);
}

/// <summary>
/// 描述布局结果矩形区域；各坐标与尺寸必须为有限非负数。
/// Describes a resolved layout rectangle; every coordinate and size must be finite and non-negative.
/// </summary>
public readonly struct LayoutRect {
    public float Left { get; }
    public float Top { get; }
    public float Width { get; }
    public float Height { get; }

    public LayoutRect(float left, float top, float width, float height) {
        Left = LayoutValueGuard.NonNegativeFinite(left, nameof(left));
        Top = LayoutValueGuard.NonNegativeFinite(top, nameof(top));
        Width = LayoutValueGuard.NonNegativeFinite(width, nameof(width));
        Height = LayoutValueGuard.NonNegativeFinite(height, nameof(height));
    }

    public LayoutRect Inset(LayoutInsets insets) {
        float width = Math.Max(0f, Width - insets.Left - insets.Right);
        float height = Math.Max(0f, Height - insets.Top - insets.Bottom);
        return new(Left + insets.Left, Top + insets.Top, width, height);
    }
}

/// <summary>
/// 描述节点在网格中的行列位置与跨度。
/// </summary>
internal readonly struct LayoutPlacement {
    public int Row { get; }
    public int Col { get; }
    public int RowSpan { get; }
    public int ColSpan { get; }

    public LayoutPlacement(int row, int col, int rowSpan, int colSpan) {
        Row = row;
        Col = col;
        RowSpan = rowSpan;
        ColSpan = colSpan;
    }
}

internal static class LayoutValueGuard {
    internal static float NonNegativeFinite(float value, string paramName) {
        if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
            throw new ArgumentOutOfRangeException(paramName, value, "Layout values must be finite and non-negative.");
        return value;
    }
}
