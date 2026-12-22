#nullable disable
using System;
using UnityEngine;
using static DSPCore.OptionBindingCleanup;

namespace DSPCore;

public partial class UiWindow
{
    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式布尔配置项的勾选框，窗口释放时自动退订。
    /// Adds a checkbox two-way bound to a reactive DSPCore boolean option entry, automatically unsubscribing on window free.
    /// </summary>
    internal UiCheckBox AddCheckBox(RectTransform parent, float x, float y, OptionEntry<bool> option, string label = "",
        Action<bool> onChanged = null, int fontSize = 15) =>
        CreateCheckBox(this, parent, x, y, option, label, onChanged, fontSize);

    internal static UiCheckBox CreateCheckBox(UiWindow window, RectTransform parent, float x, float y,
        OptionEntry<bool> option, string label, Action<bool> onChanged, int fontSize)
    {
        if (option == null) throw new ArgumentNullException(nameof(option));
        var descriptor = ResolveOptionDescriptor(option);
        if (string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(descriptor?.DisplayName)) label = descriptor.DisplayName;
        var cb = UiCheckBox.CreateCheckBox(parent, x, y, option, label, onChanged, Math.Max(MinFontSize, fontSize));
        ApplyOptionState(descriptor, cb.gameObject, cb.SetEnable);
        ApplyOptionTooltip(descriptor, cb.UiButton);
        Action<string, string, string> onPresentation = (owner, section, key) =>
        {
            if (cb == null || !MatchesOption(option, owner, section, key)) return;
            var current = ResolveOptionDescriptor(option);
            ApplyOptionState(current, cb.gameObject, cb.SetEnable);
            ApplyOptionTooltip(current, cb.UiButton);
        };
        AttachCleanup(cb.gameObject, window, cb.Unbind);
        cb.UnbindPresentation = () => OptionRuntime.PresentationChanged -= onPresentation;
        OptionRuntime.PresentationChanged += onPresentation;
        if (window != null) window.TrackControlBounds(x, y, new Vector2(cb.Width, cb.Height));
        return cb;
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的滑条，窗口释放时自动退订。
    /// Adds a slider two-way bound to a reactive DSPCore option entry, automatically unsubscribing on window free.
    /// </summary>
    internal UiSlider AddSlider<T>(RectTransform parent, float x, float y, OptionEntry<T> option,
        ValueMapper<T> valueMapper, Action<T> onChanged = null, string format = "G", float width = 0f) =>
        CreateSlider(this, parent, x, y, option, valueMapper, onChanged, format, width, null);

    internal static UiSlider CreateSlider<T>(UiWindow window, RectTransform parent, float x, float y, OptionEntry<T> option,
        ValueMapper<T> valueMapper, Action<T> onChanged, string format, float width, float? sideLabelWidth)
    {
        if (option == null) throw new ArgumentNullException(nameof(option));
        if (valueMapper == null) throw new ArgumentNullException(nameof(valueMapper));
        var descriptor = ResolveOptionDescriptor(option);
        string baseFormat = format;
        format = OptionRuntime.ResolveFormat(descriptor, format);
        var slider = UiSlider.CreateSlider(parent, x, y, SliderIndex(valueMapper, option.Value), valueMapper.Min, valueMapper.Max,
            format, width, sideLabelWidth);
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
        Action<float> onValueChanged = value =>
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
        AttachCleanup(slider.gameObject, window, () =>
        {
            slider.OnValueChanged -= onValueChanged;
            option.Changed -= listener;
            OptionRuntime.PresentationChanged -= onPresentation;
        });
        slider.OnValueChanged += onValueChanged;
        option.Changed += listener;
        OptionRuntime.PresentationChanged += onPresentation;

        if (window != null) window.TrackControlBounds(x, y, slider.RectTrans.sizeDelta);
        return slider;
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的离散值滑条。
    /// Adds a slider two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    internal UiSlider AddSlider<T>(RectTransform parent, float x, float y, OptionEntry<T> option, T[] valueList,
        Action<T> onChanged = null, string format = "G", float width = 0f)
    {
        return AddSlider(parent, x, y, option, new ArrayMapper<T>(valueList), onChanged, format, width);
    }

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的侧边标签滑条，窗口释放时自动退订。
    /// Adds a side-labeled slider two-way bound to a reactive DSPCore option entry, automatically unsubscribing on window free.
    /// </summary>
    internal UiSideSlider AddSideSlider<T>(RectTransform parent, float x, float y, OptionEntry<T> option,
        ValueMapper<T> valueMapper, Action<T> onChanged = null, string format = "G", float width = 0f, float textWidth = 0f) =>
        (UiSideSlider)CreateSlider(this, parent, x, y, option, valueMapper, onChanged, format, width, textWidth);

    /// <summary>
    /// 创建并双向绑定到 DSPCore 响应式配置项的离散值侧边标签滑条。
    /// Adds a side-labeled slider two-way bound to a reactive DSPCore option entry using an ordered value array.
    /// </summary>
    internal UiSideSlider AddSideSlider<T>(RectTransform parent, float x, float y, OptionEntry<T> option, T[] valueList,
        Action<T> onChanged = null, string format = "G", float width = 0f, float textWidth = 0f)
    {
        return AddSideSlider(parent, x, y, option, new ArrayMapper<T>(valueList), onChanged, format, width, textWidth);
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

public static partial class Ui
{
    /// <summary>创建双向绑定布尔选项的勾选框，默认显示选项名。Creates a two-way checkbox using the boolean option's display name by default.</summary>
    public static UiCheckBox CheckBox(RectTransform parent, float x, float y, OptionEntry<bool> option, string label = "",
        Action<bool> onChanged = null, int fontSize = 15) =>
        UiWindow.CreateCheckBox(FindWindow(parent), parent, x, y, option, label, onChanged, fontSize);

    /// <summary>按指定映射器双向绑定滑条，传入侧边标签宽度可切换样式。Binds a slider through a value mapper with an optional side label width.</summary>
    public static UiSlider Slider<T>(RectTransform parent, float x, float y, OptionEntry<T> option,
        UiWindow.ValueMapper<T> valueMapper, Action<T> onChanged = null, string format = "G", float width = 0f,
        float? sideLabelWidth = null) =>
        UiWindow.CreateSlider(FindWindow(parent), parent, x, y, option, valueMapper, onChanged, format, width, sideLabelWidth);

    /// <summary>使用离散值的排序副本双向绑定滑条。Binds a slider to a sorted copy of the discrete values.</summary>
    public static UiSlider Slider<T>(RectTransform parent, float x, float y, OptionEntry<T> option, T[] valueList,
        Action<T> onChanged = null, string format = "G", float width = 0f, float? sideLabelWidth = null) =>
        Slider(parent, x, y, option, new UiWindow.ArrayMapper<T>(valueList), onChanged, format, width, sideLabelWidth);
}
