using System;

namespace DSPCore;

/// <summary>标识一次选择器调用，包括等待关闭回调结束的调用。Identifies a single picker call, including a deferred open.</summary>
public sealed class PickerHandle
{
    internal PickerHandle() { }

    internal Action? OnCancel { private get; set; }
    internal Action? OnRelease { private get; set; }

    /// <summary>此调用是否仍在等待选择。Whether this call is still awaiting a selection.</summary>
    public bool IsPending { get; private set; } = true;

    /// <summary>在 UI 线程取消本次调用，重复取消无效。Cancels this call once on the UI thread.</summary>
    public void Cancel()
    {
        if (!IsPending) return;
        var cancel = OnCancel;
        Release();
        cancel?.Invoke();
    }

    internal void Release()
    {
        IsPending = false;
        OnCancel = null;
        var release = OnRelease;
        OnRelease = null;
        release?.Invoke();
    }
}
