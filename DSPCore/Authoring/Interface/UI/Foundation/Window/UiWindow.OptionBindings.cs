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
        var descriptor = ResolveOptionDescriptor(option);
        if (string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(descriptor?.DisplayName)) label = descriptor.DisplayName;
        var cb = UiCheckBox.CreateCheckBox(x, y, parent, option, label, Math.Max(MinFontSize, fontSize), onChanged);
        ApplyOptionState(descriptor, cb.gameObject, cb.SetEnable);
        ApplyOptionTooltip(descriptor, cb.uiButton);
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
        var descriptor = ResolveOptionDescriptor(option);
        format = OptionRuntime.ResolveFormat(descriptor, format);
        var slider = UiSlider.CreateSlider(x, y, parent, ResolveIndex(option), valueMapper.Min, valueMapper.Max,
            format, width);
        slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, option.Value));
        ApplyOptionState(descriptor, slider.gameObject, slider.SetEnable);
        bool updating = false;
        Action<T> listener = value =>
        {
            if (updating) return;
            updating = true;
            try
            {
                var index = ResolveIndex(option);
                slider.Value = index;
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, value));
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
                var next = SnapOptionStep(descriptor, valueMapper, valueMapper.IndexToValue(index));
                option.Value = next;
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, next));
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
            if (index >= 0 || index >= valueMapper.Min) return index;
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
        var descriptor = ResolveOptionDescriptor(option);
        format = OptionRuntime.ResolveFormat(descriptor, format);
        var slider = UiSideSlider.CreateSlider(x, y, parent, ResolveIndex(option), valueMapper.Min, valueMapper.Max,
            format, width, textWidth);
        slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, option.Value));
        ApplyOptionState(descriptor, slider.gameObject, slider.SetEnable);
        bool updating = false;
        Action<T> listener = value =>
        {
            if (updating) return;
            updating = true;
            try
            {
                var index = ResolveIndex(option);
                slider.Value = index;
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, value));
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
                var next = SnapOptionStep(descriptor, valueMapper, valueMapper.IndexToValue(index));
                option.Value = next;
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, next));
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
            if (index >= 0 || index >= valueMapper.Min) return index;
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
        var inputField = Instantiate(stationWindow.nameInput, parent, false);
        inputField.gameObject.name = objName;
        var existingButton = inputField.GetComponent<UIButton>();
        if (existingButton != null) DestroyImmediate(existingButton);
        foreach (var trigger in inputField.GetComponentsInChildren<UnityEngine.UI.Youthcat.TextEventTrigger>(true))
        {
            if (trigger != null) DestroyImmediate(trigger);
        }
        inputField.GetComponent<Image>().color = new(1f, 1f, 1f, 0.05f);
        var descriptor = ResolveOptionDescriptor(option);
        var rect = NormalizeRectWithMidLeft(inputField, x, y, parent);
        rect.sizeDelta = new(width, rect.sizeDelta.y);
        inputField.text = option.Value ?? string.Empty;
        inputField.textComponent.fontSize = fontSize;

        inputField.onValueChanged.RemoveAllListeners();
        inputField.onEndEdit.RemoveAllListeners();
        inputField.onEndEdit.AddListener(value => option.Value = value ?? string.Empty);
        ApplyOptionState(descriptor, inputField.gameObject, enabled => inputField.interactable = enabled);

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

    private static OptionDescriptor ResolveOptionDescriptor<T>(OptionEntry<T> option)
    {
        if (option == null) return null;
        return Options.TryGetOption(option.OwnerModGuid, option.Section, option.Key, out var descriptor) ? descriptor : null;
    }

    // Author custom controls read the same option descriptor metadata as the vanilla Mod Settings tab:
    // choice display names, numeric formats, step snapping, visibility and editability.
    private static string FormatOptionLabel<T>(OptionDescriptor descriptor, ValueMapper<T> mapper, string format, T value)
    {
        if (descriptor != null && typeof(T) == typeof(string) && descriptor.ChoiceOptions is { Length: > 0 })
        {
            var label = OptionRuntime.ResolveChoiceLabel(descriptor, value as string ?? string.Empty);
            return ModResources.Translate(label, fallback: label);
        }

        if (descriptor != null && !string.IsNullOrEmpty(descriptor.Format))
        {
            if (value is float single) return OptionRuntime.FormatNumber(descriptor, single, format);
            if (value is double wide) return OptionRuntime.FormatNumber(descriptor, wide, format);
        }

        return mapper.FormatValue(format, value);
    }

    private static T SnapOptionStep<T>(OptionDescriptor descriptor, ValueMapper<T> mapper, T value)
    {
        float step = descriptor?.Step ?? 0f;
        if (step <= 0f || mapper is ArrayMapper<T>) return value;
        float minimum = descriptor.Minimum ?? 0f;
        float maximum = descriptor.Maximum ?? 1f;
        if (value is float single)
        {
            float snapped = minimum + Mathf.Round((single - minimum) / step) * step;
            return (T)(object)Mathf.Clamp(snapped, minimum, maximum);
        }

        if (value is double wide)
        {
            double snapped = minimum + Math.Round((wide - minimum) / step) * step;
            return (T)(object)Math.Min(maximum, Math.Max(minimum, snapped));
        }

        if (value is int integer)
        {
            int intStep = Math.Max(1, Mathf.RoundToInt(step));
            int minimumInt = Mathf.RoundToInt(minimum);
            int maximumInt = Mathf.RoundToInt(maximum);
            int snapped = minimumInt + Mathf.RoundToInt((integer - minimumInt) / (float)intStep) * intStep;
            return (T)(object)Math.Min(maximumInt, Math.Max(minimumInt, snapped));
        }

        return value;
    }

    private static void ApplyOptionState(OptionDescriptor descriptor, GameObject target, Action<bool> setEnable)
    {
        if (descriptor == null) return;
        if (!OptionRuntime.IsVisible(descriptor))
        {
            if (target != null) target.SetActive(false);
            return;
        }

        setEnable?.Invoke(OptionRuntime.IsEditable(descriptor));
    }

    private static void ApplyOptionTooltip(OptionDescriptor descriptor, UIButton button)
    {
        var tooltip = OptionRuntime.ResolveTooltip(descriptor);
        if (tooltip == null || button == null) return;
        button.CloseTip();
        button.tips = new UIButton.TipSettings
        {
            type = UIButton.ItemTipType.Other,
            topLevel = true,
            tipText = ModResources.Translate(tooltip, fallback: tooltip),
            corner = 2
        };
    }
}
