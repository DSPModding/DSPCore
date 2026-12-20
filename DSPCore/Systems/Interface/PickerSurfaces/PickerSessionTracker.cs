using System;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 一次选择器会话的结束原因。
/// Reason a picker session ended.
/// </summary>
internal enum PickerSessionEnd
{
    /// <summary>会话仍在进行或本次调用没有结束会话。Session is still running or nothing ended.</summary>
    None,

    /// <summary>玩家选中了有效对象。Player selected a valid object.</summary>
    Selected,

    /// <summary>玩家关闭或取消选择。Player closed or cancelled the picker.</summary>
    Closed,

    /// <summary>归属父窗口已关闭，会话连同弹窗一起销毁。Owning window closed, so the session and popup are torn down.</summary>
    OwnerClosed,

    /// <summary>归属窗口切换分页，待定选择被取消。Owning window switched tabs, so the pending selection is cancelled.</summary>
    TabSwitched,

    /// <summary>同类选择器被新会话顶替。A newer session of the same kind superseded this one.</summary>
    Superseded
}

/// <summary>
/// 单个选择器槽位的会话状态，只保存归属标识和结束规则。
/// Session state for one picker slot; it stores only ownership tokens and end rules.
/// </summary>
internal sealed class PickerSessionState
{
    internal bool Active { get; private set; }

    internal bool Closing { get; set; }

    internal ManualBehaviour? Picker { get; private set; }

    internal bool ShowLocked { get; private set; }

    internal Func<object, bool>? Filter { get; private set; }

    internal PickerKind Kind { get; private set; }

    internal object? Owner { get; private set; }

    internal object? Anchor { get; private set; }

    internal string? TabId { get; private set; }

    internal int InitialPage { get; private set; }

    internal PickerHandle? Handle { get; private set; }

    internal PickerSessionEnd Begin(PickerKind kind, object? owner, object? anchor, string? tabId, int page,
        PickerHandle? handle = null, ManualBehaviour? picker = null, bool showLocked = false, Func<object, bool>? filter = null)
    {
        var previous = Active ? PickerSessionEnd.Superseded : PickerSessionEnd.None;
        Handle?.Release();
        Handle = handle;
        Picker = picker;
        ShowLocked = showLocked;
        Filter = filter;
        Active = true;
        Kind = kind;
        Owner = owner;
        Anchor = anchor;
        TabId = tabId;
        InitialPage = page < 0 ? 0 : page;
        return previous;
    }

    internal PickerSessionEnd Observe(bool ownerAlive, bool anchorAlive)
    {
        if (!Active)
        {
            return PickerSessionEnd.None;
        }

        if (ownerAlive && (Anchor == null || anchorAlive)) return PickerSessionEnd.None;
        var reason = ownerAlive ? PickerSessionEnd.TabSwitched : PickerSessionEnd.OwnerClosed;
        // Cancellation can open a replacement, so do not clear this slot after the callback.
        if (Handle != null) Handle.Cancel();
        else Clear();
        return reason;
    }

    internal PickerSessionEnd Complete(bool selected)
    {
        if (!Active)
        {
            return PickerSessionEnd.None;
        }

        Clear();
        return selected ? PickerSessionEnd.Selected : PickerSessionEnd.Closed;
    }

    internal void Clear()
    {
        Handle?.Release();
        Handle = null;
        Picker = null;
        ShowLocked = false;
        Filter = null;
        Active = false;
        Kind = default;
        Owner = null;
        Anchor = null;
        TabId = null;
        InitialPage = 0;
    }
}

/// <summary>
/// 按选择器类型保存当前会话，供运行时在每帧检查归属。
/// Keeps the current session per picker kind so the runtime can check ownership each frame.
/// </summary>
internal sealed class PickerSessionTracker
{
    internal static Transform? ResolveOwnerRoot(Component? anchor)
    {
        if (anchor == null) return null;
        var cursor = anchor.transform;
        while (cursor.GetComponent<UiWindow>() == null && cursor.parent != null && cursor.parent.GetComponent<Canvas>() == null)
            cursor = cursor.parent;
        return cursor;
    }

    internal PickerSessionState Item { get; } = new();

    internal PickerSessionState Recipe { get; } = new();

    internal PickerSessionState Signal { get; } = new();

    internal bool AnyActive => Item.Active || Recipe.Active || Signal.Active;

    internal PickerSessionState For(PickerKind kind)
    {
        switch (kind)
        {
            case PickerKind.Item:
                return Item;
            case PickerKind.Recipe:
                return Recipe;
            default:
                return Signal;
        }
    }

    internal void Reset()
    {
        Item.Closing = Recipe.Closing = Signal.Closing = false;
        Item.Clear();
        Recipe.Clear();
        Signal.Clear();
    }
}
