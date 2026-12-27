# MatrixAuthoring

本场景用于把模组自己注册的物品接入 DSPCore 的研究矩阵链路。

## 适用时机

- 模组新增了研究矩阵物品，希望实验室可以研究、插入、连廊传输并显示该矩阵。
- 矩阵物品 ID 不连续（例如 `6278`、`6279`、`6280`），或需要超过原版 6 个矩阵。
- 科技树属性覆盖物品需要把自定义矩阵折算回原版基础矩阵。

## 关键参数

- `itemId`：已通过 `ProtoRegistration` 注册的矩阵物品 ID，必须为正数。
- `color`：矩阵进度条显示颜色（`Color32`）。
- `SetShaderState(0.75f)` 设置生产动画状态。`ResearchSpeedMultiplier(1.5f)` 单独作用于新研究站物品，示例里的 `mod.CreateProtos(...)` 可独立使用。
- `SetShaderState` controls production animation. The `mod.CreateProtos(...)` example scales research for the cloned lab even without custom matrices.
- `SetMetadataEquivalent(baseItemId, ratio)`：在科技属性覆盖物品中，该矩阵每个等价于 `ratio` 个 `baseItemId`；可多次调用累加多个基础矩阵，重复声明同一基础矩阵会替换倍率。

## 运行时前提

在模组 `Awake` 中调用，且早于 DSPCore 的数据阶段；此时物品 ID 已确定即可，物品原型本身随后由 `ProtoRegistration` 注册。注册顺序决定矩阵下标：原版 `6001..6006` 占 `0..5`，自定义矩阵从 `6` 开始依次分配。

## 常见误用

- 在数据阶段之后才调用 `RegisterMatrix`：研究站窗口可能已经创建，新增槽位不会出现在已打开的窗口中。
- 对未注册的物品 ID 声明矩阵：实验室初始化时会因取不到 `ItemProto` 而报错。
- 注册超过 12 个矩阵：注册会抛出 `InvalidOperationException`。
