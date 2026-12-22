# 从悬浮球打开模组设置 / Open mod settings from the HUD

[HudEntryExample.cs](HudEntryExample.cs)

## 用法

在插件初始化时用 `DspCore.Bind(this)` 取得 `mod`，调用一次 `HudEntryExample.Register(mod)`，把返回的 `IDisposable` 保存到插件字段。在插件卸载时调用 `Dispose()`。如果在初始化方法中用 `using` 包裹句柄，方法返回时入口就会消失。

把 `icons/settings.png` 放在模组资源根目录下。示例用同一个标题键和 `Options.OpenWindow` 同时登记悬浮球入口和 Ctrl+K。已有快捷键时只添加 `AddHudEntry` 一行。要打开自己的窗口，请在回调执行时取得当前游戏界面的窗口，避免捕获上一个存档中已销毁的对象。

进入游戏后，拖动 **MOD** 球改变位置。单击球展开列表，选择「打开模组设置」。切换语言后再次查看标题，再关闭「显示模组悬浮球」并用快捷键打开设置。可在 DSPCore 设置页重新显示悬浮球。释放入口句柄只会移除这一项，快捷键继续沿用玩家的改键。

## Usage

At plugin startup, obtain `mod` from `DspCore.Bind(this)`, call `HudEntryExample.Register(mod)` once and store the returned `IDisposable` in a plugin field. Dispose it at shutdown. A `using` block inside startup would remove the entry as soon as the block exits.

Place `icons/settings.png` under the mod's asset root. The example uses one title key and `Options.OpenWindow` for both the HUD entry and Ctrl+K. If you already have a shortcut, add only the `AddHudEntry` call. For your own window, resolve the current UI instance in the callback to avoid retaining a destroyed window from a previous game.

In game, drag the **MOD** button to move it. Click the button and select **Open mod settings**. Switch languages and check the title, then disable **Show mod HUD button** and open settings with the shortcut. Restore the button on the DSPCore settings page. Disposing the HUD handle removes only that entry and preserves the player's key binding.
