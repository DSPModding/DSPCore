using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BepInEx.Configuration;

namespace DSPCore;

/// <summary>
/// 配置项能力的短入口。
/// Short entry point for option capabilities.
/// </summary>
public static class Options
{
    /// <summary>获取当前模组的配置项注册表。Gets the option registry scoped to this mod.</summary>
    public static OptionRegistry OptionsScope(this ModContext mod) => Scope(mod.Guid);

    private const string ExportHeader = "# DSPCore options export v1";

    /// <summary>
    /// 获取指定模组 GUID 的配置项作用域注册表。
    /// Gets a mod-scoped option registry for the specified mod GUID.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <returns>模组作用域注册表。Mod-scoped registry.</returns>
    public static OptionRegistry Scope(string ownerModGuid)
    {
        return DspCore.Options.Scope(ownerModGuid);
    }

    /// <summary>
    /// 注册并读取一个字符串配置项。
    /// Registers and reads a string option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前字符串值。Current string value.</returns>
    public static string String(string section, string key, string defaultValue, string description, string? pageId = null)
    {
        Register(section, key, defaultValue, description, pageId);
        return GetString(section, key);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的字符串配置项。
    /// Registers and reads a string option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前字符串值。Current string value.</returns>
    public static string String(string section, string key, string defaultValue, string description, OptionUi? ui)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(metadata.OwnerModGuid, section, key, defaultValue, description, metadata.PageId, displayName: metadata.DisplayName, order: metadata.Order, canReset: metadata.CanReset, showInSettingsPage: metadata.ShowInSettingsPage, applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        return DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key);
    }

    /// <summary>
    /// 注册并读取一个布尔配置项。
    /// Registers and reads a boolean option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前布尔值。Current boolean value.</returns>
    public static bool Bool(string section, string key, bool defaultValue, string description, string? pageId = null)
    {
        Register(section, key, defaultValue.ToString(), description, pageId, OptionValueKind.Bool);
        return GetBool(section, key, defaultValue);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的布尔配置项。
    /// Registers and reads a boolean option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前布尔值。Current boolean value.</returns>
    public static bool Bool(string section, string key, bool defaultValue, string description, OptionUi? ui)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(metadata.OwnerModGuid, section, key, defaultValue.ToString(), description, metadata.PageId, OptionValueKind.Bool, metadata.DisplayName, order: metadata.Order, canReset: metadata.CanReset, showInSettingsPage: metadata.ShowInSettingsPage, applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        return bool.TryParse(DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key), out var value) ? value : defaultValue;
    }

    /// <summary>
    /// 注册并读取一个整数配置项。
    /// Registers and reads an integer option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public static int Int(string section, string key, int defaultValue, string description, string? pageId = null)
    {
        Register(section, key, defaultValue.ToString(CultureInfo.InvariantCulture), description, pageId, OptionValueKind.Int);
        return GetInt(section, key, defaultValue);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的整数配置项。
    /// Registers and reads an integer option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public static int Int(string section, string key, int defaultValue, string description, OptionUi? ui)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(metadata.OwnerModGuid, section, key, defaultValue.ToString(CultureInfo.InvariantCulture), description, metadata.PageId, OptionValueKind.Int, metadata.DisplayName, order: metadata.Order, canReset: metadata.CanReset, showInSettingsPage: metadata.ShowInSettingsPage, applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        return int.TryParse(DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key), out var value) ? value : defaultValue;
    }

    /// <summary>
    /// 注册并读取一个浮点配置项。
    /// Registers and reads a floating-point option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public static float Float(string section, string key, float defaultValue, string description, string? pageId = null)
    {
        Register(section, key, defaultValue.ToString(CultureInfo.InvariantCulture), description, pageId, OptionValueKind.Float);
        return GetFloat(section, key, defaultValue);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的浮点配置项。
    /// Registers and reads a floating-point option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public static float Float(string section, string key, float defaultValue, string description, OptionUi? ui)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(metadata.OwnerModGuid, section, key, defaultValue.ToString(CultureInfo.InvariantCulture), description, metadata.PageId, OptionValueKind.Float, metadata.DisplayName, order: metadata.Order, canReset: metadata.CanReset, showInSettingsPage: metadata.ShowInSettingsPage, applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        return ParseFloat(DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key), defaultValue);
    }

    /// <summary>
    /// 注册并读取一个双精度浮点配置项。
    /// Registers and reads a double-precision floating-point option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前双精度浮点值。Current double-precision value.</returns>
    public static double Double(string section, string key, double defaultValue, string description, string? pageId = null)
    {
        Register(section, key, defaultValue.ToString("R", CultureInfo.InvariantCulture), description, pageId, OptionValueKind.Double);
        return GetDouble(section, key, defaultValue);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的双精度浮点配置项。
    /// Registers and reads a double-precision floating-point option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前双精度浮点值。Current double-precision value.</returns>
    public static double Double(string section, string key, double defaultValue, string description, OptionUi? ui)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(metadata.OwnerModGuid, section, key, defaultValue.ToString("R", CultureInfo.InvariantCulture), description, metadata.PageId, OptionValueKind.Double, metadata.DisplayName, order: metadata.Order, canReset: metadata.CanReset, showInSettingsPage: metadata.ShowInSettingsPage, applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        return ParseDouble(DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key), defaultValue);
    }

