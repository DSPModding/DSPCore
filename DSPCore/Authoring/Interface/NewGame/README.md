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
var mod = DspCore.Bind(this)
    .SetDisplayName("我的模组");

var fastStart = mod.NewGameOptions.Toggle("fastStart", "快速开局", tip: "开局直接解锁基础科技并补给建材。");

var subscription = mod.OnNewGame(game =>
{
    if (!fastStart) return;
    // 在这里修改 game.galaxy、game.history 或玩家状态。
});
```

保存返回的 `IDisposable`，卸载时调用 `subscription.Dispose()`。每次登记都按顺序独立执行。退订对后续分发生效，可重复调用。

要记住上次选择，可改用配置项提供开关默认值。保存 `remember`，卸载时调用 `remember.Dispose()`。

```csharp
var fastStart = mod.NewGameOptions.Toggle(
    "fastStart", "快速开局", () => myFastStartConfig.Value, tip: "快速开局提示");
var remember = fastStart.OnChanged(value => myFastStartConfig.Value = value);
```

## 行为说明

- `mod.SetDisplayName(keyOrName)` 统一设置模组开局分组和模组设置的显示名。未设置时沿用框架的显示名回退规则。
- `Toggle`、`Choice`、`IntRange`、`FloatRange` 都返回 `NewGameSelection<T>`。保留句柄，在需要时读取 `.Value` 或隐式转换为 `T`。提前把值存入 `bool` 或 `int` 等变量只得到当时的快照。
- 选项 ID 由模组上下文自动限定。不同模组可使用相同的本地 ID，传入其他模组前缀会抛出 `ArgumentException`。`IsEnabled(id)` 遵循同样的归属规则。
- `selection.OnChanged(handler)` 在玩家编辑或手动恢复默认导致值变化时按订阅顺序通知。每次订阅都返回独立的 `IDisposable`。重复注册同一选项保留已有订阅。回调抛错会记录警告，其余订阅继续执行。回调再次修改选项时，框架会跳过已过期的通知。
- `title` 与 `tip` 既可以直接写显示文本，也可以写已注册的本地化键；DSPCore 先按本地化键翻译，找不到时回退为原文。
- `mod.NewGameOptions.IsEnabled(id)` 在任意时刻返回当前取值，未注册的 ID 返回 `false`。
- 进入星系选择时静默恢复所有默认值。手动恢复默认和进入界面都会重新读取动态默认值。新游戏创建后选择保留到下次重置。
- `defaultValueProvider` 每次注册或重置只求值一次，且不在 DSPCore 内部锁内执行，可在回调中安全读取或更新其他新游戏选项；若提供方抛出异常，DSPCore 记录警告并回退到默认值（注册时为 `false`，重置时为注册时取得的值），不影响其他选项。
- 所有选项默认只保存在内存中，不写入存档，也不参与联机同步。
- 重复打开或重建模组开局子页面时，DSPCore 会保留每个原版星系创建分组在首次隐藏前的可见状态，不再二次覆盖为 `false`；关闭子页面或子页面构建失败退出时按原始状态恢复这些分组，避免返回后新游戏界面永久空白。

## 边界

- 主界面入口行通过克隆原版 `sandbox-mode` 行与 `darkFogDetailBtn` 按钮实现；找不到模板时只记录警告，不影响新游戏回调执行。
- 新游戏回调在 `GameData.NewGame` 成功且存档处理器重置后、`Lifecycle.OnNewGame` 前同步执行，适合做数据调整，不适合启动长时间异步任务。
- 读档、演示和战斗过场不会触发新游戏回调；模组如果需要区分“本次存档由新游戏创建”，应自行在存档中记录状态。

## 枚举与数值

[开局示例](Examples/NewGameOptionsExample.cs)展示 `mod.NewGameOptions.Choice`、`IntRange` 和 `FloatRange`。在 `mod.OnNewGame` 回调中读取返回对象的 `.Value`。枚举标签按枚举值顺序排列。滑条要求有限的默认值和上下界，最小值必须小于最大值。整数范围限于 ±16777216。相同声明复用已选值，同键冲突抛出异常。重新进入星系选择或恢复默认时重置。选项只在本机内存中生效。
