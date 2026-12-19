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
    public const string ReloadPanel = "DSPCore.Options.ReloadPanel";
    public const string PanelLoaded = "DSPCore.Options.PanelLoaded";
    public const string PanelFailed = "DSPCore.Options.PanelFailed";
    public const string LayoutEditor = "DSPCore.Options.LayoutEditor";
    public const string ExportLayout = "DSPCore.Options.ExportLayout";
    public const string ExportFailed = "DSPCore.Options.ExportFailed";
    public const string SnapshotOnly = "DSPCore.Options.SnapshotOnly";
    public const string SnapshotSaved = "DSPCore.Options.SnapshotSaved";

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
        Register(LayoutEditor, "zhCN", "布局编辑器 · 配方、物品、科技、信号与窗口");
        Register(LayoutEditor, "enUS", "Layout editor · Recipes, items, techs, signals and windows");
        Register(ReloadPanel, "zhCN", "重载 UI 预览");
        Register(ReloadPanel, "enUS", "Reload UI preview");
        Register(PanelLoaded, "zhCN", "已应用 UI 预览。");
        Register(PanelLoaded, "enUS", "UI preview applied.");
        Register(PanelFailed, "zhCN", "UI 预览失败，请检查 ui-layout.json 和 BepInEx 日志。");
        Register(PanelFailed, "enUS", "UI preview failed. Check ui-layout.json and the BepInEx log.");
        Register(ExportLayout, "zhCN", "导出布局快照");
        Register(ExportLayout, "enUS", "Export layout snapshot");
        Register(ExportFailed, "zhCN", "布局快照导出失败，请查看 BepInEx 日志。");
        Register(ExportFailed, "enUS", "Layout export failed. Check the BepInEx log.");
        Register(SnapshotOnly, "zhCN", "本次仅导出了 JSON，请勿载入旧图集。");
        Register(SnapshotOnly, "enUS", "Only JSON was exported. Skip any older atlas.");
        Register(SnapshotSaved, "zhCN", "快照已保存，请手动打开：");
        Register(SnapshotSaved, "enUS", "Snapshot saved. Open this folder: ");
    }

    private static void Register(string key, string language, string value)
    {
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, language, value, DSPCorePlugin.PluginGuid));
    }
}
