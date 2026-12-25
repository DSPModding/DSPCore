#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

public static partial class Ui {
    /// <summary>创建数值滑条，指定侧边标签宽度时将数值移到滑轨旁。Creates a slider and moves its value beside the track when a side label width is supplied.</summary>
    public static UiSlider Slider(RectTransform parent, float x, float y, float value, float minValue, float maxValue,
        string format = "G", float width = 0f, float? sideLabelWidth = null) {
        var window = OptionBindingCleanup.FindWindow(parent);
        var slider = UiSlider.CreateSlider(parent, x, y, value, minValue, maxValue, format, width, sideLabelWidth);
        if (window != null) window.TrackControlBounds(x, y, slider.RectTrans.sizeDelta);
        return slider;
    }
}

// UiSlider modified from LSTM: https://github.com/hetima/DSP_LSTM/blob/main/LSTM/UiSlider.cs
/// <summary>在滑块上或滑轨旁显示数值的水平滑条。A horizontal slider with a label on its handle or beside its track.</summary>
public class UiSlider : MonoBehaviour {
    /// <summary>控件的根矩形。Gets the control's root rectangle.</summary>
    public RectTransform RectTrans { get; internal set; }
    /// <summary>获取底层 Unity 滑条。Gets the underlying Unity slider.</summary>
    public Slider Slider { get; internal set; }
    /// <summary>获取滑块的可移动区域。Gets the handle travel area.</summary>
    public RectTransform HandleSlideArea { get; internal set; }
    /// <summary>显示当前标签的文本组件。Gets the text component displaying the label.</summary>
    public Text LabelText { get; internal set; }
    /// <summary>获取数值标签使用的格式。Gets the format used for the numeric label.</summary>
    public string LabelFormat { get; internal set; }
    private bool _suppressValueChanged;
    /// <summary>用户拖动时报告滑条数值。Reports the slider value during a user drag.</summary>
    public event Action<float> OnValueChanged;

    /// <summary>在指定位置创建带数值标签的滑条。Creates a slider with a value label at the given position.</summary>
    internal static UiSlider CreateSlider(RectTransform parent, float x, float y, float value, float minValue,
        float maxValue, string format = "G", float width = 0f, float? sideLabelWidth = null) {
        ValidateRange(minValue, maxValue);
        ValidateValue(value);
        ValidateFormat(format);
        var slider = sideLabelWidth.HasValue
            ? UiSideSlider.CreateSlider(parent, x, y, width, sideLabelWidth.Value)
            : CreateSlider(parent, x, y, width);
        slider.WithLabelFormat(format).WithMinMaxValue(minValue, maxValue);
        slider.Value = value;
        return slider;
    }

    /// <summary>在指定位置创建带数值标签的滑条。Creates a slider with a value label at the given position.</summary>
    internal static UiSlider CreateSlider(RectTransform parent, float x, float y, float width = 0f) {
        var optionWindow = UIRoot.instance.optionWindow;
        var src = optionWindow.audioVolumeComp;

        var go = Instantiate(src.gameObject, parent, false);
        //sizeDelta = 240, 20
        go.name = "dspcore-slider";
        go.SetActive(true);
        var sl = go.AddComponent<UiSlider>();
        var rect = NormalizeRectWithMidLeft(sl, x, y, parent);
        sl.RectTrans = rect;
        if (width > 0) {
            rect.sizeDelta = new(width, rect.sizeDelta.y);
        }

        sl.Slider = go.GetComponent<Slider>();
        sl.Slider.onValueChanged.RemoveAllListeners();
        sl.Slider.wholeNumbers = false;
        sl.Slider.minValue = 0f;
        sl.Slider.maxValue = 100f;
        sl.Slider.onValueChanged.AddListener(sl.SliderChanged);
        sl.Value = 0f;
        sl.LabelText = sl.Slider.handleRect.Find("Text")?.GetComponent<Text>();
        if (sl.LabelText) {
            sl.LabelText.fontSize = 14;
            if (sl.LabelText.transform is RectTransform controlRect) {
                controlRect.sizeDelta = new(22f, 22f);
            }
        }
        sl.LabelFormat = "G";

        sl.HandleSlideArea = sl.transform.Find("Handle Slide Area")?.GetComponent<RectTransform>();

        var bg = sl.Slider.transform.Find("Background")?.GetComponent<Image>();
        if (bg != null) {
            bg.color = new(0.5f, 0.5f, 0.5f, 0.5f);
        }
        var fill = sl.Slider.fillRect.GetComponent<Image>();
        if (fill != null) {
            fill.color = new(1f, 1f, 1f, 0.28f);
        }
        sl.UpdateLabel();

        return sl;
    }

