using BepInEx.Configuration;

namespace DSPCore;

/// <summary>
/// 表示一个已注册的 DSPCore 设置页面上下文。
/// Represents a registered DSPCore option page context.
/// </summary>
public sealed class OptionPage
{
    private readonly bool defaultShowInSettings;

    internal OptionPage(OptionPageDescriptor descriptor, bool defaultShowInSettings = false)
    {
        Descriptor = descriptor;
        this.defaultShowInSettings = defaultShowInSettings;
    }

    /// <summary>
    /// 返回一个页面视图，在模组设置中显示通过该视图及其分区绑定的选项。
    /// Returns a page view that shows options bound through it or its sections in Mod Settings.
    /// </summary>
    public OptionPage ShowInSettings() => defaultShowInSettings ? this : new OptionPage(Descriptor, true);

    internal OptionPageDescriptor Descriptor { get; }

    /// <summary>
    /// 页面稳定 ID。
    /// Stable page ID.
    /// </summary>
    public string PageId => Descriptor.PageId;

    /// <summary>
    /// 所属模组 GUID。
    /// Owner mod GUID.
    /// </summary>
    public string OwnerModGuid => Descriptor.OwnerModGuid;

    /// <summary>
    /// 页面标题。
    /// Page title.
    /// </summary>
    public string Title => Descriptor.Title;

    /// <summary>
    /// 获取页面内的配置分区上下文。
    /// Gets an option section context within this page.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <returns>配置分区上下文。Option section context.</returns>
    public OptionSection Section(string section)
    {
        return new OptionSection(this, section);
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式字符串配置句柄。
    /// Registers and returns a reactive string option handle on this page.
    /// </summary>
    public OptionEntry<string> BindString(string section, string key, string defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindStringCore(section, key, defaultValue, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式布尔配置句柄。
    /// Registers and returns a reactive boolean option handle on this page.
    /// </summary>
    public OptionEntry<bool> BindBool(string section, string key, bool defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindBoolCore(section, key, defaultValue, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式整数配置句柄。
    /// Registers and returns a reactive integer option handle on this page.
    /// </summary>
    public OptionEntry<int> BindInt(string section, string key, int defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindIntCore(section, key, defaultValue, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式浮点配置句柄。
    /// Registers and returns a reactive floating-point option handle on this page.
    /// </summary>
    public OptionEntry<float> BindFloat(string section, string key, float defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindFloatCore(section, key, defaultValue, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式双精度浮点配置句柄。
    /// Registers and returns a reactive double-precision floating-point option handle on this page.
    /// </summary>
    public OptionEntry<double> BindDouble(string section, string key, double defaultValue, string description, OptionUi? ui = null)
    {
        return Options.BindDoubleCore(section, key, defaultValue, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式枚举配置句柄。
    /// Registers and returns a reactive enumeration option handle on this page.
    /// </summary>
    public OptionEntry<TEnum> BindEnum<TEnum>(string section, string key, TEnum defaultValue, string description, OptionUi? ui = null)
        where TEnum : struct, System.Enum
    {
        return Options.BindEnumCore(section, key, defaultValue, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个离散字符串选择句柄。
    /// Registers and returns a reactive discrete string choice handle on this page.
    /// </summary>
    public OptionEntry<string> BindChoice(string section, string key, string defaultValue, OptionChoice[] choices, string description, OptionUi? ui = null)
    {
        return Options.BindChoiceCore(section, key, defaultValue, choices, description, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个百分比配置句柄。
    /// Registers and returns a reactive percent option handle on this page.
    /// </summary>
    public OptionEntry<float> BindPercent(string section, string key, float defaultValue, string description, float step = 0.05f, OptionUi? ui = null)
    {
        return Options.BindPercentCore(section, key, defaultValue, description, step, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式整数范围配置句柄。
    /// Registers and returns a reactive integer-range option handle on this page.
    /// </summary>
    public OptionEntry<int> BindIntRange(string section, string key, int defaultValue, string description, int minimum, int maximum, int step = 1, OptionUi? ui = null)
    {
        return Options.BindIntRangeCore(section, key, defaultValue, description, minimum, maximum, step, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式浮点范围配置句柄。
    /// Registers and returns a reactive floating-point-range option handle on this page.
    /// </summary>
    public OptionEntry<float> BindFloatRange(string section, string key, float defaultValue, string description, float minimum, float maximum, float step = 0f, OptionUi? ui = null)
    {
        return Options.BindFloatRangeCore(section, key, defaultValue, description, minimum, maximum, step, WithPage(ui));
    }

    /// <summary>
    /// 在当前页面注册并返回一个响应式双精度浮点范围配置句柄。
    /// Registers and returns a reactive double-precision floating-point-range option handle on this page.
    /// </summary>
    public OptionEntry<double> BindDoubleRange(string section, string key, double defaultValue, string description, double minimum, double maximum, double step = 0d, OptionUi? ui = null)
    {
        return Options.BindDoubleRangeCore(section, key, defaultValue, description, minimum, maximum, step, WithPage(ui));
    }

    /// <summary>
    /// 直接托管已有的强类型 BepInEx ConfigEntry 到当前设置页面。
    /// Hosts an existing strongly-typed BepInEx ConfigEntry on this option page.
    /// </summary>
    public OptionEntry<T> BindExisting<T>(ConfigEntry<T> entry, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, WithPage(ui));
    }

    /// <summary>
    /// 直接托管已有的整数 ConfigEntry 并以范围滑条显示到当前设置页面。
    /// Hosts an existing integer ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<int> BindExisting(ConfigEntry<int> entry, int minimum, int maximum, int step = 1, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, minimum, maximum, step, WithPage(ui));
    }

    /// <summary>
    /// 直接托管已有的单精度浮点 ConfigEntry 并以范围滑条显示到当前设置页面。
    /// Hosts an existing float ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<float> BindExisting(ConfigEntry<float> entry, float minimum, float maximum, float step = 0f, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, minimum, maximum, step, WithPage(ui));
    }

    /// <summary>
    /// 直接托管已有的双精度浮点 ConfigEntry 并以范围滑条显示到当前设置页面。
    /// Hosts an existing double ConfigEntry as a range slider on this option page.
    /// </summary>
    public OptionEntry<double> BindExisting(ConfigEntry<double> entry, double minimum, double maximum, double step = 0d, OptionUi? ui = null)
    {
        return Options.BindExistingCore(entry, minimum, maximum, step, WithPage(ui));
    }

    internal OptionUi WithPage(OptionUi? ui, bool forceShowInSettings = false)
    {
        var metadata = ui ?? OptionUi.Empty;
        return metadata with
        {
            PageId = PageId,
            ShowInSettings = defaultShowInSettings || forceShowInSettings || metadata.ShowInSettings,
            OwnerModGuid = OwnerModGuid
        };
    }
}
