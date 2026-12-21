#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 开箱即用的紧凑型提示、确认与文本输入弹窗模板。
/// Ready-to-use compact modal window template for messages, confirmations, and text input prompts.
/// </summary>
public class UiDialogWindow : UiWindow
{
    private const float DialogWidth = 480f;
    private const float MessageHeight = 230f;
    private const float InputHeight = 276f;

    private static UiDialogWindow sharedInstance;

    private RectTransform bodyRoot;
    private string messageText = string.Empty;
    private string confirmLabel = string.Empty;
    private string cancelLabel = string.Empty;
    private Text messageLabel;
    private UIButton confirmButton;
    private UIButton cancelButton;
    private bool showInputField;
    private string initialInput = string.Empty;
    private Action<string> onConfirmAction;
    private Action onCancelAction;
    private InputField activeInput;
    private int revision;

    /// <summary>
    /// 弹出单按钮提示框。
    /// Shows a single-button message dialog.
    /// </summary>
    internal static UiDialogWindow ShowMessage(string title, string message, string confirmText = null, Action onConfirm = null)
    {
        var dialog = GetOrCreateShared();
        dialog.Configure(title, message, confirmText, string.Empty, false, string.Empty, _ => onConfirm?.Invoke(), null);
        return dialog;
    }

    /// <summary>
    /// 弹出双按钮确认框。
    /// Shows a two-button confirmation dialog.
    /// </summary>
    internal static UiDialogWindow ShowConfirm(string title, string message, Action onConfirm, Action onCancel = null,
        string confirmText = null, string cancelText = null)
    {
        var dialog = GetOrCreateShared();
        dialog.Configure(title, message, confirmText, cancelText, false, string.Empty, _ => onConfirm?.Invoke(), onCancel);
        return dialog;
    }

    /// <summary>
    /// 弹出带文本输入框的确认框。
    /// Shows a text-input prompt dialog with confirm and cancel buttons.
    /// </summary>
    internal static UiDialogWindow ShowInput(string title, string message, string initialValue, Action<string> onConfirm,
        Action onCancel = null, string confirmText = null, string cancelText = null)
    {
        var dialog = GetOrCreateShared();
        dialog.Configure(title, message, confirmText, cancelText, true, initialValue ?? string.Empty, onConfirm, onCancel);
        return dialog;
    }

    private static UiDialogWindow GetOrCreateShared()
    {
        if (sharedInstance != null) return sharedInstance;
        sharedInstance = UiWindowManager.CreateWindow<UiDialogWindow>("dspcore-ui-dialog", string.Empty);
        return sharedInstance;
    }

    private void Configure(string title, string message, string confirmText, string cancelText, bool hasInput,
        string inputValue, Action<string> onConfirm, Action onCancel)
    {
        int request = ++revision;
        if (active) Close();
        if (request != revision || destroyed) return;
        SetTitle(title ?? string.Empty);
        messageText = message ?? string.Empty;
        confirmLabel = confirmText;
        cancelLabel = cancelText;
        showInputField = hasInput;
        initialInput = inputValue ?? string.Empty;
        onConfirmAction = onConfirm;
        onCancelAction = onCancel;
        Open();
    }

    /// <summary>创建窗口使用的界面节点。Creates the window's UI nodes.</summary>
    protected override void _OnCreate()
    {
        base._OnCreate();
        var root = GetComponent<RectTransform>();
        bodyRoot = new GameObject("dialog-body", typeof(RectTransform)).GetComponent<RectTransform>();
        bodyRoot.SetParent(root, false);
        bodyRoot.anchorMin = new Vector2(0f, 1f);
        bodyRoot.anchorMax = new Vector2(0f, 1f);
        bodyRoot.pivot = new Vector2(0f, 1f);
        bodyRoot.anchoredPosition = new Vector2(24f, -54f);
        UiLocalizationWatcher.Attach(root, RefreshLabels);
    }

