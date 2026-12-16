using BepInEx.Configuration;

namespace DSPCore;

/// <summary>
/// 表示一个设置页面内的配置分区上下文。
/// Represents a config section context within an option page.
/// </summary>
public sealed class OptionSection
{
    private readonly bool defaultShowInSettingsPage;

    internal OptionSection(OptionPage page, string section, bool defaultShowInSettingsPage = false)
    {
        Page = page;
        SectionName = section;
        this.defaultShowInSettingsPage = defaultShowInSettingsPage;
    }

    /// <summary>
    /// 返回一个显式开启「显示在原版模组设置页」的同分区上下文视图。
    /// Returns a section view that explicitly opts registered options into the vanilla Mod Settings tab.
    /// </summary>
    public OptionSection ForSettingsPage()
    {
        return defaultShowInSettingsPage ? this : new OptionSection(Page, SectionName, defaultShowInSettingsPage: true);
    }

    private OptionUi ResolveUi(OptionUi? ui) => Page.WithPage(ui, defaultShowInSettingsPage);

    /// <summary>
    /// 所属设置页面上下文。
    /// Owning option page context.
    /// </summary>
    public OptionPage Page { get; }

    /// <summary>
    /// 配置分区名称。
    /// Config section name.
    /// </summary>
    public string SectionName { get; }

