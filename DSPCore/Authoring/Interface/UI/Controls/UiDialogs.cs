#nullable enable
using System;

namespace DSPCore;

/// <summary>提供共享确认弹窗。Provides a shared confirmation dialog.</summary>
public static class UiDialogs
{
    /// <summary>显示双按钮确认框，关闭或替换时取消当前请求。Shows a two-button confirmation and cancels it on close or replacement.</summary>
    public static UiDialogWindow Confirm(string title, string message, Action onConfirm, Action? onCancel = null,
        string? confirmText = null, string? cancelText = null)
    {
        if (onConfirm == null) throw new ArgumentNullException(nameof(onConfirm));
        return UiDialogWindow.ShowConfirm(title, message, onConfirm, onCancel, confirmText,
            string.IsNullOrWhiteSpace(cancelText) ? null : cancelText);
    }
}

/// <summary>显示原版即时提示。Shows vanilla realtime tips.</summary>
public static class UiTips
{
    /// <summary>按当前语言显示一次原版即时提示。Shows a vanilla notification in the current language.</summary>
    public static void Popup(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        UIRealtimeTip.Popup(UiControlLocalization.Translate(message), false, 0);
    }
}
