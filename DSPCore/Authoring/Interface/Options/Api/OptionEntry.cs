using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 表示一个响应式配置项句柄，支持实时读取、写回、重置、流式元数据配置以及变更通知。
/// Represents a reactive option handle supporting live reads, writes, reset, fluent metadata configuration, and change notifications.
/// </summary>
/// <typeparam name="T">配置值类型。Option value type.</typeparam>
public sealed class OptionEntry<T>
{
    private readonly Func<string, T> parser;
    private readonly Func<T, string> formatter;
    private readonly string ownerModGuid;
    private readonly OptionRegistry.ValueSource source;
    private string cachedRaw;
    private Action<T>? changed;
    private T cachedValue;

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
        source = DspCore.Options.SourceFor(this.ownerModGuid, section, key);
        cachedRaw = source.Raw;
        cachedValue = parser(cachedRaw);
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
        get
        {
            if (OptionRuntime.PreviewValue(ownerModGuid, Section, Key) is { } raw) return parser(raw);
            if (changed == null && !ReferenceEquals(cachedRaw, source.Raw)) OnRawValueChanged(source.Raw);
            return cachedValue;
        }
        set
        {
            if (!IsFiniteValue(value))
            {
                DspCore.Logger?.LogWarning($"DSPCore option {Section}/{Key} rejected non-finite value.");
                return;
            }

            var formatted = formatter(value);
            if (!OptionRuntime.SetString(ownerModGuid, Section, Key, formatted) &&
                !OptionRuntime.TryGetString(ownerModGuid, Section, Key, out _))
            {
                DspCore.Options.SetFallbackValue(ownerModGuid, Section, Key, formatted);
            }
        }
    }

    /// <summary>
    /// 当配置值在游戏内设置页应用、重置、导入或代码修改后触发。
    /// Raised when the option value changes via the in-game settings page, reset, import, or code.
    /// </summary>
    internal event Action<T>? Changed
    {
        add
        {
            if (value == null) return;
            if (changed == null)
            {
                if (!ReferenceEquals(cachedRaw, source.Raw)) OnRawValueChanged(source.Raw);
                source.Changed += OnRawValueChanged;
            }
            changed += value;
        }
        remove
        {
            changed -= value;
            if (changed == null) source.Changed -= OnRawValueChanged;
        }
    }

    /// <summary>
    /// 流式设置显示名称或本地化键；为空时两个设置界面回退到配置键。
    /// Fluent setter for the display name or localization key; both settings surfaces fall back to the config key when empty.
    /// </summary>
    /// <param name="displayName">显示名称或本地化键。Display name or localization key.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> DisplayName(string? displayName)
    {
        return UpdateMetadata(existing => existing with { DisplayName = displayName });
    }

    /// <summary>
    /// 流式设置悬停提示文本或本地化键。
    /// Fluent setter for the hover tooltip text or localization key.
    /// </summary>
    /// <param name="tooltip">提示文本或本地化键。Tooltip text or localization key.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> Tooltip(string? tooltip)
    {
        return UpdateMetadata(existing => existing with { Tooltip = tooltip });
    }

    /// <summary>
    /// 流式设置数值显示格式，例如百分比 "P0"。
    /// Fluent setter for the numeric display format such as the percent format "P0".
    /// </summary>
    /// <param name="format">数值显示格式。Numeric display format.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> Format(string? format)
    {
        return UpdateMetadata(existing => existing with { Format = format });
    }

    /// <summary>
    /// 流式设置离散候选项及其显示名称，顺序即下拉列表与滑条顺序。
    /// Fluent setter for discrete choices with display names; the order defines dropdown and slider order.
    /// </summary>
    /// <param name="choices">候选项列表。Discrete choices.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> Choices(params OptionChoice[] choices)
    {
        OptionChoice[]? stored = choices == null || choices.Length == 0 ? null : (OptionChoice[])choices.Clone();
        return UpdateMetadata(existing => existing with { Choices = stored });
    }

    /// <summary>
    /// 流式设置可用条件；返回 false 时两个设置界面的控件都不可编辑。
    /// Fluent setter for the availability predicate; returning false disables the control in both settings surfaces.
    /// </summary>
    /// <param name="predicate">可用条件。Availability predicate.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> EnabledWhen(Func<bool>? predicate)
    {
        return UpdateMetadata(existing => existing with { EnabledWhen = predicate });
    }

    /// <summary>
    /// 流式设置可见条件；返回 false 时两个设置界面都隐藏该配置项。
    /// Fluent setter for the visibility predicate; returning false hides the option in both settings surfaces.
    /// </summary>
    /// <param name="predicate">可见条件。Visibility predicate.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> VisibleWhen(Func<bool>? predicate)
    {
        return UpdateMetadata(existing => existing with { VisibleWhen = predicate });
    }

    /// <summary>
    /// 流式设置只读条件；返回 true 时两个设置界面都显示但禁止编辑。
    /// Fluent setter for the read-only predicate; returning true keeps the option visible but blocks editing in both settings surfaces.
    /// </summary>
    /// <param name="predicate">只读条件。Read-only predicate.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> ReadOnlyWhen(Func<bool>? predicate)
    {
        return UpdateMetadata(existing => existing with { ReadOnlyWhen = predicate });
    }

    /// <summary>
    /// 流式设置同页内排序值，数值越小越靠前。
    /// Fluent setter for the sort order within the page; lower values appear earlier.
    /// </summary>
    /// <param name="order">排序值。Sort order.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> Order(int order)
    {
        return UpdateMetadata(existing => existing with { Order = order });
    }

    /// <summary>
    /// 流式设置是否在原版设置窗口的 DSPCore 分页显示重置按钮。
    /// Fluent setter for whether the DSPCore page inside the vanilla option window shows a reset button.
    /// </summary>
    /// <param name="canReset">是否显示重置按钮。Whether to show a reset button.</param>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> CanReset(bool canReset = true)
    {
        return UpdateMetadata(existing => existing with { CanReset = canReset });
    }

    /// <summary>
    /// 显式将该配置项加入游戏原版设置窗口的「模组设置」分页中显示。
    /// Explicitly opts this option into the vanilla option window's Mod Settings tab.
    /// </summary>
    public OptionEntry<T> ShowInSettings()
    {
        return UpdateMetadata(existing => existing with { ShowInSettings = true });
    }

    /// <summary>
    /// 将该配置项从游戏原版设置窗口的「模组设置」分页中隐藏，仍保留持久化读写与自定义面板绑定。
    /// Hides this option from the vanilla option window's Mod Settings tab while keeping persistence and custom-window binding intact.
    /// </summary>
    /// <returns>当前配置句柄，便于链式调用。The same option handle for fluent chaining.</returns>
    public OptionEntry<T> HideFromSettings()
    {
        return UpdateMetadata(existing => existing with { ShowInSettings = false });
    }

    /// <summary>订阅值变更，释放返回的句柄只移除本次订阅。Subscribes to value changes until the returned handle is disposed.</summary>
    public IDisposable OnChanged(Action<T> handler)
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        return new Subscription(this, handler);
    }

    private sealed class Subscription : IDisposable
    {
        private OptionEntry<T>? entry;
        private Action<T>? callback;

        internal Subscription(OptionEntry<T> entry, Action<T> callback)
        {
            this.entry = entry;
            this.callback = callback;
            entry.Changed += Invoke;
        }

        private void Invoke(T value) => callback?.Invoke(value);

        public void Dispose()
        {
            if (entry == null) return;
            entry.Changed -= Invoke;
            entry = null;
            callback = null;
        }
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
    /// 隐式读取当前配置值，便于直接参与条件判断或表达式计算。
    /// Implicitly reads the current option value for concise conditions and expressions.
    /// </summary>
    public static implicit operator T(OptionEntry<T> entry)
    {
        return entry == null ? default! : entry.Value;
    }

    private OptionEntry<T> UpdateMetadata(Func<OptionDescriptor, OptionDescriptor> update)
    {
        Options.UpdateOptionMetadata(ownerModGuid, Section, Key, update);
        OptionRuntime.NotifyPresentationChanged(ownerModGuid, Section, Key);
        return this;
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
        if (!ReferenceEquals(source.Raw, rawValue)) return;
        cachedRaw = rawValue;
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

        if (EqualityComparer<T>.Default.Equals(cachedValue, next))
        {
            return;
        }

        cachedValue = next;
        var handlers = changed;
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
}
