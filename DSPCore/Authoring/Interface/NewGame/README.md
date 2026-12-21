# 新游戏选项（NewGame）

NewGame 模块让模组在星系选择界面注册独立的新存档开局选项，并在玩家开始新游戏时收到回调，用于应用“快速开局”“跳过前置”等只在新游戏创建时生效的调整。

## 这个模块带来什么便利

- **单一入口跳转子页面**：当没有任何模组注册开局选项时，星系选择界面保持原版不变；只要有至少一个模组注册了选项，DSPCore 仅在原版沙盒模式开关下方注入**一行**`模组开局设定 → 设置模组开局 >>`入口按钮（与原版`设置黑雾势力 >>`风格一致），避免多个模组叠加导致主界面堆满开关。
- **按模组分组的可滚动子页面**：点击入口按钮后打开全屏子页面，按注册顺序依次展示每个模组的分组卡片（显示模组名称与选项数）及其下属开关与说明，支持鼠标滚轮与自动滚动条、底部`恢复默认`与`返回`，按 `Esc` 仅返回星系创建界面。
- **自动接入新游戏创建流程**：`mod.OnNewGame(...)` 注册的回调在 `GameData.NewGame` 完成后执行，此时 `gameData.galaxy` 已经生成，可以直接修改星球、玩家或历史数据。
- **演示与读档不触发**：演示模式（`DSPGame.LoadDemoIndex > 0`、`DSPGame.IsMenuDemo`、`DSPGame.IsCombatCutscene`）与读档（`DSPGame.LoadFile` 非空）都不会触发新游戏回调。
- **重复注册安全**：同一模组用同一 ID 重复注册只保留一项，界面顺序保持不变；玩家已经改动过的取值不会被重复注册重置。
- **回调异常隔离**：单个模组回调抛出异常时会上报到 DSPCore 错误诊断，其余模组的回调继续执行。

## 快速上手

```csharp
var mod = DspCore.Bind(this, ModKind.Standard)
    .SetDisplayName("我的模组");

mod.NewGameOptions.Toggle("fastStart", "快速开局", "开局直接解锁基础科技并补给建材。", defaultValue: false);

var subscription = mod.OnNewGame(game =>
{
    if (!mod.NewGameOptions.IsEnabled("fastStart")) return;
    // 在这里修改 game.galaxy、game.history 或玩家状态。
});
```

保存返回的 `IDisposable`，卸载时调用 `subscription.Dispose()`。每次登记都按顺序独立执行。退订对后续分发生效，可重复调用。

如果选项需要与 `ConfigEntry<bool>` 双向联动（记住玩家上次勾选状态），可使用动态默认值与变更回调重载：

```csharp
mod.NewGameOptions.Toggle(
    "fastStart",
    "快速开局",
    "快速开局提示",
    () => myFastStartConfig.Value,
    value => myFastStartConfig.Value = value);
```

## 行为说明

- 推荐在 `DspCore.Bind(this, ModKind.Standard)` 时通过 `mod.SetDisplayName(keyOrName)`统一声明模组的中英文友好显示名，同时复用于「模组开局设定」「模组设置」等所有 DSPCore 界面，避免直接暴露英文 DLL 名或与商店名称不一致。如需仅覆盖开局子页面标题，也可额外调用 `mod.NewGameOptions.SetModTitle(title)`。若均未指定，则依次回退到 模组设置 页面标题、BepInEx 插件名与模组 GUID。
- `mod.NewGameOptions.Toggle(id, title, tip, defaultValue)` 注册一个独立开关并返回 只读的 `NewGameOptionDescriptor`，可用 `.Value` 读取当前选择。其中 `Id` 自动加上 `模组 GUID:` 前缀；不同模组即使使用相同的本地 ID（例如都叫 `fastStart`）也彼此完全独立，互不覆盖。传入已带前缀的 ID 时，前缀必须与当前模组 GUID 完全一致；使用其他模组前缀会抛出 `ArgumentException`，不会注册或覆盖其他模组的开关，`IsEnabled(id)` 遵循同一规则。
- `title` 与 `tip` 既可以直接写显示文本，也可以写已注册的本地化键；DSPCore 先按本地化键翻译，找不到时回退为原文。
- `mod.NewGameOptions.IsEnabled(id)` 在任意时刻返回当前取值，未注册的 ID 返回 `false`。
- 每次打开星系选择界面时，全部开关恢复默认值；子页面底部的`恢复默认`按钮 同样重新调用 `defaultValueProvider`，不会使用注册时的旧快照；新游戏创建后取值保留在当前进程内，直到下次打开星系选择界面或恢复默认。
- `defaultValueProvider` 每次注册或重置只求值一次，且不在 DSPCore 内部锁内执行，可在回调中安全读取或更新其他新游戏选项；若提供方抛出异常，DSPCore 记录警告并回退到默认值（注册时为 `false`，重置时为描述对象记录的默认值），不影响其他选项。
- 开关取值默认只保存在内存中，不写入存档，也不参与联机同步。
- 重复打开或重建模组开局子页面时，DSPCore 会保留每个原版星系创建分组在首次隐藏前的可见状态，不再二次覆盖为 `false`；关闭子页面或子页面构建失败退出时按原始状态恢复这些分组，避免返回后新游戏界面永久空白。

## 边界

- 主界面入口行通过克隆原版 `sandbox-mode` 行与 `darkFogDetailBtn` 按钮实现；找不到模板时只记录警告，不影响新游戏回调执行。
- 新游戏回调在 `GameData.NewGame` 成功且存档处理器重置后、`Lifecycle.OnNewGame` 前同步执行，适合做数据调整，不适合启动长时间异步任务。
- 读档、演示和战斗过场不会触发新游戏回调；模组如果需要区分“本次存档由新游戏创建”，应自行在存档中记录状态。

## 枚举与数值

[开局示例](Examples/NewGameOptionsExample.cs)展示 `mod.NewGameOptions.Choice`、`IntRange` 和 `FloatRange`。在 `mod.OnNewGame` 回调中读取返回对象的 `.Value`。枚举标签按枚举值顺序排列。滑条要求有限的默认值和上下界，最小值必须小于最大值。整数范围限于 ±16777216。相同声明复用已选值，同键冲突抛出异常。重新进入星系选择或恢复默认时重置。选项只在本机内存中生效。
