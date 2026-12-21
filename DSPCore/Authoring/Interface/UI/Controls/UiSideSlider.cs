#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

// UiSlider modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiSlider.cs
/// <summary>在滑轨旁显示数值的滑条。A slider with a value label beside the track.</summary>
public class UiSideSlider : MonoBehaviour {
    /// <summary>控件的根矩形。Gets the control's root rectangle.</summary>
    public RectTransform RectTrans { get; internal set; }
    /// <summary>获取底层 Unity 滑条。Gets the underlying Unity slider.</summary>
    public Slider Slider { get; internal set; }
    /// <summary>显示当前标签的文本组件。Gets the text component displaying the label.</summary>
    public Text LabelText { get; internal set; }
    /// <summary>获取数值标签使用的格式。Gets the format used for the numeric label.</summary>
    public string LabelFormat { get; internal set; }
    private bool _suppressValueChanged;
    /// <summary>用户拖动时报告滑条数值。Reports the slider value during a user drag.</summary>
    public event Action<float> OnValueChanged;

    /// <summary>在指定位置创建带数值标签的滑条。Creates a slider with a value label at the given position.</summary>
    public static UiSideSlider CreateSlider(RectTransform parent, float x, float y, float value, float minValue,
        float maxValue, string format = "G", float width = 0f, float textWidth = 0f) {
        ValidateRange(minValue, maxValue);
        ValidateValue(value);
        ValidateFormat(format);
        return CreateSlider(parent, x, y, width, textWidth).WithLabelFormat(format).WithMinMaxValue(minValue, maxValue)
            .WithValue(value);
    }

    /// <summary>在指定位置创建带数值标签的滑条。Creates a slider with a value label at the given position.</summary>
    public static UiSideSlider CreateSlider(RectTransform parent, float x, float y, float width = 0f,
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
        sl.LabelFormat = "G";

        sl.UpdateLabel();

        return sl;
    }

    /// <summary>设置控件能否交互。Sets whether the control accepts input.</summary>
    internal void SetEnable(bool on) {
        if (Slider) Slider.interactable = on;
    }

    /// <summary>设置或获取当前值，写入时静默限制在有效范围。Gets the current value or silently clamps an assignment to the active range.</summary>
    public float Value {
        get => Slider != null ? Slider.value : 0f;
        set {
            if (Slider == null) return;
            ValidateValue(value);
            float sliderVal = Clamp(value, Slider.minValue, Slider.maxValue);
            if (!sliderVal.Equals(Slider.value)) {
                bool previous = _suppressValueChanged;
                _suppressValueChanged = true;
                try {
                    Slider.SetValueWithoutNotify(sliderVal);
                } finally {
                    _suppressValueChanged = previous;
                }
            }
            UpdateLabel();
        }
    }

    /// <summary>静默设置滑条数值并返回当前控件。Sets the value silently and returns this slider.</summary>
    public UiSideSlider WithValue(float value) {
        Value = value;
        return this;
    }

    /// <summary>更新最小值和最大值并静默限制当前值。Updates the bounds and silently clamps the current value.</summary>
    public UiSideSlider WithMinMaxValue(float min, float max) {
        ValidateRange(min, max);
        if (Slider == null) throw new InvalidOperationException("Slider has not been initialized.");
        bool previous = _suppressValueChanged;
        _suppressValueChanged = true;
        try {
            if (min > Slider.maxValue) {
                Slider.maxValue = max;
                Slider.minValue = min;
            } else {
                Slider.minValue = min;
                Slider.maxValue = max;
            }
            float clamped = Clamp(Slider.value, min, max);
            if (!clamped.Equals(Slider.value)) {
                Slider.SetValueWithoutNotify(clamped);
            }
        } finally {
            _suppressValueChanged = previous;
        }
        UpdateLabel();
        return this;
    }

    /// <summary>验证数值格式并刷新标签。Validates the numeric format and refreshes the label.</summary>
    public UiSideSlider WithLabelFormat(string format) {
        string normalized = NormalizeFormat(format);
        ValidateFormat(normalized);
        if (normalized == LabelFormat) return this;
        LabelFormat = normalized;
        UpdateLabel();
        return this;
    }

    /// <summary>设置字号并返回当前控件。Sets the font size and returns this control.</summary>
    public UiSideSlider WithFontSize(int fontSize) {
        if (LabelText != null) LabelText.fontSize = fontSize;
        return this;
    }

    /// <summary>设置控件能否交互并返回当前控件。Configures interaction and returns this control.</summary>
    public UiSideSlider WithEnable(bool on) {
        SetEnable(on);
        return this;
    }

    /// <summary>按当前格式刷新数值标签。Refreshes the numeric label using the current format.</summary>
    public void UpdateLabel() {
        if (LabelText != null && Slider != null) {
            LabelText.text = Slider.value.ToString(NormalizeFormat(LabelFormat));
        }
    }

    /// <summary>设置控件的标签文本。Sets the control label.</summary>
    public void SetLabelText(string text) {
        if (LabelText != null) {
            LabelText.text = text;
        }
    }

    private void SliderChanged(float val) {
        if (_suppressValueChanged) return;
        UpdateLabel();
        OnValueChanged?.Invoke(val);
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