    /// <summary>打开窗口时刷新内容。Refreshes the contents when the window opens.</summary>
    protected override void _OnOpen()
    {
        float height = showInputField ? InputHeight : MessageHeight;
        var trans = GetComponent<RectTransform>();
        trans.anchorMin = new Vector2(0.5f, 0.5f);
        trans.anchorMax = new Vector2(0.5f, 0.5f);
        trans.pivot = new Vector2(0.5f, 0.5f);
        trans.anchoredPosition = Vector2.zero;
        trans.sizeDelta = new Vector2(DialogWidth, height);
        if (bodyRoot != null)
        {
            bodyRoot.sizeDelta = new Vector2(DialogWidth - 48f, height - 74f);
        }
        RebuildBody();
    }

    /// <summary>关闭窗口时清理当前会话。Ends the active session when the window closes.</summary>
    protected override void _OnClose()
    {
        var cancel = onCancelAction;
        onConfirmAction = null;
        onCancelAction = null;
        base._OnClose();
        if (cancel == null) return;
        try { cancel(); }
        catch (Exception ex) { DspCore.Logger?.LogError("DSPCore dialog cancel callback failed: " + ex); }
    }

    /// <summary>销毁窗口时清理引用。Releases references when the window is destroyed.</summary>
    protected override void _OnDestroy()
    {
        if (sharedInstance == this) sharedInstance = null;
        onConfirmAction = null;
        onCancelAction = null;
        base._OnDestroy();
    }

    private void RefreshLabels()
    {
        if (messageLabel == null) return;
        messageLabel.text = UiControlLocalization.Translate(messageText);
        if (confirmButton != null) confirmButton.SetText(string.IsNullOrWhiteSpace(confirmLabel)
            ? UiLabels.Confirm : ModResources.Translate(confirmLabel, fallback: confirmLabel));
        if (cancelButton != null) cancelButton.SetText(cancelLabel == null
            ? UiLabels.Cancel : ModResources.Translate(cancelLabel, fallback: cancelLabel));
    }

    private void RebuildBody()
    {
        if (bodyRoot == null) return;
        for (int i = bodyRoot.childCount - 1; i >= 0; i--)
        {
            var child = bodyRoot.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        activeInput = null;

        float width = bodyRoot.sizeDelta.x;
        float height = bodyRoot.sizeDelta.y;
        float messageHeight = showInputField ? height - 104f : height - 58f;
        messageLabel = UiPageLayout.AddCenteredText(bodyRoot, string.Empty,
            UiPageLayout.BodyFontSize, UiTextTone.Body, TextAnchor.UpperLeft, 0f, 4f, width, Math.Max(48f, messageHeight),
            "dialog-message", wrap: true);

        if (showInputField)
        {
            activeInput = AddInputField(bodyRoot, 0f, height - 74f, initialInput, fontSize: UiPageLayout.BodyFontSize, objName: "dialog-input");
            if (activeInput != null)
            {
                var rect = activeInput.GetComponent<RectTransform>();
                if (rect != null) rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
        }

        int shown = revision;
        float buttonY = height - 22f;
        const float btnWidth = 112f;
        cancelButton = null;
        if (cancelLabel == null || !string.IsNullOrWhiteSpace(cancelLabel))
        {
            cancelButton = AddButton(bodyRoot, width - btnWidth * 2f - 12f, buttonY, string.Empty, () =>
            {
                if (shown == revision && active) Close();
            }, btnWidth, UiPageLayout.BodyFontSize, "dialog-cancel");
        }

        confirmButton = AddButton(bodyRoot, width - btnWidth, buttonY, string.Empty, () =>
        {
            if (shown != revision || !active) return;
            string value = activeInput != null ? activeInput.text : string.Empty;
            var callback = onConfirmAction;
            onConfirmAction = null;
            onCancelAction = null;
            Close();
            callback?.Invoke(value);
        }, btnWidth, UiPageLayout.BodyFontSize, "dialog-confirm");
        RefreshLabels();
    }
}
