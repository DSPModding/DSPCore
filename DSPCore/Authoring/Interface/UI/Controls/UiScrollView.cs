#nullable enable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

public static partial class Ui
{
    /// <summary>创建带裁剪和自动隐藏滚动条的可变高度内容区。Creates a clipped, resizable content area with an auto-hiding scrollbar.</summary>
    public static UiScrollView ScrollView(RectTransform parent, float left, float top, float width, float height,
        float contentHeight = 0f, string objectName = "scroll-view")
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        UiPagingValidation.RequireFinite(left, nameof(left));
        UiPagingValidation.RequireFinite(top, nameof(top));
        UiPagingValidation.RequirePositiveFinite(width, nameof(width));
        UiPagingValidation.RequirePositiveFinite(height, nameof(height));
        UiScrollView.ValidateHeight(contentHeight);
        return new UiScrollView(UiPageLayout.CreateScrollableArea(parent, left, top, width, height,
            contentHeight, objectName));
    }
}

/// <summary>保留可见位置的纵向滚动区。A vertical scroll view that preserves the visible offset.</summary>
public sealed class UiScrollView
{
    private readonly ScrollRect scroll;

    internal UiScrollView(RectTransform content)
    {
        Content = content;
        Root = (RectTransform)content.parent!.parent!;
        scroll = Root.GetComponent<ScrollRect>()!;
    }

    /// <summary>滚动区根节点。The scroll view root.</summary>
    public RectTransform Root { get; }
    /// <summary>放置可滚动子控件的内容节点。The content parent for scrolling controls.</summary>
    public RectTransform Content { get; }

    internal static void ValidateHeight(float contentHeight)
    {
        UiPagingValidation.RequireFinite(contentHeight, nameof(contentHeight));
        if (contentHeight < 0f) throw new ArgumentOutOfRangeException(nameof(contentHeight));
    }

    /// <summary>按内容高度更新滚动范围并限制当前偏移量。Updates the content extent and clamps the current scroll offset.</summary>
    public void SetContentHeight(float contentHeight)
    {
        ValidateHeight(contentHeight);
        float viewport = Root.rect.height;
        float height = Math.Max(viewport, contentHeight);
        var position = Content.anchoredPosition;
        float offset = Math.Max(0f, Math.Min(position.y, height - viewport));
        if (Content.sizeDelta.y == height && position.y == offset) return;
        scroll.StopMovement();
        Content.sizeDelta = new Vector2(Content.sizeDelta.x, height);
        Content.anchoredPosition = new Vector2(position.x, offset);
    }

    /// <summary>停止惯性滚动并回到顶部。Stops inertia and returns to the top.</summary>
    public void ScrollToTop()
    {
        scroll.StopMovement();
        UiPageLayout.ScrollToTop(Content);
    }
}
