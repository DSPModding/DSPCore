using System;
using System.Globalization;

namespace DSPCore;

/// <summary>
/// 表示一个响应式配置项句柄，支持实时读取、写回、重置以及变更通知。
/// Represents a reactive option handle supporting live reads, writes, reset, and change notifications.
/// </summary>
/// <typeparam name="T">配置值类型。Option value type.</typeparam>
public sealed class OptionEntry<T>
{
    private readonly Func<string, T> parser;
    private readonly Func<T, string> formatter;
    private readonly string ownerModGuid;
    private T cachedValue;

    internal OptionEntry(
        string section,
        string key,
        T defaultValue,
        Func<string, T> parser,
        Func<T, string> formatter)
        : this(string.Empty, section, key, defaultValue, parser, formatter)
    {
    }

    internal OptionEntry(
        string ownerModGuid,
        string section,
        string key,
        T defaultValue,
        Func<string, T> parser,
        Func<T, string> formatter)
    {
        this.ownerModGuid = OptionRegistry.NormalizeOwner(ownerModGuid);
        Section = section;
        Key = key;
        DefaultValue = defaultValue;
        this.parser = parser;
        this.formatter = formatter;
        cachedValue = parser(DspCore.Options.GetStringForOwner(this.ownerModGuid, section, key));
        DspCore.Options.SubscribeChanged(this.ownerModGuid, section, key, OnRawValueChanged);
    }

    /// <summary>
    /// 配置分区。
    /// Config section.
    /// </summary>
    public string Section { get; }

    internal string OwnerModGuid => ownerModGuid;

    /// <summary>
    /// 配置键。
    /// Config key.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// 配置默认值。
    /// Default option value.
    /// </summary>
    public T DefaultValue { get; }

    /// <summary>
    /// 当前实时配置值；设置时会同步写回底层配置并触发 Changed 事件。
    /// Gets or sets the live option value; setting writes back to the underlying config and raises Changed.
    /// </summary>
    public T Value
    {
        get => cachedValue;
        set
        {
            if (!IsFiniteValue(value))
            {
                DspCore.Logger?.LogWarning($"DSPCore option {Section}/{Key} rejected non-finite value.");
                return;
            }

            var formatted = formatter(value);
            if (!OptionRuntime.SetString(ownerModGuid, Section, Key, formatted))
            {
                DspCore.Options.SetFallbackValue(ownerModGuid, Section, Key, formatted);
            }
        }
    }

    /// <summary>
    /// 当配置值在游戏内设置页应用、重置、导入或代码修改后触发。
    /// Raised when the option value changes via the in-game settings page, reset, import, or code.
    /// </summary>
    public event Action<T>? Changed;

