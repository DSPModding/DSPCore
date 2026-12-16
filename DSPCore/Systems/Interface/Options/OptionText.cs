namespace DSPCore;

internal static class OptionText
{
    public const string Title = "DSPCore.Options.Title";
    public const string Summary = "DSPCore.Options.Summary";
    public const string Footer = "DSPCore.Options.Footer";
    public const string Close = "DSPCore.Options.Close";
    public const string NoOptions = "DSPCore.Options.NoOptions";
    public const string General = "DSPCore.Options.General";
    public const string Reset = "DSPCore.Options.Reset";
    public const string ModListHeader = "DSPCore.Options.ModListHeader";

    public static void RegisterBuiltInLocalizations()
    {
        Register(Title, "zhCN", "模组设置");
        Register(Title, "enUS", "Mod Settings");
        Register(Summary, "zhCN", "在左侧选择模组，在右侧调整其公开配置项，点击下方“应用”生效。");
        Register(Summary, "enUS", "Select a mod on the left to adjust its options, then click Apply.");
        Register(Footer, "zhCN", "修改会写入对应模组的 BepInEx 配置文件。");
        Register(Footer, "enUS", "Changes are saved to each mod's BepInEx config file.");
        Register(Close, "zhCN", "关闭");
        Register(Close, "enUS", "Close");
        Register(NoOptions, "zhCN", "当前没有已注册的模组配置项。");
        Register(NoOptions, "enUS", "No mod options registered.");
        Register(General, "zhCN", "通用");
        Register(General, "enUS", "General");
        Register(Reset, "zhCN", "重置");
        Register(Reset, "enUS", "Reset");
        Register(ModListHeader, "zhCN", "模组列表");
        Register(ModListHeader, "enUS", "Mods");
    }

    private static void Register(string key, string language, string value)
    {
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, language, value, DSPCorePlugin.PluginGuid));
    }
}
