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

mod.RegisterMatrix(boseMatrix, new Color32(51, 102, 204, 255))
   .SetShaderState(0.75f)
   .SetMetadataEquivalent(6001, 2)   // 等价于 2 个电磁矩阵
   .SetMetadataEquivalent(6002, 1);  // 等价于 1 个能量矩阵

// 查询：下标 6（原版 6 个之后）
// 下标越界时 TryGetItemId 返回 false。
if (Matrices.TryGetIndex(boseMatrix, out int index)) { /* ... */ }
int total = Matrices.Count; // 原版 6，注册 2 个为 8，注册 3 个为 9
```

在 `Awake` 中声明已知的物品编号，并确保对应 `ItemProto` 在研究站初始化前已写入 LDB。

## 运行时行为

`RegisterMatrix` 返回后可立即查询下标。`Color32` 用于研究站窗口的进度条，`SetShaderState` 指定生产动画的有限浮点状态，允许零，默认沿用第六种矩阵的状态。相同值可重复登记，冲突值会抛出异常。

## 研究站科研倍率

```csharp
mod.CreateProtos(data => data.CloneBuilding("fast-lab", 2901).ResearchSpeedMultiplier(1.5f));
```

在数据阶段创建物品或克隆建筑时声明倍率。DSPCore 在数据阶段结束后按最终入库的物品建立索引，使用相同模型的其他物品互不影响。无需注册自定义矩阵。研究站先将科研速度乘以倍率，再受库存限制，生产速度保持原值。倍率须为有限正数。相同物品重复声明相同值有效，冲突值抛出异常。换算后超过 100000 时沿用原速。仅当物品没有指定倍率时，才使用 `mod.SetResearchSpeedMultiplier(modelIndex, multiplier)` 设置的模型倍率。

## 矩阵投射

- 未注册任何自定义矩阵时，`Matrices.Count` 为 `6`，DSPCore 不修改原版 `LabComponent.matrixIds`、`matrixPoints`、`matrixShaderStates`，矩阵槽位保持原样。
- 注册后，`LabComponent.matrixIds` 扩展为 `6001..6006` 加自定义物品 ID；`matrixPoints` 与 `matrixShaderStates` 同步扩容，`matrixServed` / `matrixIncServed` 在 `LabComponent.SetFunction` 时补齐长度并保留已有库存。
- 研究速度上限、需求矩阵、库存插入、连廊传输与元数据覆盖物品都按实际矩阵下标遍历，热路径只做整数比较与查表，无装箱与分配。旧存档或旧实验室的 6 槽库存数组会在研究速度计算、需求刷新、库存插入、连廊传输和窗口更新前自动扩容并保留已有库存；任一矩阵库存为负或不足时停止研究，不会返回负速率。
- DSPCore 在预加载和科技依赖重建前刷新矩阵表与自动生成的元数据消耗。`data.CreateTech` 默认使用研究站。用 `ResearchCost.Hash(hashes, new ItemAmount(item, points))` 指定研究消耗，之后登记矩阵仍保留所选模式。用物品解锁时调用 `.LabTech(false)`。
- 晚注册发生在下次 Tick/Import 之前时，`PlanetFactory.EntityFastFillIn` 会先补齐实体携带实验室的矩阵库存数组，旧六槽不会按新的 `matrixIds` 越界；`UILabWindow._OnInit` 遇到尚未进入 `LDB` 的矩阵物品原型时把对应配方留空，不直接解引用 `maincraft`。
- 研究站窗口在矩阵模式下按图标启用状态显示额外槽位；退出矩阵模式后，自定义矩阵槽位恢复显示，超过当前矩阵数量的配方扩展槽位保留原控件显隐，不再被强制显示。
- 矩阵动画着色状态对第 7 个及之后的矩阵默认沿用原版全亮的着色状态；`LabMatrixEffect` 从等价基础矩阵克隆额外的立方体，未指定时使用第一个立方体。

建筑简报和生产统计在读取旧研究站前也会补齐数组，即使矩阵登记后尚未执行首次更新。库存和增产点数保留在原槽位。

## 边界

- 矩阵总数上限为 `12`（原版 6 个加最多 6 个自定义矩阵），超出时注册抛出 `InvalidOperationException`。
- 同一物品 ID 以相同颜色重复注册是幂等的，返回已有下标的句柄，不新增槽位；同一物品 ID 以不同颜色重复注册会抛出 `InvalidOperationException`，不会静默覆盖已有颜色。注册表写入使用锁和不可变快照，并发读取不会看到半更新状态。
- 只有已注册的自定义矩阵可以声明元数据等价关系；基础矩阵必须是原版矩阵（`6001..6006`），不能指向自身或其他自定义矩阵，未知或非原版基础矩阵会抛出 `ArgumentException`，倍率必须为正整数。
- `PropertySystem.matrixIds`（机甲属性/复活消耗）仍为原版 6 矩阵独立表，不在本模块覆盖范围内。
- `LabComponent.Import` 读入旧库存后扩展数组。存档库存按槽位排列，已有存档请保持注册顺序和矩阵集合稳定。
