#nullable disable
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

/// <summary>
/// 可动态更新填充比例和颜色的直角横向进度条控件。
/// Rectangular horizontal progress bar control with dynamic progress and fill color updates.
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
    /// 进度限制在 0 到 1 之间，非有限值会抛出参数越界异常且保留原进度。
    /// Clamps progress to 0–1 and rejects non-finite values without changing the previous fill.
    /// </summary>
    public float Progress
    {
        get => FillImage != null ? FillImage.rectTransform.anchorMax.x : _progress;
        set => _progress = UiPageLayout.SetProgress(FillImage, value);
    }

    /// <summary>
    /// 创建一个原版风格的直角横向进度条控件。
    /// Creates a sharp vanilla-style horizontal progress bar control.
    /// </summary>
    internal static UiProgressBar CreateProgressBar(RectTransform parent, string objectName, float left, float top,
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

public static partial class Ui
{
    /// <summary>从左上角创建可调颜色的水平进度条。Creates a horizontal progress bar at a top-left offset with optional colors.</summary>
    public static UiProgressBar ProgressBar(RectTransform parent, float left, float top, float width, float height,
        Color? fillColor = null, Color? trackColor = null, string objectName = "progress-bar")
    {
        var window = OptionBindingCleanup.FindWindow(parent);
        var bar = UiProgressBar.CreateProgressBar(parent, objectName, left, top, width, height, fillColor, trackColor);
        if (window != null) window.TrackControlBounds(left, top + height / 2f, bar.RectTrans.sizeDelta);
        return bar;
    }
}
