#nullable disable
﻿using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

// UiSlider modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiSlider.cs
/// <summary>
/// 带文本标签和值映射的横向滑条控件。
/// </summary>
public class UiSlider : MonoBehaviour {
    public RectTransform rectTrans;
    public Slider slider;
    public RectTransform handleSlideArea;
    public Text labelText;
    public string labelFormat;
    private bool _suppressValueChanged;
    public event Action OnValueChanged;

    public static UiSlider CreateSlider(float x, float y, RectTransform parent, float value, float minValue,
        float maxValue, string format = "G", float width = 0f) {
        ValidateRange(minValue, maxValue);
        ValidateValue(value);
        ValidateFormat(format);
        return CreateSlider(x, y, parent, width).WithLabelFormat(format).WithMinMaxValue(minValue, maxValue)
            .WithValue(value);
    }

    public static UiSlider CreateSlider(float x, float y, RectTransform parent, float width = 0f) {
        var optionWindow = UIRoot.instance.optionWindow;
        var src = optionWindow.audioVolumeComp;

        var go = Instantiate(src.gameObject, parent, false);
        //sizeDelta = 240, 20
        go.name = "dspcore-slider";
        go.SetActive(true);
        var sl = go.AddComponent<UiSlider>();
        var rect = NormalizeRectWithMidLeft(sl, x, y, parent);
        sl.rectTrans = rect;
        if (width > 0) {
            rect.sizeDelta = new(width, rect.sizeDelta.y);
        }

        sl.slider = go.GetComponent<Slider>();
        sl.slider.minValue = 0f;
        sl.slider.maxValue = 100f;
        sl.slider.onValueChanged.RemoveAllListeners();
        sl.slider.onValueChanged.AddListener(sl.SliderChanged);
        sl.Value = 0f;
        sl.labelText = sl.slider.handleRect.Find("Text")?.GetComponent<Text>();
        if (sl.labelText) {
            sl.labelText.fontSize = 14;
            if (sl.labelText.transform is RectTransform rectTrans) {
                rectTrans.sizeDelta = new(22f, 22f);
            }
        }
        sl.labelFormat = "G";

        sl.handleSlideArea = sl.transform.Find("Handle Slide Area")?.GetComponent<RectTransform>();

        var bg = sl.slider.transform.Find("Background")?.GetComponent<Image>();
        if (bg != null) {
            bg.color = new(0.5f, 0.5f, 0.5f, 0.5f);
        }
        var fill = sl.slider.fillRect.GetComponent<Image>();
        if (fill != null) {
            fill.color = new(1f, 1f, 1f, 0.28f);
        }
        sl.UpdateLabel();

        return sl;
    }

    public void SetEnable(bool on) {
        lock (this) {
            if (slider) slider.interactable = on;
        }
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

    public UiSlider WithValue(float value) {
        Value = value;
        return this;
    }

    public UiSlider WithMinMaxValue(float min, float max) {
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

    public UiSlider WithLabelFormat(string format) {
        string normalized = NormalizeFormat(format);
        ValidateFormat(normalized);
        if (normalized == labelFormat) return this;
        labelFormat = normalized;
        UpdateLabel();
        return this;
    }

    public UiSlider WithEnable(bool on) {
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

    public UiSlider WithSmallerHandle(float deltaX = 10f, float deltaY = 0f) {
        if (!IsFinite(deltaX) || deltaX < 0f) {
            throw new ArgumentOutOfRangeException(nameof(deltaX), "Handle reduction must be finite and non-negative.");
        }
        if (!IsFinite(deltaY) || deltaY < 0f) {
            throw new ArgumentOutOfRangeException(nameof(deltaY), "Handle reduction must be finite and non-negative.");
        }
        if (slider == null) return this;
        RectTransform handleRect = slider.handleRect;
        if (handleRect == null) return this;
        Vector2 oldSize = handleRect.sizeDelta;
        float oldWidth = IsFinite(oldSize.x) && oldSize.x > 0f ? oldSize.x : 0f;
        float oldHeight = IsFinite(oldSize.y) && oldSize.y > 0f ? oldSize.y : 0f;
        float shrinkX = Math.Min(deltaX, oldWidth);
        float shrinkY = Math.Min(deltaY, oldHeight);
        handleRect.sizeDelta = new Vector2(oldWidth - shrinkX, oldHeight - shrinkY);
        RectTransform area = handleSlideArea;
        if (area != null) {
            area.offsetMin = new Vector2(area.offsetMin.x - shrinkX / 2f, area.offsetMin.y);
            area.offsetMax = new Vector2(area.offsetMax.x + shrinkX / 2f, area.offsetMax.y);
        }
        return this;
    }

    public void SliderChanged(float val) {
        if (_suppressValueChanged) return;
        Action handler;
        lock (this) {
            UpdateLabel();
            handler = OnValueChanged;
        }
        handler?.Invoke();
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