    /// <summary>
    /// 注册并读取一个字符串配置项。
    /// Registers and reads a string option.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前字符串值。Current string value.</returns>
    public string String(string key, string defaultValue, string description, OptionUi? ui = null)
    {
        return Options.String(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并读取一个布尔配置项。
    /// Registers and reads a boolean option.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前布尔值。Current boolean value.</returns>
    public bool Bool(string key, bool defaultValue, string description, OptionUi? ui = null)
    {
        return Options.Bool(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并读取一个整数配置项。
    /// Registers and reads an integer option.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public int Int(string key, int defaultValue, string description, OptionUi? ui = null)
    {
        return Options.Int(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并读取一个浮点配置项。
    /// Registers and reads a floating-point option.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public float Float(string key, float defaultValue, string description, OptionUi? ui = null)
    {
        return Options.Float(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并读取一个枚举配置项。
    /// Registers and reads an enumeration option.
    /// </summary>
    /// <typeparam name="TEnum">枚举类型。Enumeration type.</typeparam>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前枚举值。Current enumeration value.</returns>
    public TEnum Enum<TEnum>(string key, TEnum defaultValue, string description, OptionUi? ui = null)
        where TEnum : struct, System.Enum
    {
        return Options.Enum(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并读取一个整数范围配置项。
    /// Registers and reads an integer range option.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public int IntRange(string key, int defaultValue, string description, int minimum, int maximum, int step = 1)
    {
        return Options.IntRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(null), step);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的整数范围配置项。
    /// Registers and reads an integer range option with presentation metadata.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <returns>当前整数值。Current integer value.</returns>
    public int IntRange(string key, int defaultValue, string description, int minimum, int maximum, OptionUi? ui, int step = 1)
    {
        return Options.IntRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 注册并读取一个浮点范围配置项。
    /// Registers and reads a floating-point range option.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public float FloatRange(string key, float defaultValue, string description, float minimum, float maximum, float step = 0f)
    {
        return Options.FloatRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(null), step);
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的浮点范围配置项。
    /// Registers and reads a floating-point range option with presentation metadata.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="minimum">最小值。Minimum value.</param>
    /// <param name="maximum">最大值。Maximum value.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <param name="step">步进值。Step value.</param>
    /// <returns>当前浮点值。Current floating-point value.</returns>
    public float FloatRange(string key, float defaultValue, string description, float minimum, float maximum, OptionUi? ui, float step = 0f)
    {
        return Options.FloatRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 注册并返回一个响应式字符串配置句柄。
    /// Registers and returns a reactive string option handle.
    /// </summary>
    public OptionEntry<string> BindString(string key, string defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindString(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式布尔配置句柄。
    /// Registers and returns a reactive boolean option handle.
    /// </summary>
    public OptionEntry<bool> BindBool(string key, bool defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindBool(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式整数配置句柄。
    /// Registers and returns a reactive integer option handle.
    /// </summary>
    public OptionEntry<int> BindInt(string key, int defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindInt(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式浮点配置句柄。
    /// Registers and returns a reactive floating-point option handle.
    /// </summary>
    public OptionEntry<float> BindFloat(string key, float defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindFloat(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式枚举配置句柄。
    /// Registers and returns a reactive enumeration option handle.
    /// </summary>
    public OptionEntry<TEnum> BindEnum<TEnum>(string key, TEnum defaultValue, string description, OptionUi? ui = null)
        where TEnum : struct, System.Enum
    {
        return Options.BindEnum(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式整数范围配置句柄。
    /// Registers and returns a reactive integer-range option handle.
    /// </summary>
    public OptionEntry<int> BindIntRange(string key, int defaultValue, string description, int minimum, int maximum, OptionUi? ui = null, int step = 1)
    {
        return Options.BindIntRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 注册并返回一个响应式浮点范围配置句柄。
    /// Registers and returns a reactive floating-point-range option handle.
    /// </summary>
    public OptionEntry<float> BindFloatRange(string key, float defaultValue, string description, float minimum, float maximum, OptionUi? ui = null, float step = 0f)
    {
        return Options.BindFloatRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 注册并读取一个双精度浮点配置项。
    /// Registers and reads a double-precision floating-point option.
    /// </summary>
    public double Double(string key, double defaultValue, string description, OptionUi? ui = null)
    {
        return Options.Double(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并读取一个带展示元数据的双精度浮点范围配置项。
    /// Registers and reads a double-precision floating-point range option.
    /// </summary>
    public double DoubleRange(string key, double defaultValue, string description, double minimum, double maximum, OptionUi? ui = null, double step = 0d)
    {
        return Options.DoubleRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 注册并返回一个响应式双精度浮点配置句柄。
    /// Registers and returns a reactive double-precision floating-point option handle.
    /// </summary>
    public OptionEntry<double> BindDouble(string key, double defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindDouble(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式双精度浮点范围配置句柄。
    /// Registers and returns a reactive double-precision floating-point-range option handle.
    /// </summary>
    public OptionEntry<double> BindDoubleRange(string key, double defaultValue, string description, double minimum, double maximum, OptionUi? ui = null, double step = 0d)
    {
        return Options.BindDoubleRange(SectionName, key, defaultValue, description, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 注册并返回一个离散字符串选择句柄，候选项可携带显示名称。
    /// Registers and returns a reactive discrete string choice handle whose choices may carry display names.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值，应为候选项原始值之一。Default value, expected to be one of the choice raw values.</param>
    /// <param name="choices">候选值及显示名称。Choices with display names.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前选择值句柄。Reactive handle for the selected value.</returns>
    public OptionEntry<string> BindChoice(string key, string defaultValue, OptionChoice[] choices, string description, OptionUi? ui = null)
    {
        return Options.BindChoice(SectionName, key, defaultValue, choices, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个百分比配置句柄，值域 0..1，界面按百分比格式显示并按步进对齐。
    /// Registers and returns a reactive percent option handle with a 0..1 range, percent formatting and step snapping.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认比例值，0 到 1 之间。Default fraction between 0 and 1.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="step">比例步进值，默认 0.05 即 5%。Fraction step; defaults to 0.05, which is 5%.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    /// <returns>当前比例值句柄。Reactive handle for the fraction value.</returns>
    public OptionEntry<float> BindPercent(string key, float defaultValue, string description, float step = 0.05f, OptionUi? ui = null)
    {
        return Options.BindPercent(SectionName, key, defaultValue, description, step, ResolveUi(ui));
    }

    /// <summary>
    /// 直接托管已有的强类型 BepInEx ConfigEntry 到当前设置页，无需重复绑定。
    /// Hosts an existing strongly-typed BepInEx ConfigEntry on this option page without rebinding.
    /// </summary>
    public OptionEntry<T> BindExisting<T>(ConfigEntry<T> entry, OptionUi? ui = null)
    {
        return Options.BindExisting(entry, ResolveUi(ui));
    }

    /// <summary>
    /// 直接托管已有的整数 ConfigEntry 并以范围滑条显示到当前设置页。
    /// Hosts an existing integer ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<int> BindExisting(ConfigEntry<int> entry, int minimum, int maximum, OptionUi? ui = null, int step = 1)
    {
        return Options.BindExisting(entry, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 直接托管已有的单精度浮点 ConfigEntry 并以范围滑条显示到当前设置页。
    /// Hosts an existing float ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<float> BindExisting(ConfigEntry<float> entry, float minimum, float maximum, OptionUi? ui = null, float step = 0f)
    {
        return Options.BindExisting(entry, minimum, maximum, ResolveUi(ui), step);
    }

    /// <summary>
    /// 直接托管已有的双精度浮点 ConfigEntry 并以范围滑条显示到当前设置页。
    /// Hosts an existing double ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<double> BindExisting(ConfigEntry<double> entry, double minimum, double maximum, OptionUi? ui = null, double step = 0d)
    {
        return Options.BindExisting(entry, minimum, maximum, ResolveUi(ui), step);
    }
}
