#nullable enable
using System;

namespace DSPCore;

/// <summary>显示共享消息、确认及输入弹窗。Shows shared messages, confirmations and input dialogs.</summary>
public static class UiDialogs
{
    /// <summary>显示带确认按钮的消息。Shows a message with a confirmation button.</summary>
    public static UiDialogWindow Message(string title, string message, Action? onConfirm = null, string? confirmText = null) =>
        UiDialogWindow.ShowMessage(title, message, confirmText, onConfirm);

    /// <summary>显示双按钮确认框，关闭或替换时取消当前请求。Shows a two-button confirmation and cancels it on close or replacement.</summary>
    public static UiDialogWindow Confirm(string title, string message, Action onConfirm, Action? onCancel = null,
        (string Confirm, string Cancel)? labels = null)
    {
        if (onConfirm == null) throw new ArgumentNullException(nameof(onConfirm));
        return UiDialogWindow.ShowConfirm(title, message, onConfirm, onCancel, labels?.Confirm,
            string.IsNullOrWhiteSpace(labels?.Cancel) ? null : labels?.Cancel);
    }

    /// <summary>显示输入弹窗，将确认的文本传给回调。Shows an input prompt and forwards the confirmed text.</summary>
    public static UiDialogWindow Input(string title, string message, string initialValue, Action<string> onConfirm,
        Action? onCancel = null, (string Confirm, string Cancel)? labels = null)
    {
        if (onConfirm == null) throw new ArgumentNullException(nameof(onConfirm));
        return UiDialogWindow.ShowInput(title, message, initialValue, onConfirm, onCancel, labels?.Confirm, labels?.Cancel);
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
