# 新游戏选项（NewGame）

NewGame 模块让模组在星系选择界面追加自己的开关选项，并在玩家开始新游戏时收到回调，用于应用“快速开局”“跳过前置”等只在新游戏创建时生效的调整。

## 这个模块带来什么便利

- **自动挂载星系选择界面**：DSPCore 在 `UIGalaxySelect._OnOpen` 后把已注册开关克隆到原版沙盒模式开关下方，并在 `UIGalaxySelect.UpdateUIDisplay` 后同步界面状态，模组不需要自己查找界面层级或管理开关对象。
- **自动接入新游戏创建流程**：`mod.OnNewGame(...)` 注册的回调在 `GameData.SetForNewGame` 完成后执行，此时 `gameData.galaxy` 已经生成，可以直接修改星球、玩家或历史数据。
- **演示与读档不触发**：演示模式（`DSPGame.LoadDemoIndex > 0`、`DSPGame.IsMenuDemo`、`DSPGame.IsCombatCutscene`）与读档（`DSPGame.LoadFile` 非空）都不会触发新游戏回调。
- **重复注册安全**：同一模组用同一 ID 重复注册只保留一行，界面顺序保持不变；玩家已经改动过的取值不会被重复注册重置。
- **回调异常隔离**：单个模组回调抛出异常时会上报到 DSPCore 错误诊断，其余模组的回调继续执行。

## 快速上手

```csharp
var mod = DspCore.Bind(this);

mod.NewGameOptions.Toggle("fastStart", "快速开局", "开局直接解锁基础科技并补给建材。", defaultValue: false);

mod.OnNewGame(game =>
{
    if (!mod.NewGameOptions.IsEnabled("fastStart")) return;
    // 在这里修改 game.galaxy、game.history 或玩家状态。
});
```

## 行为说明

- `mod.NewGameOptions.Toggle(id, title, tip, defaultValue)` 注册一个开关并返回 `NewGameOptionDescriptor`，其中 `Id` 会自动加上 `模组 GUID:` 前缀；已经包含冒号的 ID 视为跨模组限定 ID，原样保留。
- `title` 与 `tip` 既可以直接写显示文本，也可以写已注册的本地化键；DSPCore 先按本地化键翻译，找不到时回退为原文。
- `mod.NewGameOptions.IsEnabled(id)` 在任意时刻返回当前取值，未注册的 ID 返回 `false`。
- 每次打开星系选择界面时，全部开关恢复默认值；新游戏创建后取值保留在当前进程内，直到下次打开星系选择界面。
- 开关取值只保存在内存中，不写入存档，也不参与联机同步。

## 边界

- 界面开关通过克隆原版 `sandbox-mode` 开关行实现；找不到该模板时只记录警告，不影响新游戏回调执行。
- 新游戏回调在 `GameData.SetForNewGame` 的原版逻辑之后同步执行，适合做数据调整，不适合启动长时间异步任务。
- 读档、演示和战斗过场不会触发新游戏回调；模组如果需要区分“本次存档由新游戏创建”，应自行在存档中记录状态。
