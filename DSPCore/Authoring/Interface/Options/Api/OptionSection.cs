using System;
using BepInEx.Configuration;

namespace DSPCore;

/// <summary>
/// 表示一个设置页面内的配置分区上下文。
/// Represents a config section context within an option page.
/// </summary>
public sealed class OptionSection
{
    private readonly bool defaultShowInSettings;

    internal OptionSection(OptionPage page, string section, bool defaultShowInSettings = false)
    {
        Page = page;
        SectionName = section;
        this.defaultShowInSettings = defaultShowInSettings;
    }

    /// <summary>
    /// 返回一个显式开启「显示在原版模组设置页」的同分区上下文视图。
    /// Returns a section view that explicitly opts registered options into the vanilla Mod Settings tab.
    /// </summary>
    public OptionSection ShowInSettings()
    {
        return defaultShowInSettings ? this : new OptionSection(Page, SectionName, defaultShowInSettings: true);
    }

    private OptionUi ResolveUi(OptionUi? ui) => Page.WithPage(ui, defaultShowInSettings);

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

    /// <summary>在设置页添加点击即执行且不写入配置的按钮。Adds a visible settings button that runs immediately without storing a value.</summary>
    /// <param name="key">分区内的稳定按钮键。Stable button key within this section.</param>
    /// <param name="labelKey">按钮文字的本地化键或原文。Localization key or literal button label.</param>
    /// <param name="onClick">点击时执行的操作。Action to run on click.</param>
    public void AddButton(string key, string labelKey, Action onClick)
    {
        if (string.IsNullOrWhiteSpace(SectionName)) throw new ArgumentException("Option section cannot be empty.", nameof(SectionName));
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Button key cannot be empty.", nameof(key));
        if (string.IsNullOrWhiteSpace(labelKey)) throw new ArgumentException("Button label cannot be empty.", nameof(labelKey));
        if (onClick == null) throw new ArgumentNullException(nameof(onClick));
        DspCore.Options.RegisterButton(Page, SectionName, key, labelKey, onClick);
    }

    /// <summary>
    /// 注册并返回一个响应式字符串配置句柄。
    /// Registers and returns a reactive string option handle.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    public OptionEntry<string> BindString(string key, string defaultValue, string description = "", OptionUi? ui = null)
    {
        return Options.BindStringCore(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式布尔配置句柄。
    /// Registers and returns a reactive boolean option handle.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    public OptionEntry<bool> BindBool(string key, bool defaultValue, string description = "", OptionUi? ui = null)
    {
        return Options.BindBoolCore(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式整数配置句柄。
    /// Registers and returns a reactive integer option handle.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    public OptionEntry<int> BindInt(string key, int defaultValue, string description = "", OptionUi? ui = null)
    {
        return Options.BindIntCore(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式浮点配置句柄。
    /// Registers and returns a reactive floating-point option handle.
    /// </summary>
    /// <param name="key">配置键。Config key.</param>
    /// <param name="defaultValue">默认值。Default value.</param>
    /// <param name="description">配置说明。Config description.</param>
    /// <param name="ui">展示元数据。Presentation metadata.</param>
    public OptionEntry<float> BindFloat(string key, float defaultValue, string description = "", OptionUi? ui = null)
    {
        return Options.BindFloatCore(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式双精度浮点配置句柄。
    /// Registers and returns a reactive double-precision floating-point option handle.
    /// </summary>
    public OptionEntry<double> BindDouble(string key, double defaultValue, string description = "", OptionUi? ui = null)
    {
        return Options.BindDoubleCore(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式枚举配置句柄。
    /// Registers and returns a reactive enumeration option handle.
    /// </summary>
    /// <typeparam name="TEnum">枚举类型。Enumeration type.</typeparam>
    public OptionEntry<TEnum> BindEnum<TEnum>(string key, TEnum defaultValue, string description = "", OptionUi? ui = null)
        where TEnum : struct, System.Enum
    {
        return Options.BindEnumCore(SectionName, key, defaultValue, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个离散字符串选择句柄，候选项可携带显示名称。
    /// Registers and returns a reactive discrete string choice handle whose choices may carry display names.
    /// </summary>
    public OptionEntry<string> BindChoice(string key, string defaultValue, OptionChoice[] choices, string description = "", OptionUi? ui = null)
    {
        return Options.BindChoiceCore(SectionName, key, defaultValue, choices, description, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个百分比配置句柄，值域 0..1，界面按百分比格式显示并按步进对齐。
    /// Registers and returns a reactive percent option handle with a 0..1 range, percent formatting and step snapping.
    /// </summary>
    public OptionEntry<float> BindPercent(string key, float defaultValue, string description = "", float step = 0.05f, OptionUi? ui = null)
    {
        return Options.BindPercentCore(SectionName, key, defaultValue, description, step, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式整数范围配置句柄。
    /// Registers and returns a reactive integer-range option handle.
    /// </summary>
    public OptionEntry<int> BindIntRange(string key, int defaultValue, (int Minimum, int Maximum) range, string description = "", int step = 1, OptionUi? ui = null)
    {
        return Options.BindIntRangeCore(SectionName, key, defaultValue, description, range.Minimum, range.Maximum, step, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式浮点范围配置句柄。
    /// Registers and returns a reactive floating-point-range option handle.
    /// </summary>
    public OptionEntry<float> BindFloatRange(string key, float defaultValue, (float Minimum, float Maximum) range, string description = "", float step = 0f, OptionUi? ui = null)
    {
        return Options.BindFloatRangeCore(SectionName, key, defaultValue, description, range.Minimum, range.Maximum, step, ResolveUi(ui));
    }

    /// <summary>
    /// 注册并返回一个响应式双精度浮点范围配置句柄。
    /// Registers and returns a reactive double-precision floating-point-range option handle.
    /// </summary>
    public OptionEntry<double> BindDoubleRange(string key, double defaultValue, (double Minimum, double Maximum) range, string description = "", double step = 0d, OptionUi? ui = null)
    {
        return Options.BindDoubleRangeCore(SectionName, key, defaultValue, description, range.Minimum, range.Maximum, step, ResolveUi(ui));
    }

    /// <summary>
    /// 直接托管已有的强类型 BepInEx ConfigEntry 到当前设置页，无需重复绑定。
    /// Hosts an existing strongly-typed BepInEx ConfigEntry on this option page without rebinding.
    /// </summary>
    public OptionEntry<T> BindExisting<T>(ConfigEntry<T> entry, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, ResolveUi(ui));
    }

    /// <summary>
    /// 直接托管已有的整数 ConfigEntry 并以范围滑条显示到当前设置页。
    /// Hosts an existing integer ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<int> BindExisting(ConfigEntry<int> entry, int minimum, int maximum, int step = 1, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, minimum, maximum, step, ResolveUi(ui));
    }

    /// <summary>
    /// 直接托管已有的单精度浮点 ConfigEntry 并以范围滑条显示到当前设置页。
    /// Hosts an existing float ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<float> BindExisting(ConfigEntry<float> entry, float minimum, float maximum, float step = 0f, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, minimum, maximum, step, ResolveUi(ui));
    }

    /// <summary>
    /// 直接托管已有的双精度浮点 ConfigEntry 并以范围滑条显示到当前设置页。
    /// Hosts an existing double ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<double> BindExisting(ConfigEntry<double> entry, double minimum, double maximum, double step = 0d, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, minimum, maximum, step, ResolveUi(ui));
    }
}
