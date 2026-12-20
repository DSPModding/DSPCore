using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - KeyBinds 用于声明可重绑定按键和触发回调。
// - 当前运行时支持单键以及简单 Ctrl/Alt/Shift 修饰键。
// - CanOverride=true 时会自动进入原版按键页。
//
// Usage:
// - Register once during plugin startup.
// - Players rebind through the vanilla key-binding page.
// - ConflictGroup only reports same-key conflicts inside the same group.
// - Keep callbacks short; expensive work should be deferred to your own update logic.
public static class KeyBindRegistrationExample
{
    public static void Register(ModContext mod)
    {
        var page = mod.OptionsPage("Example Settings", pageId: "settings");

        mod.KeyBind(
            // 使用稳定的本地 ID。Use a stable local ID.
            id: "toggle-panel",
            displayName: "Toggle Example Panel",

            // 当前格式支持类似 Ctrl+E、Alt+E、Shift+E 或单键 E。
            // Current format supports Ctrl+E, Alt+E, Shift+E, or a single key.
            defaultKey: "Ctrl+E",
            callback: ToggleExamplePanel,
            action: CoreKeyAction.Press,
            conflictGroup: 2,
            canOverride: true,
            displayPageId: page.PageId);
    }

    private static void ToggleExamplePanel()
    {
        // 在这里打开/关闭你的 UI，或者只设置状态让主逻辑稍后处理。
        // Toggle UI here, or set state and let your main logic process it later.
    }
}
