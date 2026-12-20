using System;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 配置一次选择器调用，支持锚定控件、初始分页、过滤和选择回调。
/// Configures one picker call with an anchor control, initial tab, filter, and selection callback.
/// </summary>
/// <typeparam name="T">选择结果类型。Selection result type.</typeparam>
public sealed class PickerSelection<T>
{
    private readonly string ownerModGuid;
    private readonly PickerKind kind;
    private Component? anchor;
    private Vector2? position;
    private string? tabId;
    private int vanillaPage;
    private bool showLocked;
    private bool draggable;
    private Func<T, bool>? filter;
    private Action<T?>? onSelected;

    internal PickerSelection(string ownerModGuid, PickerKind kind)
    {
        this.ownerModGuid = ownerModGuid;
        this.kind = kind;
    }

    /// <summary>把选择器锚定到按钮或控件，用于定位弹窗并识别归属窗口。Anchors the picker to a button or control for popup placement and owner-window tracking.</summary>
    /// <param name="anchor">锚定控件。Anchor control.</param>
    /// <returns>当前配置对象。Current selection builder.</returns>
    public PickerSelection<T> Anchor(Component anchor)
    {
        this.anchor = anchor ?? throw new ArgumentNullException(nameof(anchor));
        return this;
    }

    /// <summary>指定弹窗在父节点中的位置，锚点仍用于跟踪窗口。Overrides popup position in the parent while retaining anchor lifetime tracking.</summary>
    public PickerSelection<T> Position(Vector2 position)
    {
        if (float.IsNaN(position.x) || float.IsInfinity(position.x) || float.IsNaN(position.y) || float.IsInfinity(position.y))
            throw new ArgumentOutOfRangeException(nameof(position));
        this.position = position;
        return this;
    }

    /// <summary>设置选择器打开时的初始分页 ID，取自已注册分页。Sets the initial tab id used when the picker opens, resolved from registered tabs.</summary>
    /// <param name="tabId">已注册分页 ID。Registered tab id.</param>
    /// <returns>当前配置对象。Current selection builder.</returns>
    public PickerSelection<T> InitialTab(string tabId)
    {
        this.tabId = tabId;
        vanillaPage = 0;
        return this;
    }

    /// <summary>选择原版第 1 或第 2 页，最后一次设置生效。Selects vanilla page 1 or 2, replacing any earlier initial tab.</summary>
    public PickerSelection<T> InitialTab(int page)
    {
        if (page != 1 && page != 2) throw new ArgumentOutOfRangeException(nameof(page));
        tabId = null;
        vanillaPage = page;
        return this;
    }

    /// <summary>显示未解锁项，仍应用作者筛选和配方限制。Includes locked entries while retaining author filters and recipe restrictions.</summary>
    public PickerSelection<T> ShowLocked(bool enabled = true)
    {
        showLocked = enabled;
        return this;
    }

    /// <summary>允许拖动本次弹窗，默认关闭。Enables dragging for this popup only, off by default.</summary>
    public PickerSelection<T> Draggable(bool enabled = true)
    {
        draggable = enabled;
        return this;
    }

    /// <summary>设置候选过滤谓词，网格刷新和结果兜底都会使用它。Sets the candidate filter predicate used by grid refresh and the final result check.</summary>
    /// <param name="filter">过滤谓词。Filter predicate.</param>
    /// <returns>当前配置对象。Current selection builder.</returns>
    public PickerSelection<T> Filter(Func<T, bool> filter)
    {
        this.filter = filter ?? throw new ArgumentNullException(nameof(filter));
        return this;
    }

    /// <summary>设置选择结果回调，取消、关闭或异常时收到 null。Sets the selection callback, which receives null on cancel, close, or error.</summary>
    /// <param name="onSelected">选择结果回调。Selection callback.</param>
    /// <returns>当前配置对象。Current selection builder.</returns>
    public PickerSelection<T> OnSelected(Action<T?> onSelected)
    {
        this.onSelected = onSelected ?? throw new ArgumentNullException(nameof(onSelected));
        return this;
    }

    /// <summary>按当前配置打开选择器，归属窗口关闭时销毁会话，切换分页时取消会话。Opens the picker with the current configuration; an owner window close tears the session down and a tab switch cancels it.</summary>
    public void Open() => OpenCancelable();

    /// <summary>打开选择器并返回仅能取消本次调用的句柄。Opens the picker and returns a handle that can cancel only this call.</summary>
    public PickerHandle OpenCancelable() => PickerSessionRuntime.Open(ownerModGuid, kind, anchor, position, tabId, vanillaPage,
        showLocked, draggable, filter, onSelected);
}
