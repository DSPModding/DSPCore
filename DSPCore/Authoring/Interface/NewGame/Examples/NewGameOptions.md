# 新游戏选项示例

本示例展示如何为模组添加星系选择界面的开关，并在新游戏创建时读取开关值应用调整。

## 适用时机

- 模组需要在开局时改变初始物资、初始科技或出生星球状态。
- 模组希望玩家在创建新游戏前明确选择是否启用某项开局调整。

## 关键参数

- `mod.NewGameOptions.Toggle(id, title, tip, defaultValue)`：`id` 为模组内唯一键，`title` 与 `tip` 可以写文本或本地化键，`defaultValue` 是每次打开星系选择界面时的初始状态。
- `mod.OnNewGame(Action<GameData>)`：新游戏创建完成后执行，演示与读档不会触发。保存返回的订阅，模组卸载时调用 `Dispose()`。

Register a toggle with `mod.NewGameOptions.Toggle(...)` and read it from `mod.OnNewGame(...)` after galaxy creation. Dispose the subscription on unload.

## 运行时前提

- DSPCore 已随游戏启动加载，`DSPCore.Preloader.dll` 已启用。
- 星系选择界面存在原版 `sandbox-mode` 开关行；缺少该模板时只跳过界面开关，不影响回调。

## 常见误用

- 在 `OnNewGame` 之外读取开关并当作存档状态使用：开关值只保存在内存中，读档不会恢复上次选择。
- 在回调里执行耗时任务：回调在 `GameData.NewGame` 成功且存档处理器重置后同步执行，应保持轻量。
