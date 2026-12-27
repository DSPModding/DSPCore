# RecipeProjection

本场景用于给已有配方增加额外耗电倍率和多产物溢出策略。

## 适用时机

- 配方需要比其他配方消耗更多电力，且希望装配机窗口和配方提示同步显示。
- 多产物配方需要在某个产物满仓时继续运行，并丢弃已满产物的多余产出。

## 关键参数

- `SetPowerFactor(int)`：额外耗电倍率，默认 1；小于 1 会抛出 `ArgumentOutOfRangeException`。
- `SetOverflowMask(int)`：溢出掩码，默认 0；位 0 到 4 对应第 1 到第 5 项产物，`RecipeOverflowMasks.All`（位 5）表示全部产物。
- `RecipeOverflowMasks`：提供 `None`、`FirstProduct` 到 `FifthProduct`、`Products` 和 `All` 常量。

## 运行时前提

在 `CreateProtos`、`ModifyProtos` 或 `FinalizeProtos` 阶段完成声明。DSPCore 会在 `ProtoRegistrationRuntime.RebuildDerivedCaches()` 中按最终配方 ID 重建只读查表；装配机耗电、产物溢出和配方提示都读取这张表。

## 常见误用

- 不要在 `PostLoad` 或运行时再改声明并期望立即生效，需要等下一次缓存重建。
- 不要把 `RecipeOverflowMasks.All` 当成 31；ProjectGenesis 兼容位是 32，31 只覆盖前五项产物。
- 产物溢出只作用于多产物配方；单产物配方仍走原版停机逻辑。

代码示例见 `RecipeProjectionExample.cs`。
