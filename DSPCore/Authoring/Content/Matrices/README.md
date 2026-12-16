# 研究矩阵扩展（Matrices）

Matrices 模块让模组作者把自己注册的物品声明为研究矩阵，使实验室与研究站窗口、研究进度计算、矩阵插入、矩阵连廊传输、矩阵动画和科技属性覆盖物品都能识别新增矩阵。

## 这个模块带来什么便利

- **免手写实验室 Transpiler**：DSPCore 统一改写 `LabComponent`、`FactorySystem`、`PlanetFactory.InsertInto`、`UILabWindow`、`LabMatrixEffect`、`TechProto.GenPropertyOverrideItems` 与 `GameHistoryData.Import` 中的矩阵硬编码逻辑，作者只需声明矩阵物品 ID。
- **任意物品 ID**：矩阵下标按注册顺序分配在原版 6 个矩阵（`6001..6006`）之后，支持不连续的物品 ID（例如 `6278`、`6279`、`6280`），不再依赖 `物品 ID - 6001` 的连续假设。
- **元数据等价关系**：`SetMetadataEquivalent(baseItemId, ratio)` 声明自定义矩阵在科技属性覆盖物品（`TechProto.PropertyOverrideItemArray`）中按倍率折算为基础矩阵，可累加多个基础矩阵。
- **研究站窗口自动扩容**：注册自定义矩阵后，实验室窗口自动克隆额外矩阵按钮、调整窗口尺寸并排布为三列网格，矩阵进度条使用声明的颜色。

## 快速上手

```csharp
var mod = DspCore.Bind(this);

int boseMatrix = 6278; // 换成已分配给矩阵物品的最终编号

mod.AddMatrix(boseMatrix, new Color32(51, 102, 204, 255))
   .SetMetadataEquivalent(6001, 2)   // 等价于 2 个电磁矩阵
   .SetMetadataEquivalent(6002, 1);  // 等价于 1 个能量矩阵

// 查询：下标 6（原版 6 个之后）
if (Matrices.TryGetIndex(boseMatrix, out int index)) { /* ... */ }
int total = Matrices.Count; // 原版 6，注册 2 个为 8，注册 3 个为 9
```

在 `Awake` 中声明已知的物品编号，并确保对应 `ItemProto` 在研究站初始化前已写入 LDB。

## 运行时行为

- 未注册任何自定义矩阵时，`Matrices.Count` 为 `6`，DSPCore 不修改原版 `LabComponent.matrixIds`、`matrixPoints`、`matrixShaderStates`，所有补丁走原版路径。
- 注册后，`LabComponent.matrixIds` 扩展为 `6001..6006` 加自定义物品 ID；`matrixPoints` 与 `matrixShaderStates` 同步扩容，`matrixServed` / `matrixIncServed` 在 `LabComponent.SetFunction` 时补齐长度并保留已有库存。
- 研究速度上限、需求矩阵、库存插入、连廊传输与元数据覆盖物品都按实际矩阵下标遍历，热路径只做整数比较与查表，无装箱与分配。
- 矩阵动画着色状态对第 7 个及之后的矩阵沿用原版全亮的着色状态；`LabMatrixEffect` 从等价基础矩阵克隆额外的立方体，未指定时使用第一个立方体。

## 边界

- 矩阵总数上限为 `12`（原版 6 个加最多 6 个自定义矩阵），超出时注册抛出 `InvalidOperationException`。
- 同一物品 ID 重复注册是幂等的，返回已有下标的句柄，不新增槽位。
- 只有已注册的自定义矩阵可以声明元数据等价关系，基础矩阵必须是已注册矩阵，倍率必须为正整数。
- `PropertySystem.matrixIds`（机甲属性/复活消耗）仍为原版 6 矩阵独立表，不在本模块覆盖范围内。
- `LabComponent.Import` 读入旧库存后扩展数组。存档库存按槽位排列，已有存档请保持注册顺序和矩阵集合稳定。
