#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

// UiSlider modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiSlider.cs
/// <summary>
/// 用于侧栏设置项的文本滑条控件。
/// </summary>
public class UiSideSlider : MonoBehaviour {
    public RectTransform rectTrans;
    public Slider slider;
    public Text labelText;
    public string labelFormat;
    private bool _suppressValueChanged;
    public event Action OnValueChanged;

    public static UiSideSlider CreateSlider(float x, float y, RectTransform parent, float value, float minValue,
        float maxValue, string format = "G", float width = 0f, float textWidth = 0f) {
        ValidateRange(minValue, maxValue);
        ValidateValue(value);
        ValidateFormat(format);
        return CreateSlider(x, y, parent, width, textWidth).WithLabelFormat(format).WithMinMaxValue(minValue, maxValue)
            .WithValue(value);
    }

    public static UiSideSlider CreateSlider(float x, float y, RectTransform parent, float width = 0f,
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
        sl.rectTrans = rect;

        sl.slider = go.transform.Find("slider").GetComponent<Slider>();
        sl.slider.minValue = 0f;
        sl.slider.maxValue = 100f;
        sl.slider.onValueChanged.RemoveAllListeners();
        sl.slider.onValueChanged.AddListener(sl.SliderChanged);
        if (width == 0f) width = 160f;
        if (sl.slider.transform is RectTransform rectTrans) {
            rectTrans.localPosition = new(width, rectTrans.localPosition.y, rectTrans.localPosition.z);
            rectTrans.sizeDelta = new(width, rectTrans.sizeDelta.y);
        }
        sl.Value = 0f;

        sl.labelText = go.transform.Find("value").GetComponent<Text>();
        sl.labelText.alignment = textWidth <= 0f ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        if (sl.labelText.transform is RectTransform rectTrans2) {
            if (textWidth > 0f) {
                rectTrans2.sizeDelta = new(textWidth, rectTrans2.sizeDelta.y);
            } else {
                rectTrans2.sizeDelta = new(-textWidth, rectTrans2.sizeDelta.y);
            }
            rectTrans2.pivot = new(0f, 1f);
            rectTrans2.localPosition = new(textWidth <= 0f ? width + 10f : width, rectTrans2.localPosition.y,
                rectTrans2.localPosition.z);
        }
        sl.labelFormat = "G";

        // var bg = sl.slider.transform.Find("Background")?.GetComponent<Image>();
        // if (bg != null)
        // {
        //     bg.color = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        // }
        // var fill = sl.slider.fillRect.GetComponent<Image>();
        // if (fill != null)
        // {
        //     fill.color = new Color(1f, 1f, 1f, 0.28f);
        // }

        sl.UpdateLabel();

        return sl;
    }

    public void SetEnable(bool on) {
        if (slider) slider.interactable = on;
    }

    public float Value {
        get => slider != null ? slider.value : 0f;
        set {
            if (slider == null) return;
            ValidateValue(value);
            float sliderVal = Clamp(value, slider.minValue, slider.maxValue);
            if (!sliderVal.Equals(slider.value)) {
                bool previous = _suppressValueChanged;
                _suppressValueChanged = true;
                try {
                    slider.SetValueWithoutNotify(sliderVal);
                } finally {
                    _suppressValueChanged = previous;
                }
            }
            UpdateLabel();
        }
    }

    public UiSideSlider WithValue(float value) {
        Value = value;
        return this;
    }

    public UiSideSlider WithMinMaxValue(float min, float max) {
        ValidateRange(min, max);
        if (slider == null) throw new InvalidOperationException("Slider has not been initialized.");
        bool previous = _suppressValueChanged;
        _suppressValueChanged = true;
        try {
            if (min > slider.maxValue) {
                slider.maxValue = max;
                slider.minValue = min;
            } else {
                slider.minValue = min;
                slider.maxValue = max;
            }
            float clamped = Clamp(slider.value, min, max);
            if (!clamped.Equals(slider.value)) {
                slider.SetValueWithoutNotify(clamped);
            }
        } finally {
            _suppressValueChanged = previous;
        }
        UpdateLabel();
        return this;
    }

    public UiSideSlider WithLabelFormat(string format) {
        string normalized = NormalizeFormat(format);
        ValidateFormat(normalized);
        if (normalized == labelFormat) return this;
        labelFormat = normalized;
        UpdateLabel();
        return this;
    }

    public UiSideSlider WithFontSize(int fontSize) {
        if (labelText != null) labelText.fontSize = fontSize;
        return this;
    }

    public UiSideSlider WithEnable(bool on) {
        SetEnable(on);
        return this;
    }

    public void UpdateLabel() {
        if (labelText != null && slider != null) {
            labelText.text = slider.value.ToString(NormalizeFormat(labelFormat));
        }
    }

    public void SetLabelText(string text) {
        if (labelText != null) {
            labelText.text = text;
        }
    }

    public void SliderChanged(float val) {
        if (_suppressValueChanged) return;
        UpdateLabel();
        OnValueChanged?.Invoke();
    }

    private static string NormalizeFormat(string format) {
        return string.IsNullOrEmpty(format) ? "G" : format;
    }

    private static void ValidateFormat(string format) {
        (0f).ToString(NormalizeFormat(format));
    }

    private static bool IsFinite(float value) {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static void ValidateValue(float value) {
        if (!IsFinite(value)) {
            throw new ArgumentOutOfRangeException(nameof(value), "Slider value must be finite.");
        }
    }

    private static void ValidateRange(float min, float max) {
        if (!IsFinite(min) || !IsFinite(max)) {
            throw new ArgumentOutOfRangeException(nameof(min), "Slider range must be finite.");
        }
        if (min > max) {
            throw new ArgumentOutOfRangeException(nameof(min), "Slider minimum must not exceed maximum.");
        }
    }

    private static float Clamp(float value, float min, float max) {
        return value < min ? min : value > max ? max : value;
    }
}
