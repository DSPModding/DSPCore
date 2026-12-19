using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static class UiButtonCloneCleanup
{
    private static readonly FieldInfo? OnClickField = FindEventField("onClick");
    private static readonly FieldInfo? OnDoubleClickField = FindEventField("onDoubleClick");
    private static readonly FieldInfo? OnRightClickField = FindEventField("onRightClick");
    private static readonly FieldInfo? OnClickEnableField = FindEventField("onClickEnable");
    private static readonly FieldInfo? OnMouseDownField = FindEventField("onMouseDown");

    internal static void Sanitize(GameObject root)
    {
        if (root == null) return;

        StripLocalizers(root);

        var button = root.GetComponent<Button>();
        if (button != null) button.onClick = new Button.ButtonClickedEvent();

        var uiButton = root.GetComponent<UIButton>();
        if (uiButton == null) return;

        uiButton.button = button;
        uiButton.eventReceiver = null;
        uiButton.data = 0;
        ClearEvent(uiButton, OnClickField);
        ClearEvent(uiButton, OnDoubleClickField);
        ClearEvent(uiButton, OnRightClickField);
        ClearEvent(uiButton, OnClickEnableField);
        ClearEvent(uiButton, OnMouseDownField);
    }

    internal static void StripLocalizers(GameObject root)
    {
        if (root == null) return;

        var localizers = root.GetComponentsInChildren<Localizer>(true);
        for (var i = 0; i < localizers.Length; i++)
        {
            var localizer = localizers[i];
            if (localizer != null) Object.DestroyImmediate(localizer);
        }
    }

    private static FieldInfo? FindEventField(string name)
    {
        return typeof(UIButton).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }

    private static void ClearEvent(UIButton uiButton, FieldInfo? field)
    {
        if (field != null) field.SetValue(uiButton, null);
    }
}
