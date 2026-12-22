#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

// UiSlider modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiSlider.cs
/// <summary>在滑轨旁显示数值的滑条。A slider with a value label beside the track.</summary>
internal sealed class UiSideSlider : UiSlider {
    internal static UiSideSlider CreateSlider(RectTransform parent, float x, float y, float value, float minValue,
        float maxValue, string format = "G", float width = 0f, float textWidth = 0f) {
        return (UiSideSlider)UiSlider.CreateSlider(parent, x, y, value, minValue, maxValue, format, width, textWidth);
    }

    /// <summary>在指定位置创建带数值标签的滑条。Creates a slider with a value label at the given position.</summary>
    internal static UiSideSlider CreateSlider(RectTransform parent, float x, float y, float width = 0f,
        float textWidth = 0f) {
        if (!IsFinite(width) || width < 0f) {
            throw new ArgumentOutOfRangeException(nameof(width), "Side slider width must be finite and non-negative.");
        }
        if (!IsFinite(textWidth)) {
            throw new ArgumentOutOfRangeException(nameof(textWidth), "Side slider text width must be finite.");
        }
        var go = Instantiate(UIRoot.instance.uiGame.stationWindow.maxMiningSpeedGroup.gameObject, parent, false);
        //sizeDelta = 240, 20
        go.name = "dspcore-side-slider";
        Destroy(go.transform.Find("label").gameObject);
        Destroy(go.GetComponent<UIButton>());
        go.SetActive(true);
        var sl = go.AddComponent<UiSideSlider>();
        var rect = NormalizeRectWithMidLeft(sl, x, y, parent);
        sl.RectTrans = rect;

        sl.Slider = go.transform.Find("slider").GetComponent<Slider>();
        sl.Slider.minValue = 0f;
        sl.Slider.maxValue = 100f;
        sl.Slider.onValueChanged.RemoveAllListeners();
        sl.Slider.onValueChanged.AddListener(sl.SliderChanged);
        if (width == 0f) width = 160f;
        if (sl.Slider.transform is RectTransform controlRect) {
            controlRect.localPosition = new(width, controlRect.localPosition.y, controlRect.localPosition.z);
            controlRect.sizeDelta = new(width, controlRect.sizeDelta.y);
        }
        sl.Value = 0f;

        sl.LabelText = go.transform.Find("value").GetComponent<Text>();
        sl.LabelText.alignment = textWidth <= 0f ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        if (sl.LabelText.transform is RectTransform rectTrans2) {
            if (textWidth > 0f) {
                rectTrans2.sizeDelta = new(textWidth, rectTrans2.sizeDelta.y);
            } else {
                rectTrans2.sizeDelta = new(-textWidth, rectTrans2.sizeDelta.y);
            }
            rectTrans2.pivot = new(0f, 1f);
            rectTrans2.localPosition = new(textWidth <= 0f ? width + 10f : width, rectTrans2.localPosition.y,
                rectTrans2.localPosition.z);
        }
        sl.HandleSlideArea = sl.Slider.transform.Find("Handle Slide Area")?.GetComponent<RectTransform>();
        sl.LabelFormat = "G";

        sl.UpdateLabel();

        return sl;
    }
}