    /// <summary>设置控件能否交互。Sets whether the control accepts input.</summary>
    internal void SetEnable(bool on) {
        lock (this) {
            if (Slider) Slider.interactable = on;
        }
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

    /// <summary>更新最小值和最大值并静默限制当前值。Updates the bounds and silently clamps the current value.</summary>
    public UiSlider WithMinMaxValue(float min, float max) {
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
    public UiSlider WithLabelFormat(string format) {
        string normalized = NormalizeFormat(format);
        ValidateFormat(normalized);
        if (normalized == LabelFormat) return this;
        LabelFormat = normalized;
        UpdateLabel();
        return this;
    }

    /// <summary>设置数值标签字号。Sets the font size of the value label.</summary>
    public UiSlider WithFontSize(int fontSize) {
        if (LabelText != null) LabelText.fontSize = fontSize;
        return this;
    }

    /// <summary>设置控件能否交互并返回当前控件。Configures interaction and returns this control.</summary>
    public UiSlider WithEnable(bool on) {
        SetEnable(on);
        return this;
    }

    /// <summary>按当前格式刷新数值标签。Refreshes the numeric label using the current format.</summary>
    internal void UpdateLabel() {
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

    /// <summary>缩小滑块并调整滑动区域。Shrinks the handle and adjusts its travel area.</summary>
    public UiSlider WithSmallerHandle(float deltaX = 10f, float deltaY = 0f) {
        if (!IsFinite(deltaX) || deltaX < 0f) {
            throw new ArgumentOutOfRangeException(nameof(deltaX), "Handle reduction must be finite and non-negative.");
        }
        if (!IsFinite(deltaY) || deltaY < 0f) {
            throw new ArgumentOutOfRangeException(nameof(deltaY), "Handle reduction must be finite and non-negative.");
        }
        if (Slider == null) return this;
        RectTransform handleRect = Slider.handleRect;
        if (handleRect == null) return this;
        Vector2 oldSize = handleRect.sizeDelta;
        float oldWidth = IsFinite(oldSize.x) && oldSize.x > 0f ? oldSize.x : 0f;
        float oldHeight = IsFinite(oldSize.y) && oldSize.y > 0f ? oldSize.y : 0f;
        float shrinkX = Math.Min(deltaX, oldWidth);
        float shrinkY = Math.Min(deltaY, oldHeight);
        handleRect.sizeDelta = new Vector2(oldWidth - shrinkX, oldHeight - shrinkY);
        RectTransform area = HandleSlideArea;
        if (area != null) {
            area.offsetMin = new Vector2(area.offsetMin.x - shrinkX / 2f, area.offsetMin.y);
            area.offsetMax = new Vector2(area.offsetMax.x + shrinkX / 2f, area.offsetMax.y);
        }
        return this;
    }

    internal void SliderChanged(float val) {
        if (_suppressValueChanged) return;
        Action<float> handler;
        lock (this) {
            UpdateLabel();
            handler = OnValueChanged;
        }
        handler?.Invoke(val);
    }

    private static string NormalizeFormat(string format) {
        return string.IsNullOrEmpty(format) ? "G" : format;
    }

    private static void ValidateFormat(string format) {
        (0f).ToString(NormalizeFormat(format));
    }

    internal static bool IsFinite(float value) {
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
