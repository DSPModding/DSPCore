#nullable disable
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static partial class UiPageLayout
{
    internal static float SetProgress(Image fillImage, float progress) {
        UiPagingValidation.RequireFinite(progress, nameof(progress));
        float clamped = Mathf.Clamp01(progress);
        if (fillImage == null) return clamped;
        RectTransform fillRect = fillImage.rectTransform;
        fillRect.anchorMax = new Vector2(clamped, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        return clamped;
    }

    /// <summary>
    /// 在区块顶部添加 28 像素高的标题带，底部的 1 像素分隔线适配父节点实际宽度。
    /// Adds a 28 px header with a 1 px separator sized to the resolved parent width.
    /// </summary>
    public static Text AddCardHeader(RectTransform parent, string title,
        string objectName = "card-header",
        float left = CardPaddingLeft, float right = CardPaddingRight) {
        Text text = UiWindow.CreateLabel(left, 4f, parent, title, CardTitleFontSize, $"{objectName}-title");
        text.supportRichText = true;
        text.color = Orange;

        AddHorizontalDivider(parent, left, CardHeaderHeight - 1f, ResolveCardHeaderWidth(parent, left, right),
            CardHeaderSeparatorColor, 1f, $"{objectName}-separator");

        return text;
    }

    private static float ResolveCardHeaderWidth(RectTransform parent, float left, float right) {
        float width = parent.rect.width;
        if (float.IsNaN(width) || float.IsInfinity(width) || width <= 0f) {
            width = parent.sizeDelta.x;
        }
        float remaining = width - left - right;
        if (float.IsNaN(remaining) || float.IsInfinity(remaining) || remaining < 1f) {
            return 1f;
        }
        return remaining;
    }
}
