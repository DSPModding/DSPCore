#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 可动态更新填充比例和颜色的圆角横向进度条控件。
/// Rounded horizontal progress bar control with dynamic progress and fill color updates.
/// </summary>
public sealed class UiProgressBar : MonoBehaviour
{
    private float _progress;

    /// <summary>
    /// 进度条外框 RectTransform。
    /// Track RectTransform of the progress bar.
    /// </summary>
    public RectTransform RectTrans { get; private set; }

    /// <summary>
    /// 进度条底轨图像。
    /// Track background image.
    /// </summary>
    public Image TrackImage { get; private set; }

    /// <summary>
    /// 进度条填充图像。
    /// Progress fill image.
    /// </summary>
    public Image FillImage { get; private set; }

    /// <summary>
    /// 当前进度比例（0 到 1）。
    /// Current progress ratio clamped between 0 and 1.
    /// </summary>
    public float Progress
    {
        get => FillImage != null ? FillImage.rectTransform.anchorMax.x : _progress;
        set => SetProgress(value);
    }

    /// <summary>
    /// 创建一个原版风格的直角横向进度条控件。
    /// Creates a sharp vanilla-style horizontal progress bar control.
    /// </summary>
    public static UiProgressBar CreateProgressBar(RectTransform parent, string objectName, float left, float top,
        float width, float height, Color? fillColor = null, Color? trackColor = null)
    {
        var trackObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(UiProgressBar));
        RectTransform trackRect = trackObject.GetComponent<RectTransform>();
        NormalizeRectWithTopLeft(trackRect, left, top, parent);
        trackRect.sizeDelta = new Vector2(width, height);

        Image trackImage = trackObject.GetComponent<Image>();
        trackImage.sprite = null;
        trackImage.color = trackColor ?? UiPageLayout.ProgressTrackColor;
        trackImage.raycastTarget = false;

        var fillObject = new GameObject($"{objectName}-fill", typeof(RectTransform), typeof(Image));
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.SetParent(trackRect, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fillRect.localScale = Vector3.one;

        Image fillImage = fillObject.GetComponent<Image>();
        fillImage.sprite = null;
        fillImage.color = fillColor ?? UiPageLayout.ProgressFillColor;
        fillImage.raycastTarget = false;

        var bar = trackObject.GetComponent<UiProgressBar>();
        bar.RectTrans = trackRect;
        bar.TrackImage = trackImage;
        bar.FillImage = fillImage;
        return bar;
    }

    /// <summary>
    /// 更新进度条填充比例，非有限数会抛出参数越界异常。
    /// Sets the fill ratio; non-finite values throw an argument out-of-range exception.
    /// </summary>
    public void SetProgress(float progress)
    {
        if (float.IsNaN(progress) || float.IsInfinity(progress))
        {
            throw new ArgumentOutOfRangeException(nameof(progress), "Progress must be finite.");
        }

        _progress = Mathf.Clamp01(progress);
        if (FillImage == null)
        {
            return;
        }

        RectTransform fillRect = FillImage.rectTransform;
        fillRect.anchorMax = new Vector2(_progress, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// 更新进度条填充颜色。
    /// Updates the progress bar fill color.
    /// </summary>
    public void SetFillColor(Color color)
    {
        if (FillImage != null)
        {
            FillImage.color = color;
        }
    }
}
