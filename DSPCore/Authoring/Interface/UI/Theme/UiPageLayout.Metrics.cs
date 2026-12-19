#nullable disable
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiStyle;

namespace DSPCore;

public static partial class UiPageLayout
{
    /// <summary>
    /// 更新进度条填充图像的填充比例（0 到 1）；NaN 时忽略本次更新。
    /// Updates the fill ratio (0 to 1) of a progress bar fill Image; NaN leaves the current fill unchanged.
    /// </summary>
    public static void SetProgress(Image fillImage, float progress) {
        if (fillImage == null || float.IsNaN(progress)) {
            return;
        }
        float clamped = Mathf.Clamp01(progress);
        if (float.IsNaN(clamped)) {
            return;
        }
        RectTransform fillRect = fillImage.rectTransform;
        fillRect.anchorMax = new Vector2(clamped, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// 约定区块顶部 28px 为标题带：标题文字 + 底部 1px 分隔线；宽度按父节点实际矩形计算以兼容拉伸容器。
    /// Adds a 28px section title header with a bottom 1px separator line; width uses the parent's resolved rect so stretched containers do not collapse.
    /// </summary>
    public static Text AddCardHeader(UiWindow wnd, RectTransform parent, string title,
        string objectName = "card-header",
        float left = CardPaddingLeft, float right = CardPaddingRight) {
        Text text = UiWindow.AddText(left, 4f, parent, title, CardTitleFontSize, $"{objectName}-title");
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