    /// <summary>
    /// 注册并读取一个枚举配置项。
    /// Registers and reads an enumeration option.
    /// </summary>
    /// <typeparam name="TEnum">枚举类型。Enumeration type.</typeparam>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前枚举值。Current enumeration value.</returns>
    public static TEnum Enum<TEnum>(string section, string key, TEnum defaultValue, string description, string? pageId = null)
        where TEnum : struct, System.Enum
    {
        Register(
            section,
            key,
            defaultValue.ToString(),
            description,
            pageId,
            OptionValueKind.Enum,
            choices: System.Enum.GetNames(typeof(TEnum)));
        return GetEnum(section, key, defaultValue);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的枚举配置项。
    /// Registers and reads an enumeration option with presentation metadata.
    /// </summary>
    /// <typeparam name="TEnum">枚举类型。Enumeration type.</typeparam>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前枚举值。Current enumeration value.</returns>
    public static TEnum Enum<TEnum>(string section, string key, TEnum defaultValue, string description, OptionUi? ui)
        where TEnum : struct, System.Enum
    {
        var metadata = ui ?? OptionUi.Empty;
        DspCore.Options.Register(ApplyMetadata(new OptionDescriptor(section, key, defaultValue.ToString(), description, metadata.PageId,
            OptionValueKind.Enum, metadata.DisplayName, System.Enum.GetNames(typeof(TEnum)))
        {
            OwnerModGuid = metadata.OwnerModGuid,
            Order = metadata.Order,
            CanReset = metadata.CanReset,
            ShowInSettingsPage = metadata.ShowInSettingsPage,
            ApplyImmediately = metadata.ApplyImmediately
        }, metadata));
        return GetEnumForOwner(metadata.OwnerModGuid, section, key, defaultValue);
    }

    /// <summary>
    /// 注册并读取一个整数范围配置项。
    /// Registers and reads an integer range option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public static int IntRange(
        string section,
        string key,
        int defaultValue,
        string description,
        int minimum,
        int maximum,
        int step = 1,
        string? pageId = null)
    {
        Register(
            section,
            key,
            defaultValue.ToString(CultureInfo.InvariantCulture),
            description,
            pageId,
            OptionValueKind.IntRange,
            minimum: minimum,
            maximum: maximum,
            step: Math.Max(1, step));
        return Math.Min(maximum, Math.Max(minimum, GetInt(section, key, defaultValue)));
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的整数范围配置项。
    /// Registers and reads an integer range option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public static int IntRange(
        string section,
        string key,
        int defaultValue,
        string description,
        int minimum,
        int maximum,
        OptionUi? ui,
        int step = 1)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(
            metadata.OwnerModGuid,
            section,
            key,
            defaultValue.ToString(CultureInfo.InvariantCulture),
            description,
            metadata.PageId,
            OptionValueKind.IntRange,
            metadata.DisplayName,
            minimum: minimum,
            maximum: maximum,
            step: Math.Max(1, step),
            order: metadata.Order,
            canReset: metadata.CanReset,
            showInSettingsPage: metadata.ShowInSettingsPage,
            applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        var text = DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key);
        var parsed = int.TryParse(text, out var value) ? value : defaultValue;
        return Math.Min(maximum, Math.Max(minimum, parsed));
    }

    /// <summary>
    /// 注册并读取一个浮点范围配置项。
    /// Registers and reads a floating-point range option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public static float FloatRange(
        string section,
        string key,
        float defaultValue,
        string description,
        float minimum,
        float maximum,
        float step = 0f,
        string? pageId = null)
    {
        Register(
            section,
            key,
            defaultValue.ToString(CultureInfo.InvariantCulture),
            description,
            pageId,
            OptionValueKind.FloatRange,
            minimum: minimum,
            maximum: maximum,
            step: step);
        return Math.Min(maximum, Math.Max(minimum, GetFloat(section, key, defaultValue)));
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的浮点范围配置项。
    /// Registers and reads a floating-point range option with presentation metadata.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public static float FloatRange(
        string section,
        string key,
        float defaultValue,
        string description,
        float minimum,
        float maximum,
        OptionUi? ui,
        float step = 0f)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(
            metadata.OwnerModGuid,
            section,
            key,
            defaultValue.ToString(CultureInfo.InvariantCulture),
            description,
            metadata.PageId,
            OptionValueKind.FloatRange,
            metadata.DisplayName,
            minimum: minimum,
            maximum: maximum,
            step: step,
            order: metadata.Order,
            canReset: metadata.CanReset,
            showInSettingsPage: metadata.ShowInSettingsPage,
            applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        var value = ParseFloat(DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key), defaultValue);
        return Math.Min(maximum, Math.Max(minimum, value));
    }

    /// <summary>
    /// 注册并读取一个双精度浮点范围配置项。
    /// Registers and reads a double-precision floating-point range option.
    /// </summary>
    public static double DoubleRange(
        string section,
        string key,
        double defaultValue,
        string description,
        double minimum,
        double maximum,
        OptionUi? ui = null,
        double step = 0d)
    {
        var metadata = ui ?? OptionUi.Empty;
        RegisterOwned(
            metadata.OwnerModGuid,
            section,
            key,
            defaultValue.ToString("R", CultureInfo.InvariantCulture),
            description,
            metadata.PageId,
            OptionValueKind.DoubleRange,
            metadata.DisplayName,
            minimum: (float)minimum,
            maximum: (float)maximum,
            step: (float)step,
            order: metadata.Order,
            canReset: metadata.CanReset,
            showInSettingsPage: metadata.ShowInSettingsPage,
            applyImmediately: metadata.ApplyImmediately, metadata: metadata);
        var value = ParseDouble(DspCore.Options.GetStringForOwner(metadata.OwnerModGuid, section, key), defaultValue);
        return Math.Min(maximum, Math.Max(minimum, value));
    }

    /// <summary>
    /// 注册一个字符串配置项。
    /// Registers a string option.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="pageId">可选设置页面 ID。Optional settings page ID.</param>
    /// <param name="kind">基础控件类型。Basic control type.</param>
    /// <param name="displayName">可选显示名称。Optional display name.</param>
    /// <param name="choices">可选候选值。Optional selectable choices.</param>
    /// <param name="minimum">可选最小值。Optional minimum value.</param>
    /// <param name="maximum">可选最大值。Optional maximum value.</param>
    /// <param name="step">可选步进值。Optional step value.</param>
    /// <param name="order">同页内排序值。Sort order within the page.</param>
    /// <param name="canReset">是否显示重置按钮。Whether to show a reset button.</param>
    public static void Register(
        string section,
        string key,
        string defaultValue,
        string description,
        string? pageId = null,
        OptionValueKind kind = OptionValueKind.String,
        string? displayName = null,
        string[]? choices = null,
        float? minimum = null,
        float? maximum = null,
        float? step = null,
        int order = 0,
        bool canReset = false)
    {
        RegisterOwned(string.Empty, section, key, defaultValue, description, pageId, kind, displayName, choices,
            minimum, maximum, step, order, canReset);
    }

    private static void RegisterOwned(
        string ownerModGuid,
        string section,
        string key,
        string defaultValue,
        string description,
        string? pageId = null,
        OptionValueKind kind = OptionValueKind.String,
        string? displayName = null,
        string[]? choices = null,
        float? minimum = null,
        float? maximum = null,
        float? step = null,
        int order = 0,
        bool canReset = false,
        bool showInSettingsPage = false,
        bool applyImmediately = false,
        OptionUi? metadata = null)
    {
        DspCore.Options.Register(ApplyMetadata(new OptionDescriptor(section, key, defaultValue, description, pageId, kind, displayName, choices, minimum, maximum, step)
        {
            OwnerModGuid = OptionRegistry.NormalizeOwner(ownerModGuid),
            Order = order,
            CanReset = canReset,
            ShowInSettingsPage = showInSettingsPage,
            ApplyImmediately = applyImmediately
        }, metadata));
    }

    private static OptionDescriptor ApplyMetadata(OptionDescriptor descriptor, OptionUi? metadata)
    {
        if (metadata == null) return descriptor;
        var choices = metadata.Choices;
        return descriptor with
        {
            Tooltip = metadata.Tooltip,
            Format = metadata.Format,
            ChoiceOptions = choices,
            Choices = choices == null ? descriptor.Choices : ToChoiceValues(choices),
            EnabledWhen = metadata.EnabledWhen,
            VisibleWhen = metadata.VisibleWhen,
            ReadOnlyWhen = metadata.ReadOnlyWhen
        };
    }

    private static string[]? ToChoiceValues(OptionChoice[]? choices)
    {
        if (choices == null) return null;
        var values = new string[choices.Length];
        for (int i = 0; i < choices.Length; i++)
        {
            values[i] = choices[i]?.Value ?? string.Empty;
        }

        return values;
    }

    internal static bool TryGetOption(string? ownerModGuid, string section, string key, out OptionDescriptor descriptor)
    {
        return DspCore.Options.TryGetDescriptor(ownerModGuid, section, key, out descriptor);
    }

    internal static void UpdateOptionMetadata(string? ownerModGuid, string section, string key, Func<OptionDescriptor, OptionDescriptor> update)
    {
        DspCore.Options.UpdateDescriptor(ownerModGuid, section, key, update);
    }

    /// <summary>
    /// 注册并返回一个离散字符串选择配置句柄，候选项可携带显示名称。
    /// Registers and returns a reactive discrete string choice handle whose choices may carry display names.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值，应为候选项原始值之一。Default value, expected to be one of the choice raw values.</param>
    /// <param name="choices">候选值及显示名称。Choices with display names.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前选择值句柄。Reactive handle for the selected value.</returns>
    public static OptionEntry<string> BindChoice(string section, string key, string defaultValue, OptionChoice[] choices, string description, OptionUi? ui = null)
    {
        if (choices == null) throw new ArgumentNullException(nameof(choices));
        if (choices.Length == 0) throw new ArgumentException("At least one choice is required.", nameof(choices));
        var metadata = ui ?? OptionUi.Empty;
        var values = ToChoiceValues(choices);
        RegisterOwned(
            metadata.OwnerModGuid,
            section,
            key,
            defaultValue ?? string.Empty,
            description,
            metadata.PageId,
            OptionValueKind.Enum,
            metadata.DisplayName,
            values,
            order: metadata.Order,
            canReset: metadata.CanReset,
            showInSettingsPage: metadata.ShowInSettingsPage,
            applyImmediately: metadata.ApplyImmediately,
            metadata: metadata with { Choices = choices });
        return new OptionEntry<string>(
            metadata.OwnerModGuid,
            section,
            key,
            defaultValue ?? string.Empty,
            raw => raw ?? defaultValue ?? string.Empty,
            value => value ?? string.Empty);
    }

    /// <summary>
    /// 注册并返回一个百分比配置句柄，值域 0..1，界面按百分比格式显示并按步进对齐。
    /// Registers and returns a reactive percent option handle with a 0..1 range, percent formatting and step snapping.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认比例值，0 到 1 之间。Default fraction between 0 and 1.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="step">比例步进值，默认 0.05 即 5%。Fraction step; defaults to 0.05, which is 5%.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前比例值句柄。Reactive handle for the fraction value.</returns>
    public static OptionEntry<float> BindPercent(string section, string key, float defaultValue, string description, float step = 0.05f, OptionUi? ui = null)
    {
        var metadata = ui ?? OptionUi.Empty;
        var clampedStep = step > 0f ? step : 0.05f;
        var format = string.IsNullOrEmpty(metadata.Format) ? "P0" : metadata.Format!;
        FloatRange(section, key, defaultValue, description, 0f, 1f, metadata with { Format = format }, clampedStep);
        return new OptionEntry<float>(
            metadata.OwnerModGuid,
            section,
            key,
            Math.Min(1f, Math.Max(0f, defaultValue)),
            raw =>
            {
                var parsed = float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
                return Math.Min(1f, Math.Max(0f, parsed));
            },
            value => Math.Min(1f, Math.Max(0f, value)).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 打开原版设置窗口并切到 DSPCore 设置分页。
    /// Opens the vanilla option window and selects the DSPCore settings tab.
    /// </summary>
    public static void OpenWindow()
    {
        OptionRuntime.OpenWindow();
    }

    /// <summary>
    /// 兼容旧入口；GlobalSaves 不再提供玩家窗口。
    /// Compatibility entry; GlobalSaves no longer exposes a player-facing window.
    /// </summary>
    [Obsolete("GlobalSaves no longer has a player-facing window.")]
    public static void OpenGlobalSavesWindow()
    {
        OptionRuntime.OpenGlobalSavesWindow();
    }

    /// <summary>
    /// 导出所有已注册配置项的当前值快照。
    /// Exports current values of all registered options.
    /// </summary>
    /// <returns>配置值快照。Option value snapshots.</returns>
    public static IReadOnlyList<OptionValueSnapshot> ExportValues()
    {
        return ExportValues(DspCore.Options);
    }

    internal static IReadOnlyList<OptionValueSnapshot> ExportValues(OptionRegistry registry)
    {
        return registry.GetAll()
            .OrderBy(option => option.OwnerModGuid, StringComparer.Ordinal)
            .ThenBy(option => option.Section, StringComparer.Ordinal)
            .ThenBy(option => option.Key, StringComparer.Ordinal)
            .Select(option => new OptionValueSnapshot(option.Section, option.Key, registry.GetStringForOwner(option.OwnerModGuid, option.Section, option.Key))
            {
                OwnerModGuid = option.OwnerModGuid ?? string.Empty
            })
            .ToArray();
    }

    /// <summary>
    /// 导出所有已注册配置项的文本快照。
    /// Exports a text snapshot of all registered options.
    /// </summary>
    /// <returns>可传给 ImportText 的文本。Text that can be passed to ImportText.</returns>
    public static string ExportText()
    {
        return ExportText(DspCore.Options);
    }

    internal static string ExportText(OptionRegistry registry)
    {
        var builder = new StringBuilder();
        builder.AppendLine(ExportHeader);
        foreach (var value in ExportValues(registry))
        {
            builder.Append(Encode(value.Section));
            builder.Append('\t');
            builder.Append(Encode(value.Key));
            builder.Append('\t');
            builder.Append(Encode(value.Value));
            if (!string.IsNullOrEmpty(value.OwnerModGuid))
            {
                builder.Append('\t');
                builder.Append(Encode(value.OwnerModGuid));
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    /// <summary>
    /// 导入配置值快照。
    /// Imports option value snapshots.
    /// </summary>
    /// <param name="values">配置值快照。Option value snapshots.</param>
    /// <returns>导入结果。Import result.</returns>
    public static OptionImportReport ImportValues(IEnumerable<OptionValueSnapshot> values)
    {
        return ImportValues(DspCore.Options, values);
    }

    internal static OptionImportReport ImportValues(OptionRegistry registry, IEnumerable<OptionValueSnapshot> values)
    {
        var descriptors = registry.GetAll();
        var knownKeys = new HashSet<(string Owner, string Section, string Key)>(
            descriptors.Select(option => OptionRegistry.KeyOf(option.OwnerModGuid, option.Section, option.Key)));
        var skipped = new List<string>();
        int applied = 0;

        foreach (var value in values)
        {
            var owner = OptionRegistry.NormalizeOwner(registry.OwnerModGuid);
            if (owner.Length != 0 && !string.IsNullOrEmpty(value.OwnerModGuid) && value.OwnerModGuid != owner)
            {
                skipped.Add(value.Section + "/" + value.Key + " (different owner)");
                continue;
            }
            if (owner.Length == 0)
            {
                owner = OptionRegistry.NormalizeOwner(value.OwnerModGuid);
            }

            if (owner.Length == 0)
            {
                owner = registry.ResolveOwner(value.Section, value.Key);
            }

            var key = OptionRegistry.KeyOf(owner, value.Section, value.Key);
            if (!knownKeys.Contains(key))
            {
                skipped.Add(value.Section + "/" + value.Key + " (not registered)");
                continue;
            }

            if (!OptionRuntime.SetString(owner, value.Section, value.Key, value.Value))
            {
                skipped.Add(value.Section + "/" + value.Key + " (not bound)");
                continue;
            }

            applied++;
        }

        return new OptionImportReport(applied, skipped.Count, skipped);
    }

    /// <summary>
    /// 导入由 ExportText 生成的配置文本。
    /// Imports option text generated by ExportText.
    /// </summary>
    /// <param name="text">配置文本。Option text.</param>
    /// <returns>导入结果。Import result.</returns>
    public static OptionImportReport ImportText(string text)
    {
        return ImportText(DspCore.Options, text);
    }

    internal static OptionImportReport ImportText(OptionRegistry registry, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new OptionImportReport(0, 0, Array.Empty<string>());
        }

        var values = new List<OptionValueSnapshot>();
        var skipped = new List<string>();
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split('\t');
            if ((parts.Length != 3 && parts.Length != 4) ||
                !TryDecode(parts[0], out var section) ||
                !TryDecode(parts[1], out var key) ||
                !TryDecode(parts[2], out var value) ||
                (parts.Length == 4 && !TryDecode(parts[3], out _)))
            {
                skipped.Add("line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " (invalid format)");
                continue;
            }

            var owner = string.Empty;
            if (parts.Length == 4)
            {
                TryDecode(parts[3], out owner);
            }

            values.Add(new OptionValueSnapshot(section, key, value) { OwnerModGuid = owner });
        }

        var report = ImportValues(registry, values);
        if (skipped.Count == 0)
        {
            return report;
        }

        skipped.AddRange(report.SkippedKeys);
        return new OptionImportReport(report.AppliedCount, skipped.Count, skipped);
    }

    /// <summary>
    /// 注册一个设置页面。
    /// Registers an option page.
    /// </summary>
    /// <param name="pageId">页面 ID。Page ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="title">页面标题。Page title.</param>
    /// <param name="order">排序值。Sort order.</param>
    public static void RegisterPage(string pageId, string ownerModGuid, string title, int order = 0)
    {
        DspCore.Options.RegisterPage(new OptionPageDescriptor(pageId, ownerModGuid, title, order));
    }

    /// <summary>
    /// 注册一个设置页面并返回页面上下文。
    /// Registers an option page and returns a page context.
    /// </summary>
    /// <param name="pageId">页面 ID。Page ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="title">页面标题。Page title.</param>
    /// <param name="order">排序值。Sort order.</param>
    /// <returns>设置页面上下文。Option page context.</returns>
    public static OptionPage Page(string pageId, string ownerModGuid, string title, int order = 0)
    {
        var descriptor = new OptionPageDescriptor(pageId, ownerModGuid, title, order);
        DspCore.Options.RegisterPage(descriptor);
        return new OptionPage(descriptor);
    }

    /// <summary>
    /// 注册一个设置版本。
    /// Registers a settings version.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="version">设置版本。Settings version.</param>
    public static void RegisterVersion(string ownerModGuid, string version)
    {
        DspCore.Options.RegisterVersion(new OptionVersionDescriptor(ownerModGuid, version));
    }

    /// <summary>
    /// 获取字符串配置值。
    /// Gets a string option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <returns>当前值。Current value.</returns>
    public static string GetString(string section, string key)
    {
        return DspCore.Options.GetString(section, key);
    }

    private static string Encode(string value)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
    }

    private static bool TryDecode(string value, out string decoded)
    {
        try
        {
            decoded = Encoding.UTF8.GetString(Convert.FromBase64String(value));
            return true;
        }
        catch (FormatException)
        {
            decoded = string.Empty;
            return false;
        }
    }

    /// <summary>
    /// 获取布尔配置值。
    /// Gets a boolean option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前布尔值。Current boolean value.</returns>
    public static bool GetBool(string section, string key, bool fallback = false)
    {
        return DspCore.Options.GetBool(section, key, fallback);
    }

    /// <summary>
    /// 获取整数配置值。
    /// Gets an integer option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public static int GetInt(string section, string key, int fallback = 0)
    {
        return DspCore.Options.GetInt(section, key, fallback);
    }

    /// <summary>
    /// 获取浮点配置值。
    /// Gets a floating-point option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public static float GetFloat(string section, string key, float fallback = 0f)
    {
        return DspCore.Options.GetFloat(section, key, fallback);
    }

    /// <summary>
    /// 获取双精度浮点配置值。
    /// Gets a double-precision floating-point option value.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前双精度浮点值。Current double-precision value.</returns>
    public static double GetDouble(string section, string key, double fallback = 0d)
    {
        return DspCore.Options.GetDouble(section, key, fallback);
    }

    /// <summary>
    /// 为指定配置分区绑定模组独立的 BepInEx ConfigFile，使该分区配置写入模组自身的 .cfg 文件。
    /// Binds a dedicated BepInEx ConfigFile to a section so its options persist in the mod's own .cfg file.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="config">模组的 BepInEx ConfigFile。The mod's BepInEx ConfigFile.</param>
    public static void UseConfigFile(string section, BepInEx.Configuration.ConfigFile config)
    {
        OptionRuntime.RegisterSectionConfig(string.Empty, section, config);
    }

    /// <summary>
    /// 为指定模组和配置分区绑定模组独立的 BepInEx ConfigFile。
    /// Binds a dedicated BepInEx ConfigFile to a mod and section.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="config">模组的 BepInEx ConfigFile。The mod's BepInEx ConfigFile.</param>
    public static void UseConfigFile(string ownerModGuid, string section, BepInEx.Configuration.ConfigFile config)
    {
        OptionRuntime.RegisterSectionConfig(OptionRegistry.NormalizeOwner(ownerModGuid), section, config);
    }

    /// <summary>
    /// 注册并返回一个响应式字符串配置句柄。
    /// Registers and returns a reactive string option handle.
    /// </summary>
    public static OptionEntry<string> BindString(string section, string key, string defaultValue, string description, OptionUi? ui = null)
    {
        String(section, key, defaultValue, description, ui);
        return new OptionEntry<string>(ui?.OwnerModGuid ?? string.Empty, section, key, defaultValue, raw => raw ?? defaultValue, value => value ?? string.Empty);
    }

    /// <summary>
    /// 注册并返回一个响应式布尔配置句柄。
    /// Registers and returns a reactive boolean option handle.
    /// </summary>
    public static OptionEntry<bool> BindBool(string section, string key, bool defaultValue, string description, OptionUi? ui = null)
    {
        Bool(section, key, defaultValue, description, ui);
        return new OptionEntry<bool>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw => bool.TryParse(raw, out var parsed) ? parsed : defaultValue,
            value => value.ToString());
    }

    /// <summary>
    /// 注册并返回一个响应式整数配置句柄。
    /// Registers and returns a reactive integer option handle.
    /// </summary>
    public static OptionEntry<int> BindInt(string section, string key, int defaultValue, string description, OptionUi? ui = null)
    {
        Int(section, key, defaultValue, description, ui);
        return new OptionEntry<int>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : defaultValue,
            value => value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 注册并返回一个响应式浮点配置句柄。
    /// Registers and returns a reactive floating-point option handle.
    /// </summary>
    public static OptionEntry<float> BindFloat(string section, string key, float defaultValue, string description, OptionUi? ui = null)
    {
        Float(section, key, defaultValue, description, ui);
        return new OptionEntry<float>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw => float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : defaultValue,
            value => value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 注册并返回一个响应式枚举配置句柄。
    /// Registers and returns a reactive enumeration option handle.
    /// </summary>
    public static OptionEntry<TEnum> BindEnum<TEnum>(string section, string key, TEnum defaultValue, string description, OptionUi? ui = null)
        where TEnum : struct, System.Enum
    {
        Enum(section, key, defaultValue, description, ui);
        return new OptionEntry<TEnum>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw => System.Enum.TryParse<TEnum>(raw, true, out var parsed) ? parsed : defaultValue,
            value => value.ToString());
    }

    /// <summary>
    /// 注册并返回一个响应式整数范围配置句柄。
    /// Registers and returns a reactive integer-range option handle.
    /// </summary>
    public static OptionEntry<int> BindIntRange(
        string section,
        string key,
        int defaultValue,
        string description,
        int minimum,
        int maximum,
        OptionUi? ui = null,
        int step = 1)
    {
        IntRange(section, key, defaultValue, description, minimum, maximum, ui, step);
        return new OptionEntry<int>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw =>
            {
                var parsed = int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
                return Math.Min(maximum, Math.Max(minimum, parsed));
            },
            value => Math.Min(maximum, Math.Max(minimum, value)).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 注册并返回一个响应式浮点范围配置句柄。
    /// Registers and returns a reactive floating-point-range option handle.
    /// </summary>
    public static OptionEntry<float> BindFloatRange(
        string section,
        string key,
        float defaultValue,
        string description,
        float minimum,
        float maximum,
        OptionUi? ui = null,
        float step = 0f)
    {
        FloatRange(section, key, defaultValue, description, minimum, maximum, ui, step);
        return new OptionEntry<float>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw =>
            {
                var parsed = float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
                return Math.Min(maximum, Math.Max(minimum, parsed));
            },
            value => Math.Min(maximum, Math.Max(minimum, value)).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 注册并返回一个响应式双精度浮点配置句柄。
    /// Registers and returns a reactive double-precision floating-point option handle.
    /// </summary>
    public static OptionEntry<double> BindDouble(string section, string key, double defaultValue, string description, OptionUi? ui = null)
    {
        Double(section, key, defaultValue, description, ui);
        return new OptionEntry<double>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw => ParseDouble(raw, defaultValue),
            value => value.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 注册并返回一个响应式双精度浮点范围配置句柄。
    /// Registers and returns a reactive double-precision floating-point-range option handle.
    /// </summary>
    public static OptionEntry<double> BindDoubleRange(
        string section,
        string key,
        double defaultValue,
        string description,
        double minimum,
        double maximum,
        OptionUi? ui = null,
        double step = 0d)
    {
        DoubleRange(section, key, defaultValue, description, minimum, maximum, ui, step);
        return new OptionEntry<double>(
            ui?.OwnerModGuid ?? string.Empty,
            section,
            key,
            defaultValue,
            raw =>
            {
                var parsed = ParseDouble(raw, defaultValue);
                return Math.Min(maximum, Math.Max(minimum, parsed));
            },
            value => Math.Min(maximum, Math.Max(minimum, value)).ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 直接托管已有的强类型 BepInEx ConfigEntry 并接入 DSPCore 设置页，无需重复绑定或转为字符串类型。
    /// Hosts an existing strongly-typed BepInEx ConfigEntry directly in the DSPCore settings page without rebinding or string-type conflicts.
    /// </summary>
    /// <typeparam name="T">配置值类型。Option value type.</typeparam>
    /// <param name="entry">已绑定的 BepInEx 配置项。Existing BepInEx config entry.</param>
    /// <param name="ui">可选展示元数据。Optional presentation metadata.</param>
    /// <returns>与原配置项双向同步的响应式句柄。Reactive handle synchronized directly with the existing config entry.</returns>
    public static OptionEntry<T> BindExisting<T>(ConfigEntry<T> entry, OptionUi? ui = null)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        var metadata = ui ?? OptionUi.Empty;
        var owner = OptionRegistry.NormalizeOwner(metadata.OwnerModGuid);
        var section = entry.Definition.Section;
        var key = entry.Definition.Key;
        var description = entry.Description?.Description ?? string.Empty;
        var defaultTyped = entry.DefaultValue is T typedDefault ? typedDefault : entry.Value;
        var defaultText = FormatTypedValue(defaultTyped);
        var (kind, choices) = InferKind(typeof(T));

        OptionRuntime.BindExisting(owner, section, key, entry);
        DspCore.Options.Register(ApplyMetadata(new OptionDescriptor(section, key, defaultText, description, metadata.PageId, kind, metadata.DisplayName, choices)
        {
            OwnerModGuid = owner,
            Order = metadata.Order,
            CanReset = metadata.CanReset,
            ShowInSettingsPage = metadata.ShowInSettingsPage,
            ApplyImmediately = metadata.ApplyImmediately
        }, metadata));

        return new OptionEntry<T>(
            owner,
            section,
            key,
            defaultTyped,
            raw => ParseTypedValue(raw, defaultTyped),
            FormatTypedValue);
    }

    /// <summary>
    /// 直接托管已有的整数 ConfigEntry 并以滑条范围控件接入 DSPCore 设置页。
    /// Hosts an existing integer ConfigEntry in the DSPCore settings page as a range slider.
    /// </summary>
    public static OptionEntry<int> BindExisting(ConfigEntry<int> entry, int minimum, int maximum, OptionUi? ui = null, int step = 1)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        var metadata = ui ?? OptionUi.Empty;
        var owner = OptionRegistry.NormalizeOwner(metadata.OwnerModGuid);
        var section = entry.Definition.Section;
        var key = entry.Definition.Key;
        var description = entry.Description?.Description ?? string.Empty;
        var defaultTyped = entry.DefaultValue is int typedDefault ? typedDefault : entry.Value;

        OptionRuntime.BindExisting(owner, section, key, entry);
        DspCore.Options.Register(ApplyMetadata(new OptionDescriptor(section, key, defaultTyped.ToString(CultureInfo.InvariantCulture), description,
            metadata.PageId, OptionValueKind.IntRange, metadata.DisplayName, Minimum: minimum, Maximum: maximum, Step: Math.Max(1, step))
        {
            OwnerModGuid = owner,
            Order = metadata.Order,
            CanReset = metadata.CanReset,
            ShowInSettingsPage = metadata.ShowInSettingsPage,
            ApplyImmediately = metadata.ApplyImmediately
        }, metadata));

        return new OptionEntry<int>(
            owner,
            section,
            key,
            defaultTyped,
            raw =>
            {
                var parsed = int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : defaultTyped;
                return Math.Min(maximum, Math.Max(minimum, parsed));
            },
            value => Math.Min(maximum, Math.Max(minimum, value)).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 直接托管已有的单精度浮点 ConfigEntry 并以滑条范围控件接入 DSPCore 设置页。
    /// Hosts an existing float ConfigEntry in the DSPCore settings page as a range slider.
    /// </summary>
    public static OptionEntry<float> BindExisting(ConfigEntry<float> entry, float minimum, float maximum, OptionUi? ui = null, float step = 0f)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        var metadata = ui ?? OptionUi.Empty;
        var owner = OptionRegistry.NormalizeOwner(metadata.OwnerModGuid);
        var section = entry.Definition.Section;
        var key = entry.Definition.Key;
        var description = entry.Description?.Description ?? string.Empty;
        var defaultTyped = entry.DefaultValue is float typedDefault ? typedDefault : entry.Value;

        OptionRuntime.BindExisting(owner, section, key, entry);
        DspCore.Options.Register(ApplyMetadata(new OptionDescriptor(section, key, defaultTyped.ToString("R", CultureInfo.InvariantCulture), description,
            metadata.PageId, OptionValueKind.FloatRange, metadata.DisplayName, Minimum: minimum, Maximum: maximum, Step: step)
        {
            OwnerModGuid = owner,
            Order = metadata.Order,
            CanReset = metadata.CanReset,
            ShowInSettingsPage = metadata.ShowInSettingsPage,
            ApplyImmediately = metadata.ApplyImmediately
        }, metadata));

        return new OptionEntry<float>(
            owner,
            section,
            key,
            defaultTyped,
            raw =>
            {
                var parsed = ParseFloat(raw, defaultTyped);
                return Math.Min(maximum, Math.Max(minimum, parsed));
            },
            value => Math.Min(maximum, Math.Max(minimum, value)).ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 直接托管已有的双精度浮点 ConfigEntry 并以滑条范围控件接入 DSPCore 设置页。
    /// Hosts an existing double ConfigEntry in the DSPCore settings page as a range slider.
    /// </summary>
    public static OptionEntry<double> BindExisting(ConfigEntry<double> entry, double minimum, double maximum, OptionUi? ui = null, double step = 0d)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        var metadata = ui ?? OptionUi.Empty;
        var owner = OptionRegistry.NormalizeOwner(metadata.OwnerModGuid);
        var section = entry.Definition.Section;
        var key = entry.Definition.Key;
        var description = entry.Description?.Description ?? string.Empty;
        var defaultTyped = entry.DefaultValue is double typedDefault ? typedDefault : entry.Value;

        OptionRuntime.BindExisting(owner, section, key, entry);
        DspCore.Options.Register(ApplyMetadata(new OptionDescriptor(section, key, defaultTyped.ToString("R", CultureInfo.InvariantCulture), description,
            metadata.PageId, OptionValueKind.DoubleRange, metadata.DisplayName, Minimum: (float)minimum, Maximum: (float)maximum, Step: (float)step)
        {
            OwnerModGuid = owner,
            Order = metadata.Order,
            CanReset = metadata.CanReset,
            ShowInSettingsPage = metadata.ShowInSettingsPage,
            ApplyImmediately = metadata.ApplyImmediately
        }, metadata));

        return new OptionEntry<double>(
            owner,
            section,
            key,
            defaultTyped,
            raw =>
            {
                var parsed = ParseDouble(raw, defaultTyped);
                return Math.Min(maximum, Math.Max(minimum, parsed));
            },
            value => Math.Min(maximum, Math.Max(minimum, value)).ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 获取枚举配置值。
    /// Gets an enumeration option value.
    /// </summary>
    /// <typeparam name="TEnum">枚举类型。Enumeration type.</typeparam>
    /// <param name="section">配置分区。Config section.</param>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="fallback">解析失败时的默认值。Fallback used when parsing fails.</param>
    /// <returns>当前枚举值。Current enumeration value.</returns>
    public static TEnum GetEnum<TEnum>(string section, string key, TEnum fallback)
        where TEnum : struct, System.Enum
    {
        return GetEnumForOwner(DspCore.Options.ResolveOwner(section, key), section, key, fallback);
    }

    private static TEnum GetEnumForOwner<TEnum>(string ownerModGuid, string section, string key, TEnum fallback)
        where TEnum : struct, System.Enum
    {
        var text = DspCore.Options.GetStringForOwner(ownerModGuid, section, key);
        if (System.Enum.TryParse<TEnum>(text, true, out var value))
        {
            var names = System.Enum.GetNames(typeof(TEnum));
            if (names.Any(name => name.Equals(value.ToString(), StringComparison.Ordinal)))
            {
                return value;
            }
        }

        return fallback;
    }

    private static float ParseFloat(string text, float fallback)
    {
        if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariantValue))
        {
            return invariantValue;
        }

        return float.TryParse(text, out var value) ? value : fallback;
    }

    private static double ParseDouble(string text, double fallback)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariantValue))
        {
            return invariantValue;
        }

        return double.TryParse(text, out var value) ? value : fallback;
    }

    private static (OptionValueKind Kind, string[]? Choices) InferKind(Type type)
    {
        if (type == typeof(bool)) return (OptionValueKind.Bool, null);
        if (type == typeof(int)) return (OptionValueKind.Int, null);
        if (type == typeof(float)) return (OptionValueKind.Float, null);
        if (type == typeof(double)) return (OptionValueKind.Double, null);
        if (type.IsEnum) return (OptionValueKind.Enum, System.Enum.GetNames(type));
        return (OptionValueKind.String, null);
    }

    private static string FormatTypedValue<T>(T value)
    {
        return value switch
        {
            null => string.Empty,
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            float f => f.ToString("R", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }

    private static T ParseTypedValue<T>(string raw, T fallback)
    {
        var type = typeof(T);
        if (type == typeof(string)) return (T)(object)(raw ?? string.Empty);
        if (type == typeof(bool)) return bool.TryParse(raw, out var b) ? (T)(object)b : fallback;
        if (type == typeof(int)) return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? (T)(object)i : fallback;
        if (type == typeof(float)) return (T)(object)ParseFloat(raw, fallback is float ff ? ff : 0f);
        if (type == typeof(double)) return (T)(object)ParseDouble(raw, fallback is double dd ? dd : 0d);
        if (type.IsEnum)
        {
            try
            {
                return (T)System.Enum.Parse(type, raw, ignoreCase: true);
            }
            catch
            {
                return fallback;
            }
        }

        try
        {
            return (T)Convert.ChangeType(raw, type, CultureInfo.InvariantCulture);
        }
        catch
        {
            return fallback;
        }
    }
}
