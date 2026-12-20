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
        if (option == null) throw new ArgumentNullException(nameof(option));
        var descriptor = ResolveOptionDescriptor(option);
        if (string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(descriptor?.DisplayName)) label = descriptor.DisplayName;
        var cb = UiCheckBox.CreateCheckBox(x, y, parent, option, label, Math.Max(MinFontSize, fontSize), onChanged);
        ApplyOptionState(descriptor, cb.gameObject, cb.SetEnable);
        ApplyOptionTooltip(descriptor, cb.UiButton);
        Action<string, string, string> onPresentation = (owner, section, key) =>
        {
            if (cb == null || !MatchesOption(option, owner, section, key)) return;
            var current = ResolveOptionDescriptor(option);
            ApplyOptionState(current, cb.gameObject, cb.SetEnable);
            ApplyOptionTooltip(current, cb.UiButton);
        };
        OptionRuntime.PresentationChanged += onPresentation;
        var cleanup = AttachCleanup(cb.gameObject, () =>
        {
            OptionRuntime.PresentationChanged -= onPresentation;
            cb.SetOptionEntry(null);
        });
        OnFree += () => cleanup?.Dispose();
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
        if (option == null) throw new ArgumentNullException(nameof(option));
        var descriptor = ResolveOptionDescriptor(option);
        string baseFormat = format;
        format = OptionRuntime.ResolveFormat(descriptor, format);
        var slider = UiSlider.CreateSlider(x, y, parent, SliderIndex(valueMapper, option.Value), valueMapper.Min, valueMapper.Max,
            format, width);
        slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, option.Value));
        ApplyOptionState(descriptor, slider.gameObject, slider.SetEnable);
        bool updating = false;
        Action<T> listener = value =>
        {
            if (updating || slider == null) return;
            updating = true;
            try
            {
                slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, value));
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, value));
                onChanged?.Invoke(value);
            }
            finally
            {
                updating = false;
            }
        };
        Action<string, string, string> onPresentation = (owner, section, key) =>
        {
            if (slider == null || !MatchesOption(option, owner, section, key)) return;
            descriptor = ResolveOptionDescriptor(option);
            format = OptionRuntime.ResolveFormat(descriptor, baseFormat);
            var current = option.Value;
            slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, current));
            slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, current));
            ApplyOptionState(descriptor, slider.gameObject, slider.SetEnable);
        };
        option.Changed += listener;
        OptionRuntime.PresentationChanged += onPresentation;
        var cleanup = AttachCleanup(slider.gameObject, () =>
        {
            option.Changed -= listener;
            OptionRuntime.PresentationChanged -= onPresentation;
        });
        OnFree += () => cleanup?.Dispose();
        slider.OnValueChanged += value =>
        {
            if (updating || slider == null) return;
            updating = true;
            try
            {
                var index = Mathf.RoundToInt(value);
                var next = SnapOptionStep(descriptor, valueMapper, valueMapper.IndexToValue(index));
                option.Value = next;
                slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, option.Value));
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, option.Value));
                onChanged?.Invoke(option.Value);
            }
            finally
            {
                updating = false;
            }
        };

        var rect = slider.RectTrans;
        if (rect != null)
        {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;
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
        if (option == null) throw new ArgumentNullException(nameof(option));
        var descriptor = ResolveOptionDescriptor(option);
        string baseFormat = format;
        format = OptionRuntime.ResolveFormat(descriptor, format);
        var slider = UiSideSlider.CreateSlider(x, y, parent, SliderIndex(valueMapper, option.Value), valueMapper.Min, valueMapper.Max,
            format, width, textWidth);
        slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, option.Value));
        ApplyOptionState(descriptor, slider.gameObject, slider.SetEnable);
        bool updating = false;
        Action<T> listener = value =>
        {
            if (updating || slider == null) return;
            updating = true;
            try
            {
                slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, value));
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, value));
                onChanged?.Invoke(value);
            }
            finally
            {
                updating = false;
            }
        };
        Action<string, string, string> onPresentation = (owner, section, key) =>
        {
            if (slider == null || !MatchesOption(option, owner, section, key)) return;
            descriptor = ResolveOptionDescriptor(option);
            format = OptionRuntime.ResolveFormat(descriptor, baseFormat);
            var current = option.Value;
            slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, current));
            slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, current));
            ApplyOptionState(descriptor, slider.gameObject, slider.SetEnable);
        };
        option.Changed += listener;
        OptionRuntime.PresentationChanged += onPresentation;
        var cleanup = AttachCleanup(slider.gameObject, () =>
        {
            option.Changed -= listener;
            OptionRuntime.PresentationChanged -= onPresentation;
        });
        OnFree += () => cleanup?.Dispose();
        slider.OnValueChanged += value =>
        {
            if (updating || slider == null) return;
            updating = true;
            try
            {
                var index = Mathf.RoundToInt(value);
                var next = SnapOptionStep(descriptor, valueMapper, valueMapper.IndexToValue(index));
                option.Value = next;
                slider.Slider.SetValueWithoutNotify(SliderIndex(valueMapper, option.Value));
                slider.SetLabelText(FormatOptionLabel(descriptor, valueMapper, format, option.Value));
                onChanged?.Invoke(option.Value);
            }
            finally
            {
                updating = false;
            }
        };

        var rect = slider.RectTrans;
        if (rect != null)
        {
            _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
            MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        }

        return slider;
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的离散值侧边标签滑条。
    /// Adds a side-labeled slider two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    public UiSideSlider AddSideSlider<T>(float x, float y, RectTransform parent, OptionEntry<T> option, T[] valueList,
        string format = "G", float width = 0f, float textWidth = 0f, Action<T> onChanged = null)
    {
        return AddSideSlider(x, y, parent, option, new ArrayMapper<T>(valueList), format, width, textWidth, onChanged);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式字符串配置项的输入框，窗口释放时自动退订。
    /// Adds an input field two-way bound to a reactive DSPCore string option entry, automatically unsubscribing on window free.
    /// </summary>
    public InputField AddInputField(float x, float y, float width, RectTransform parent, OptionEntry<string> option,
        int fontSize = 16, string objName = "input", Action<string> onChanged = null)
    {
        if (option == null) throw new ArgumentNullException(nameof(option));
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
        if (inputField.textComponent != null) inputField.textComponent.fontSize = fontSize;

        inputField.onValueChanged.RemoveAllListeners();
        inputField.onEndEdit.RemoveAllListeners();
        inputField.onEndEdit.AddListener(value =>
        {
            if (inputField != null) option.Value = value ?? string.Empty;
        });
        ApplyOptionState(descriptor, inputField.gameObject, enabled =>
        {
            if (inputField != null) inputField.interactable = enabled;
        });

        Action<string> listener = value =>
        {
            if (inputField != null && inputField.text != value)
            {
                inputField.text = value ?? string.Empty;
            }
            onChanged?.Invoke(value);
        };
        Action<string, string, string> onPresentation = (owner, section, key) =>
        {
            if (inputField == null || !MatchesOption(option, owner, section, key)) return;
            descriptor = ResolveOptionDescriptor(option);
            var current = option.Value ?? string.Empty;
            if (inputField.text != current) inputField.text = current;
            ApplyOptionState(descriptor, inputField.gameObject, enabled =>
            {
                if (inputField != null) inputField.interactable = enabled;
            });
        };
        option.Changed += listener;
        OptionRuntime.PresentationChanged += onPresentation;
        var cleanup = AttachCleanup(inputField.gameObject, () =>
        {
            option.Changed -= listener;
            OptionRuntime.PresentationChanged -= onPresentation;
        });
        OnFree += () => cleanup?.Dispose();

        _maxX = Math.Max(_maxX, x + rect.sizeDelta.x);
        MaxY = Math.Max(MaxY, y + rect.sizeDelta.y);
        return inputField;
    }

    private static OptionDescriptor ResolveOptionDescriptor<T>(OptionEntry<T> option)
    {
        if (option == null) return null;
        return DspCore.Options.TryGetDescriptor(option.OwnerModGuid, option.Section, option.Key, out var descriptor) ? descriptor : null;
    }

    // Author custom controls read the same option descriptor metadata as the vanilla Mod Settings tab:
    // choice display names, numeric formats, step snapping, visibility and editability.
    private static string FormatOptionLabel<T>(OptionDescriptor descriptor, ValueMapper<T> mapper, string format, T value)
    {
        if (descriptor != null && typeof(T) == typeof(string) && descriptor.Choices is { Length: > 0 })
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

    private static bool MatchesOption<T>(OptionEntry<T> option, string owner, string section, string key)
    {
        return string.Equals(owner, option.OwnerModGuid, StringComparison.Ordinal) &&
               string.Equals(section, option.Section, StringComparison.Ordinal) &&
               string.Equals(key, option.Key, StringComparison.Ordinal);
    }

    private static OptionBindingCleanup AttachCleanup(GameObject target, Action cleanup)
    {
        if (target == null) return null;
        var component = target.AddComponent<OptionBindingCleanup>();
        component?.Register(cleanup);
        return component;
    }

    private static void ApplyOptionState(OptionDescriptor descriptor, GameObject target, Action<bool> setEnable)
    {
        if (descriptor == null || target == null) return;
        if (!OptionRuntime.IsVisible(descriptor))
        {
            target.SetActive(false);
            return;
        }

        if (!target.activeSelf) target.SetActive(true);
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

internal sealed class OptionBindingCleanup : MonoBehaviour
{
    private Action _cleanup;
    private bool _disposed;

    public void Register(Action cleanup)
    {
        if (_disposed)
        {
            cleanup?.Invoke();
            return;
        }
        _cleanup += cleanup;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var cleanup = _cleanup;
        _cleanup = null;
        cleanup?.Invoke();
    }

    private void OnDestroy() => Dispose();
}
