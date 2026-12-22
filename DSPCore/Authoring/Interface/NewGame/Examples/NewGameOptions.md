# 新游戏选项示例

本示例展示如何为模组添加星系选择界面的开关，并在新游戏创建时读取开关值应用调整。

## 适用时机

- 模组需要在开局时改变初始物资、初始科技或出生星球状态。
- 模组希望玩家在创建新游戏前明确选择是否启用某项开局调整。

## 关键参数

- `Toggle`、`Choice`、`IntRange` 和 `FloatRange` 返回 `NewGameSelection<T>`。在开局回调中用 `.Value` 或隐式转换读取当时的选择。
- 示例用 `() => lastChoice.Value` 提供开关默认值，用 `fastStart.OnChanged(...)` 记住玩家的修改。重新进入星系选择时只读默认值，手动恢复默认时仅通知发生变化的选项。
- `mod.OnNewGame(Action<GameData>)`：新游戏创建完成后执行，演示与读档不会触发。保存返回的订阅，模组卸载时调用 `Dispose()`。

Keep each `NewGameSelection<T>` and read it from `mod.OnNewGame(...)` after galaxy creation. The example reads a dynamic default and uses `OnChanged` to remember edits. Opening galaxy selection silently restores defaults. Dispose both subscriptions on unload.

## 运行时前提

- DSPCore 已随游戏启动加载，`DSPCore.Preloader.dll` 已启用。
- 星系选择界面存在原版 `sandbox-mode` 开关行；缺少该模板时只跳过界面开关，不影响回调。

## 常见误用

- 在 `OnNewGame` 之外读取开关并当作存档状态使用：开关值只保存在内存中，读档不会恢复上次选择。
- 在回调里执行耗时任务：回调在 `GameData.NewGame` 成功且存档处理器重置后同步执行，应保持轻量。
