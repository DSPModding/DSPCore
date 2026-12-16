#nullable disable
using System;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

public partial class UiWindow
{
    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式布尔配置项的勾选框，窗口释放时自动退订。
    /// Adds a checkbox two-way bound to a reactive DSPCore boolean option entry, automatically unsubscribing on window free.
    /// </summary>
    public UiCheckBox AddCheckBox(float x, float y, RectTransform parent, OptionEntry<bool> option, string label = "",
        int fontSize = 15, Action<bool> onChanged = null)
    {
        var cb = UiCheckBox.CreateCheckBox(x, y, parent, option, label, Math.Max(MinFontSize, fontSize), onChanged);
        OnFree += () =>
        {
            if (cb != null) cb.SetOptionEntry(null);
        };
        _maxX = Math.Max(_maxX, x + cb.Width);
        MaxY = Math.Max(MaxY, y + cb.Height);
        return cb;
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的滑条，窗口释放时自动退订。
    /// Adds a slider two-way bound to a reactive DSPCore option entry, automatically unsubscribing on window free.
    /// </summary>
    public UiSlider AddSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option,
        ValueMapper<T> valueMapper, string format = "G", float width = 0f, Action<T> onChanged = null)
    {
        var slider = UiSlider.CreateSlider(x, y, parent, ResolveIndex(option), valueMapper.Min, valueMapper.Max,
            format, width);
        slider.SetLabelText(valueMapper.FormatValue(format, option.Value));
        bool updating = false;
        Action<T> listener = value =>
        {
            if (updating) return;
            updating = true;
            try
            {
                var index = ResolveIndex(option);
                slider.Value = index;
                slider.SetLabelText(valueMapper.FormatValue(format, value));
                onChanged?.Invoke(value);
            }
            finally
            {
                updating = false;
            }
        };
        option.Changed += listener;
        OnFree += () => option.Changed -= listener;
        slider.OnValueChanged += () =>
        {
            if (updating) return;
            updating = true;
            try
            {
                var index = Mathf.RoundToInt(slider.Value);
                var next = valueMapper.IndexToValue(index);
                option.Value = next;
                slider.SetLabelText(valueMapper.FormatValue(format, next));
                onChanged?.Invoke(next);
            }
            finally
            {
                updating = false;
            }
        };

        var rect = slider.rectTrans;
        if (rect != null)
        {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;

        int ResolveIndex(OptionEntry<T> opt)
        {
            var index = valueMapper.ValueToIndex(opt.Value);
            if (index >= 0) return index;
            index = ~index;
            index = Math.Max(valueMapper.Min, Math.Min(valueMapper.Max, index));
            opt.Value = valueMapper.IndexToValue(index);
            return index;
        }
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的离散值滑条。
    /// Adds a slider two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    public UiSlider AddSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option, T[] valueList,
        string format = "G", float width = 0f, Action<T> onChanged = null)
    {
        return AddSlider(x, y, parent, option, new ArrayMapper<T>(valueList), format, width, onChanged);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的侧边标签滑条，窗口释放时自动退订。
    /// Adds a side-labeled slider two-way bound to a reactive DSPCore option entry, automatically unsubscribing on window free.
    /// </summary>
    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option,
        ValueMapper<T> valueMapper, string format = "G", float width = 0f, float textWidth = 0f, Action<T> onChanged = null)
    {
        var slider = UiSideSlider.CreateSlider(x, y, parent, ResolveIndex(option), valueMapper.Min, valueMapper.Max,
            format, width, textWidth);
        slider.SetLabelText(valueMapper.FormatValue(format, option.Value));
        bool updating = false;
        Action<T> listener = value =>
        {
            if (updating) return;
            updating = true;
            try
            {
                var index = ResolveIndex(option);
                slider.Value = index;
                slider.SetLabelText(valueMapper.FormatValue(format, value));
                onChanged?.Invoke(value);
            }
            finally
            {
                updating = false;
            }
        };
        option.Changed += listener;
        OnFree += () => option.Changed -= listener;
        slider.OnValueChanged += () =>
        {
            if (updating) return;
            updating = true;
            try
            {
                var index = Mathf.RoundToInt(slider.Value);
                var next = valueMapper.IndexToValue(index);
                option.Value = next;
                slider.SetLabelText(valueMapper.FormatValue(format, next));
                onChanged?.Invoke(next);
            }
            finally
            {
                updating = false;
            }
        };

        var rect = slider.rectTrans;
        if (rect != null)
        {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;

        int ResolveIndex(OptionEntry<T> opt)
        {
            var index = valueMapper.ValueToIndex(opt.Value);
            if (index >= 0) return index;
            index = ~index;
            index = Math.Max(valueMapper.Min, Math.Min(valueMapper.Max, index));
            opt.Value = valueMapper.IndexToValue(index);
            return index;
        }
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的离散值侧边标签滑条。
    /// Adds a side-labeled slider two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option, T[] valueList,
        string format = "G", float width = 0f, Action<T> onChanged = null)
    {
        return AddSideSlider(x, y, parent, option, new ArrayMapper<T>(valueList), format, width, onChanged: onChanged);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式字符串配置项的输入框，窗口释放时自动退订。
    /// Adds an input field two-way bound to a reactive DSPCore string option entry, automatically unsubscribing on window free.
    /// </summary>
    public InputField AddInputField(float x, float y, float width, RectTransform parent, OptionEntry<string> option,
        int fontSize = 16, string objName = "input", Action<string> onChanged = null)
    {
        var stationWindow = UIRoot.instance.uiGame.stationWindow;
        var inputField = Instantiate(stationWindow.nameInput);
        inputField.gameObject.name = objName;
        Destroy(inputField.GetComponent<UIButton>());
        inputField.GetComponent<Image>().color = new(1f, 1f, 1f, 0.05f);
        var rect = NormalizeRectWithMidLeft(inputField, x, y, parent);
        rect.sizeDelta = new(width, rect.sizeDelta.y);
        inputField.text = option.Value ?? string.Empty;
        inputField.textComponent.fontSize = fontSize;

        inputField.onValueChanged.RemoveAllListeners();
        inputField.onEndEdit.RemoveAllListeners();
        inputField.onEndEdit.AddListener(value => option.Value = value ?? string.Empty);

        Action<string> listener = value =>
        {
            if (inputField != null && inputField.text != value)
            {
                inputField.text = value ?? string.Empty;
            }
            onChanged?.Invoke(value);
        };
        option.Changed += listener;
        OnFree += () => option.Changed -= listener;

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return inputField;
    }
}
