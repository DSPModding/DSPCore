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
        get => parser(DspCore.Options.GetStringForOwner(ownerModGuid, Section, Key));
        set
        {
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
    /// 将该配置项重置为默认值。
    /// Resets this option back to its default value.
    /// </summary>
    public void Reset()
    {
        Value = DefaultValue;
    }

    /// <summary>
    /// 隐式读取当前配置值，便于直接参与条件判断或表达式计算。
    /// Implicitly reads the current option value for concise conditions and expressions.
    /// </summary>
    public static implicit operator T(OptionEntry<T> entry)
    {
        return entry == null ? default! : entry.Value;
    }

    private void OnRawValueChanged(string rawValue)
    {
        var next = parser(rawValue);
        if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(cachedValue, next))
        {
            return;
        }

        cachedValue = next;
        try
        {
            Changed?.Invoke(next);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.Options", ex, new ErrorDiagnosticContext(Note: $"Option Changed handler failed: {Section}/{Key}"));
            DspCore.Logger?.LogError($"DSPCore option Changed handler failed for {Section}/{Key}: {ex}");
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
