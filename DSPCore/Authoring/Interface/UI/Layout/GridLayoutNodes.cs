#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

/// <summary>描述网格中的一个节点。Describes a node in a grid.</summary>
public abstract class LayoutNode {
    internal LayoutNode(string name) => ObjectName = name;
    internal (int row, int col)? Position { get; set; }
    internal (int rows, int cols) Extent { get; set; } = (1, 1);
    internal LayoutInsets OuterInsets { get; set; }
    internal LayoutInsets InnerInsets { get; set; }
    internal string ObjectName { get; set; }

    internal LayoutPlacement ResolvePlacement() {
        var position = Position ?? throw new InvalidOperationException($"{ObjectName} requires At(row, col).");
        return new(position.row, position.col, Extent.rows, Extent.cols);
    }

    internal abstract RectTransform Build(UiWindow wnd, RectTransform parent, LayoutRect rect);
}

/// <summary>按行列轨道排布子节点的网格。Arranges child nodes along row and column tracks.</summary>
public sealed class LayoutGrid : LayoutNode {
    internal LayoutGrid(string name) : base(name) { }
    internal IReadOnlyList<LayoutTrack> Rows { get; set; } = Array.Empty<LayoutTrack>();
    internal IReadOnlyList<LayoutTrack> Cols { get; set; } = Array.Empty<LayoutTrack>();
    internal float RowGap { get; set; }
    internal float ColumnGap { get; set; }
    internal IReadOnlyList<LayoutNode> Children { get; set; } = Array.Empty<LayoutNode>();
    internal float ContentHeight { get; set; }
    internal float AccentInset { get; set; }
    internal Func<RectTransform, LayoutRect, string, RectTransform> RootFactory { get; set; }
    private Action<RectTransform> built;

    /// <summary>在网格容器就绪、子节点构建前依次调用回调。Calls each registered handler once the container is ready, before building children.</summary>
    public LayoutGrid OnBuilt(Action<RectTransform> callback) {
        built += callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    internal void BuildContent(UiWindow wnd, RectTransform root, LayoutRect rect) {
        built?.Invoke(root);
        var padding = InnerInsets;
        if (AccentInset > 0f) padding = new(padding.Left + AccentInset, padding.Top, padding.Right, padding.Bottom);
        GridLayoutRuntime.BuildChildren(wnd, root, rect.Inset(padding), Rows, Cols, RowGap, ColumnGap, Children);
    }

    internal override RectTransform Build(UiWindow wnd, RectTransform parent, LayoutRect rect) {
        var outer = rect.Inset(OuterInsets);
        var root = RootFactory != null
            ? RootFactory(parent, outer, ObjectName)
            : GridLayoutRuntime.CreateContainerRect(ObjectName, parent, outer);
        BuildContent(wnd, root, new LayoutRect(0f, 0f, root.rect.width, ContentHeight > 0f ? ContentHeight : outer.Height));
        return root;
    }
}

/// <summary>构建单个控件并向回调提供对应类型。Builds a control and passes its typed result to registered handlers.</summary>
public sealed class LayoutLeaf<T> : LayoutNode {
    private readonly Func<UiWindow, RectTransform, string, T> build;
    private Action<T> built;

    internal LayoutLeaf(string name, Func<UiWindow, RectTransform, string, T> build) : base(name) => this.build = build;

    /// <summary>控件创建后依次调用已登记的回调。Invokes registered handlers in order after creating the control.</summary>
    public LayoutLeaf<T> OnBuilt(Action<T> callback) {
        built += callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    internal override RectTransform Build(UiWindow wnd, RectTransform parent, LayoutRect rect) {
        var outer = rect.Inset(OuterInsets);
        var root = GridLayoutRuntime.CreateContainerRect(ObjectName, parent, outer);
        var content = InnerInsets.Equals(LayoutInsets.Zero)
            ? root
            : GridLayoutRuntime.CreateContainerRect($"{ObjectName}-content", root,
                new LayoutRect(0f, 0f, outer.Width, outer.Height).Inset(InnerInsets));
        var control = build(wnd, content, ObjectName);
        built?.Invoke(control);
        return root;
    }
}
