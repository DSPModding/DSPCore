# TechUnlockEffect

本场景用于给科技添加原版没有的解锁效果键，并在科技面板显示对应说明文本。

## 适用时机

- 科技的 `UnlockFunctions` 写入了一个原版不识别、且不小于 100 的效果键。
- 科技解锁时需要执行模组逻辑，例如刷新上限或校验状态。
- 科技面板需要为这个效果键显示一行说明，原版已有文本继续保留。

## 关键参数

- `effectKey`：写入 `TechProto.UnlockFunctions` 的效果键，最小为 100。
- `mod` 来自插件首次绑定，自动提供冲突诊断所需的模组归属。
- `addSlots` 由示例调用方提供，用于实际增加栏位。
- `callback`：`mod.RegisterTechUnlockEffect` 的回调，参数为游戏历史、`UnlockValues` 数值和科技等级。
- `text`：`mod.RegisterTechUnlockEffect` 的提供器，参数为科技原型和该条目的数值，返回一行文本。

## 运行时前提

`mod.RegisterTechUnlockEffect` 在 `GameHistoryData.UnlockTechFunction` 之后触发，因此只覆盖解锁时游戏走该入口的效果键。`mod.RegisterTechUnlockEffect` 在 `TechProto.UnlockFunctionText` 之后追加文本：原版文本保留在前，自定义行按 `UnlockFunctions` 顺序追加到末尾。所有模组都未注册时，两处补丁不会安装。

## 冲突与误用

- 同一效果键被另一个模组注册时，保留先注册者，后注册调用返回 `false` 并记录 `tech.unlockEffect.conflict` 诊断；同一模组重复注册会覆盖自己的回调或文本。
- 效果键小于 100 时会抛出 `ArgumentOutOfRangeException`。
- 文本提供器在科技面板刷新时调用，请保持轻量，避免在其中做重计算。

代码示例见 `TechUnlockEffectExample.cs`。
