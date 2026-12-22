using System;

namespace DSPCore.Examples;

/// <summary>从悬浮球或快捷键打开模组设置。Opens mod settings from the shared HUD or a shortcut.</summary>
public static class HudEntryExample
{
    /// <summary>在插件初始化时调用一次，保存返回值并在卸载时释放。Call once at startup and dispose the returned handle at shutdown.</summary>
    public static IDisposable Register(ModContext mod)
    {
        const string title = "FactoryTools.OpenSettings";
        mod.Resources.Text(title, "zh-CN", "打开模组设置");
        mod.Resources.Text(title, "en-US", "Open mod settings");
        mod.BindKey("settings", title, "Ctrl+K", Options.OpenWindow);
        return mod.AddHudEntry("settings", title, "icons/settings.png", Options.OpenWindow);
    }
}
