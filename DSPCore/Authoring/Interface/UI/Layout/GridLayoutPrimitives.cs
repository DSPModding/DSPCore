#nullable disable
using System;

namespace DSPCore;

/// <summary>标识网格轨道的尺寸单位。Identifies the unit of a grid track.</summary>
internal enum LayoutTrackKind {
    /// <summary>按剩余空间权重分配。Shares remaining space by weight.</summary>
    Fr,
    /// <summary>固定像素。Uses a fixed pixel size.</summary>
    Px,
}

/// <summary>
/// 描述网格行列轨道的单位与数值；数值必须为有限非负数。
/// Describes the unit and value of a grid row/column track; values must be finite and non-negative.
/// </summary>
public readonly struct LayoutTrack {
    /// <summary>获取尺寸单位。Gets the sizing unit.</summary>
    internal LayoutTrackKind Kind { get; }
    /// <summary>获取像素数或空间权重。Gets the pixel size or fractional weight.</summary>
    public float Value { get; }

    /// <summary>使用非负有限数值创建轨道。Creates a track with a finite nonnegative size.</summary>
    internal LayoutTrack(LayoutTrackKind kind, float value) {
        if (kind != LayoutTrackKind.Fr && kind != LayoutTrackKind.Px)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Layout track kind must be Fr or Px.");
        Kind = kind;
        Value = LayoutValueGuard.NonNegativeFinite(value, nameof(value));
    }

    /// <summary>创建按权重分配剩余空间的轨道。Creates a weighted track sharing the remaining space.</summary>
    internal static LayoutTrack Fr(float value) {
        return new(LayoutTrackKind.Fr, value);
    }

    /// <summary>创建固定像素轨道。Creates a fixed pixel track.</summary>
    internal static LayoutTrack Px(float value) {
        return new(LayoutTrackKind.Px, value);
    }

    /// <summary>将数值转换为相对权重轨道。Converts a number to a fractional track.</summary>
    public static implicit operator LayoutTrack(int value) {
        return Fr(value);
    }

    /// <summary>将数值转换为相对权重轨道。Converts a number to a fractional track.</summary>
    public static implicit operator LayoutTrack(float value) {
        return Fr(value);
    }
}

/// <summary>
/// 描述布局四边内边距；各边必须为有限非负数。
/// Describes layout padding on all four sides; every edge must be finite and non-negative.
/// </summary>
internal readonly struct LayoutInsets {
    /// <summary>获取左侧偏移量。Gets the left offset.</summary>
    public float Left { get; }
    /// <summary>获取顶部偏移量。Gets the top offset.</summary>
    public float Top { get; }
    /// <summary>获取右侧偏移量。Gets the right offset.</summary>
    public float Right { get; }
    /// <summary>获取底部偏移量。Gets the bottom offset.</summary>
    public float Bottom { get; }

    /// <summary>按给定距离创建四边边距。Creates edge insets from the specified distances.</summary>
    internal LayoutInsets(float all) : this(all, all, all, all) { }

    /// <summary>按给定距离创建四边边距。Creates edge insets from the specified distances.</summary>
    internal LayoutInsets(float horizontal, float vertical) : this(horizontal, vertical, horizontal, vertical) { }

    /// <summary>按给定距离创建四边边距。Creates edge insets from the specified distances.</summary>
    internal LayoutInsets(float left, float top, float right, float bottom) {
        Left = LayoutValueGuard.NonNegativeFinite(left, nameof(left));
        Top = LayoutValueGuard.NonNegativeFinite(top, nameof(top));
        Right = LayoutValueGuard.NonNegativeFinite(right, nameof(right));
        Bottom = LayoutValueGuard.NonNegativeFinite(bottom, nameof(bottom));
    }

    /// <summary>所有边距均为零。Provides zero insets on all sides.</summary>
    internal static readonly LayoutInsets Zero = new(0f);
}

/// <summary>
/// 描述布局结果矩形区域；各坐标与尺寸必须为有限非负数。
/// Describes a resolved layout rectangle; every coordinate and size must be finite and non-negative.
/// </summary>
internal readonly struct LayoutRect {
    /// <summary>获取左侧偏移量。Gets the left offset.</summary>
    public float Left { get; }
    /// <summary>获取顶部偏移量。Gets the top offset.</summary>
    public float Top { get; }
    /// <summary>获取矩形宽度。Gets the rectangle width.</summary>
    public float Width { get; }
    /// <summary>获取矩形高度。Gets the rectangle height.</summary>
    public float Height { get; }

    /// <summary>创建位置和尺寸均为非负有限值的矩形。Creates a rectangle with finite nonnegative coordinates and dimensions.</summary>
    public LayoutRect(float left, float top, float width, float height) {
        Left = LayoutValueGuard.NonNegativeFinite(left, nameof(left));
        Top = LayoutValueGuard.NonNegativeFinite(top, nameof(top));
        Width = LayoutValueGuard.NonNegativeFinite(width, nameof(width));
        Height = LayoutValueGuard.NonNegativeFinite(height, nameof(height));
    }

    /// <summary>扣除四边距离并将最小尺寸限制为零。Insets the rectangle and clamps its dimensions at zero.</summary>
    public LayoutRect Inset(LayoutInsets insets) {
        float width = Math.Max(0f, Width - insets.Left - insets.Right);
        float height = Math.Max(0f, Height - insets.Top - insets.Bottom);
        return new(Left + insets.Left, Top + insets.Top, width, height);
    }
}

/// <summary>
/// 描述节点在网格中的行列位置与跨度。
/// Describes the grid cell and span occupied by a node.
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