    /// <summary>
    /// 可选离散候选项及其显示名称；原版模组设置页与作者自定义控件按同一份元数据显示。
    /// Optional discrete choices with display names; the vanilla Mod Settings tab and author custom controls render the same metadata.
    /// </summary>
    public OptionChoice[]? Choices
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.ChoiceOptions : null;
        set => UpdateMetadata(existing => existing with
        {
            Choices = ToValues(value),
            ChoiceOptions = value
        });
    }

    /// <summary>
    /// 可选显示名称或本地化键；为空时两个设置界面都回退到配置键。
    /// Optional display name or localization key; both settings surfaces fall back to the config key when empty.
    /// </summary>
    public string? DisplayName
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.DisplayName : null;
        set => UpdateMetadata(existing => existing with { DisplayName = value });
    }

    /// <summary>
    /// 可选悬停提示文本或本地化键。
    /// Optional hover tooltip text or localization key.
    /// </summary>
    public string? Tooltip
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.Tooltip : null;
        set => UpdateMetadata(existing => existing with { Tooltip = value });
    }

    /// <summary>
    /// 可选数值显示格式，例如百分比 "P0"。
    /// Optional numeric display format such as the percent format "P0".
    /// </summary>
    public string? Format
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.Format : null;
        set => UpdateMetadata(existing => existing with { Format = value });
    }

    /// <summary>
    /// 可选可用条件；返回 false 时两个设置界面的控件都不可编辑，例如联机时禁用。
    /// Optional availability predicate; returning false disables the control in both settings surfaces, such as disabling during multiplayer.
    /// </summary>
    public Func<bool>? EnabledWhen
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.EnabledWhen : null;
        set => UpdateMetadata(existing => existing with { EnabledWhen = value });
    }

    /// <summary>
    /// 可选可见条件；返回 false 时两个设置界面都隐藏该配置项。
    /// Optional visibility predicate; returning false hides the option in both settings surfaces.
    /// </summary>
    public Func<bool>? VisibleWhen
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.VisibleWhen : null;
        set => UpdateMetadata(existing => existing with { VisibleWhen = value });
    }

    /// <summary>
    /// 可选只读条件；返回 true 时两个设置界面都显示但禁止编辑。
    /// Optional read-only predicate; returning true keeps the option visible but blocks editing in both settings surfaces.
    /// </summary>
    public Func<bool>? ReadOnlyWhen
    {
        get => Options.TryGetOption(ownerModGuid, Section, Key, out var descriptor) ? descriptor.ReadOnlyWhen : null;
        set => UpdateMetadata(existing => existing with { ReadOnlyWhen = value });
    }

    private static string[]? ToValues(OptionChoice[]? choices)
    {
        if (choices == null)
        {
            return null;
        }

        var values = new string[choices.Length];
        for (int i = 0; i < choices.Length; i++)
        {
            values[i] = choices[i]?.Value ?? string.Empty;
        }

        return values;
    }

    /// <summary>
    /// 将该配置项重置为默认值。
    /// Resets this option back to its default value.
    /// </summary>
    public void Reset()
    {
        Value = DefaultValue;
    }

    /// <summary>
    /// 显式将该配置项加入游戏原版设置窗口的「模组设置」分页中显示。
    /// Explicitly opts this option into the vanilla option window's Mod Settings tab.
    /// </summary>
    /// <param name="displayName">可选显示名称或本地化键。Optional display name or localization key.</param>
    /// <param name="order">可选同页排序值。Optional sort order within the page.</param>
    /// <param name="canReset">是否显示重置按钮。Whether to show a reset button.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> ShowInSettings(string? displayName = null, int? order = null, bool? canReset = null)
    {
        DspCore.Options.UpdateSettingsPagePresentation(ownerModGuid, Section, Key, showInSettingsPage: true, displayName, order, canReset);
        return this;
    }

    /// <summary>
    /// 将该配置项从游戏原版设置窗口的「模组设置」分页中隐藏（仍可绑定到自定义面板与持久化读写）。
    /// Hides this option from the vanilla option window's Mod Settings tab while keeping config persistence and custom-window binding intact.
    /// </summary>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> HideFromSettings()
    {
        DspCore.Options.UpdateSettingsPagePresentation(ownerModGuid, Section, Key, showInSettingsPage: false);
        return this;
    }

    /// <summary>
    /// 隐式读取当前配置值，便于直接参与条件判断或表达式计算。
    /// Implicitly reads the current option value for concise conditions and expressions.
    /// </summary>
    public static implicit operator T(OptionEntry<T> entry)
    {
        return entry == null ? default! : entry.Value;
    }

    private void UpdateMetadata(Func<OptionDescriptor, OptionDescriptor> update)
    {
        Options.UpdateOptionMetadata(ownerModGuid, Section, Key, update);
        OptionRuntime.NotifyPresentationChanged(ownerModGuid, Section, Key);
    }

    private static bool IsFiniteValue(T value)
    {
        return value switch
        {
            float single => !float.IsNaN(single) && !float.IsInfinity(single),
            double wide => !double.IsNaN(wide) && !double.IsInfinity(wide),
            _ => true
        };
    }

    private void OnRawValueChanged(string rawValue)
    {
        T next;
        try
        {
            next = parser(rawValue);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.Options", ex, new ErrorDiagnosticContext(Note: $"Option parser failed: {Section}/{Key}"));
            DspCore.Logger?.LogError($"DSPCore option parser failed for {Section}/{Key}: {ex}");
            return;
        }

        if (!IsFiniteValue(next))
        {
            DspCore.Logger?.LogWarning($"DSPCore option {Section}/{Key} ignored non-finite raw value '{rawValue}'.");
            return;
        }

        if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(cachedValue, next))
        {
            return;
        }

        cachedValue = next;
        OptionRuntime.NotifyPresentationChanged(ownerModGuid, Section, Key);
        var handlers = Changed;
        if (handlers == null)
        {
            return;
        }

        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(next);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.Options", ex, new ErrorDiagnosticContext(Note: $"Option Changed handler failed: {Section}/{Key}"));
                DspCore.Logger?.LogError($"DSPCore option Changed handler failed for {Section}/{Key}: {ex}");
            }
        }
    }

    internal static string FormatInvariant(object? value)
    {
        return value switch
        {
            null => string.Empty,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }
}
