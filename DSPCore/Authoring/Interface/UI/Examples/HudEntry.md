# 从悬浮球打开模组设置 / Open mod settings from the HUD

[HudEntryExample.cs](HudEntryExample.cs)

## 用法

在插件初始化时用 `DspCore.Bind(this)` 取得 `mod`，调用一次 `HudEntryExample.Register(mod)`，把返回的 `IDisposable` 保存到插件字段。在插件卸载时调用 `Dispose()`。如果在初始化方法中用 `using` 包裹句柄，方法返回时入口就会消失。

示例用同一个标题键和 `Options.OpenWindow` 同时登记纯文字入口和 Ctrl+K。已有快捷键时只添加 `mod.AddHudEntry("settings", title, Options.OpenWindow)`。同一模组重复登记相同本地编号会抛出异常。要打开自己的窗口，请在回调执行时取得当前游戏界面的窗口，避免捕获上一个存档中已销毁的对象。

若只想在玩家位于工厂时显示带图标的入口，用下面的调用替换示例的返回语句。把 `icons/settings.png` 放在模组资源根目录下。三个属性均可省略。

```csharp
return mod.AddHudEntry("settings", title, Options.OpenWindow, options =>
{
    options.IconPath = "icons/settings.png";
    options.Order = 10;
    options.VisibleWhen = () => GameMain.mainPlayer?.factory != null;
});
```

`Order` 默认是 0，较小的值排在前面，同值按模组 GUID 再按本地编号做序号比较。`VisibleWhen` 默认为可见。框架会逐帧检查，点击时也会复核，请让条件只读取已有状态并避免分配。条件抛错时仅隐藏该项，恢复后可再次显示。所有入口都隐藏时，悬浮球也会消失。

进入游戏后，拖动 **MOD** 球改变位置。单击球展开列表，选择「打开模组设置」。切换语言后再次查看标题，再关闭「显示模组悬浮球」并用快捷键打开设置。可在 DSPCore 设置页重新显示悬浮球。释放入口句柄只会移除这一项，快捷键继续沿用玩家的改键。

## Usage

At plugin startup, obtain `mod` from `DspCore.Bind(this)`, call `HudEntryExample.Register(mod)` once and store the returned `IDisposable` in a plugin field. Dispose it at shutdown. A `using` block inside startup would remove the entry as soon as the block exits.

The example uses one title key and `Options.OpenWindow` for both a text-only entry and Ctrl+K. If you already have a shortcut, add only `mod.AddHudEntry("settings", title, Options.OpenWindow)`. Duplicate local IDs within one mod throw. For your own window, resolve the current UI instance in the callback to avoid retaining a destroyed window from a previous game.

To show an icon only when the player has a factory, replace the example's return statement with the snippet above and place `icons/settings.png` under the mod's asset root. Each property is optional. Lower `Order` values appear first (default 0), with ordinal comparisons of mod GUID and local ID breaking ties. Entries are visible by default. `VisibleWhen` runs each frame and is checked again on click, so read existing state without allocating. If a predicate throws, its entry stays hidden until it recovers. The button disappears when all entries are hidden.

In game, drag the **MOD** button to move it. Click the button and select **Open mod settings**. Switch languages and check the title, then disable **Show mod HUD button** and open settings with the shortcut. Restore the button on the DSPCore settings page. Disposing the HUD handle removes only that entry and preserves the player's key binding.
