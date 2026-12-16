#nullable enable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 分页控件共用的按钮、文本与图标辅助。
/// Shared button, text, and icon helpers for the paging controls.
/// </summary>
internal static class UiPagingWidgets
{
    /// <summary>
    /// 可点击卡片按钮的引用集合。
    /// References of a clickable card button.
    /// </summary>
    internal readonly struct ButtonRefs
    {
        internal ButtonRefs(RectTransform root, UiFlatButton button, Text label)
        {
            Root = root;
            Button = button;
            Label = label;
        }

        internal RectTransform Root { get; }

        internal UiFlatButton Button { get; }

        internal Text Label { get; }
    }

    /// <summary>
    /// 创建带圆角卡片底和整块点击区的按钮。
    /// Creates a button with a rounded card background and a full-area click surface.
    /// </summary>
    internal static ButtonRefs CreateButton(RectTransform parent, string objectName, float left, float top, float width,
        float height, Action onClick)
    {
        RectTransform card = UiPageLayout.CreateContentCard(parent, objectName, left, top, width, height);
        UiFlatButton button = UiFlatButton.CreateFlatButton(0f, 0f, card, string.Empty, onClick: _ => onClick());
        UiRectTransformUtils.NormalizeRectWithMargin(button, 0f, 0f, 0f, 0f);
        // 卡片负责圆角与选中描边，扁平按钮只保留点击与文字。
        button.uiButton.transitions = [];
        Image fill = button.GetComponent<Image>();
        if (fill == null) fill = button.gameObject.AddComponent<Image>();
        fill.color = Color.clear;
        fill.raycastTarget = true;
        button.uiButton.button.targetGraphic = card.GetComponent<Image>();
        button.uiButton.button.transition = Selectable.Transition.ColorTint;
        Transform? frame = button.transform.Find("frame");
        if (frame != null) frame.gameObject.SetActive(false);

        Text text = button.labelText != null ? button.labelText : UiWindow.AddText(0f, 0f, button.rectTrans, string.Empty);
        button.labelText = text;
        UiRectTransformUtils.NormalizeRectWithMargin(text, 0f, 0f, 0f, 0f);
        UiTextStyle.Apply(text);
        text.alignment = TextAnchor.MiddleCenter;
        text.supportRichText = true;
        text.raycastTarget = false;
        return new ButtonRefs(card, button, text);
    }

    /// <summary>
    /// 创建不参与点击拦截的方形图标。
    /// Creates a square icon that does not intercept clicks.
    /// </summary>
    internal static Image CreateIcon(RectTransform parent, string objectName, float left, float top, float size)
    {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        UiRectTransformUtils.NormalizeRectWithTopLeft(rect, left, top, parent);
        rect.sizeDelta = new Vector2(size, size);
        Image image = obj.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    /// <summary>
    /// 仅在文本变化时写入，避免重复触发 Unity 文本重建。
    /// Writes text only when it differs, avoiding repeated Unity text rebuilds.
    /// </summary>
    internal static void SetText(Text? text, string? value)
    {
        if (text == null) return;
        string next = value ?? string.Empty;
        if (!string.Equals(text.text, next, StringComparison.Ordinal)) text.text = next;
    }

    /// <summary>
    /// 仅在显隐变化时切换节点。
    /// Toggles a node only when its active state changes.
    /// </summary>
    internal static void SetActive(GameObject? target, bool active)
    {
        if (target != null && target.activeSelf != active) target.gameObject.SetActive(active);
    }

    /// <summary>
    /// 仅在可交互状态变化时写入按钮状态。
    /// Writes button interactability only when it changes.
    /// </summary>
    internal static void SetInteractable(UiFlatButton? button, bool interactable)
    {
        if (button == null || button.uiButton == null) return;
        Button? target = button.uiButton.button;
        if (target != null && target.interactable != interactable) target.interactable = interactable;
    }
}
