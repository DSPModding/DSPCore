# 增产修饰器

`Proliferators` 可以调整喷涂点数 `0..10` 的额外产出（`ExtraProduct`）、生产加速（`SpeedUp`）和耗电增幅（`PowerUsage`）。大型内容模组可以定义高点数的基础曲线，科技或平衡模组可以在同一套曲线上叠加修饰。制造台、研究站、发电和原版提示等使用 `Cargo` 表的路径会读到刷新后的数值。

## 注册和刷新

在插件 `Awake` 中调用 `mod.RegisterProliferatorModifier(id, (metric, level), (kind, value))` 设置一个点数，或调用 `mod.RegisterProliferatorModifier(id, (metric, min, max), (kind, value))` 设置包含两个端点的区间。新的声明会替换同一模组 GUID 和 ID 的旧声明。

`SetLevelBase` 为每个点数和指标设置基础增幅。有多个启用的基础声明时，优先级最大的获胜，同优先级按模组 GUID、声明 ID 的序数顺序决出。诊断会指明获胜和被覆盖的声明。`AddBonus` 增加百分点，例如 `0.05` 表示增加 5 个百分点，`Multiply` 缩放聚合后的增幅。声明数值必须为有限值：`SetLevelBase` 不得小于 0，`AddBonus` 不得小于 `-1`，`Multiply` 不得为负；越界声明在替换旧声明前即被拒绝。

DSPCore 在原型加载和读档后自动刷新。`IsEnabled` 只在刷新时求值，科技变化后可以在主线程调用 `mod.RefreshProliferators()` 立即应用。刷新基于启动时的曲线重算，所以多次刷新不会累计上一次的结果。点数 0 对应未喷涂物品，改这一层会影响读取该层的原版逻辑。

如果七张 `Cargo` 表中有表缺失或不足 11 级，DSPCore 会跳过本次写入。表恢复完整后，可调用 `mod.RefreshProliferators()` 重试。

## 聚合与精度

玩家可以在原版设置的 DSPCore 分页切换策略，选定后立即刷新。

| 策略 | 增幅计算 |
| --- | --- |
| `Additive`（默认） | 基础增幅加上全部 `AddBonus`，再乘各个 `Multiply`。 |
| `MaxOnly` | 对 `AddBonus` 和 `Multiply` 分别取最大声明值，使用默认公式。 |
| `Multiplicative` | 从 `1 + 基础增幅` 开始乘每个 `1 + AddBonus`，减 1 之后再应用各乘数。 |

额外产出取 `0..1`，按 `1/40` 取整。`incFastDivisionNumerator` 等于 `40 + 步数`，`incTable` 等于 `25 × 步数`，`incTableMilli` 等于 `incTable / 1000`。这样发电机快速除法（固定分母 40）和面板百分比会使用同一个值。生产加速和耗电增幅取 `0..4`，按千分比四舍五入。`accTableMilli` 等于 `accTable / 1000`，`powerTableRatio` 等于 `1 + powerTable / 1000`。四舍五入前会消除浮点运算产生的半步误差，使负加成和乘数得到的半步边界按符号对称取整。

DSPCore 算完七张数值表后一起写回原数组，原版每帧直接查表。刷新前 `Describe()` 会把已声明修饰器标为待刷新，刷新后显示启用状态和最近一次曲线冲突；错误诊断文本同样显示这些状态。修改器集合的注册、查询、求值和刷新快照均受锁保护。

[五点喷涂与科技解锁示例](Examples/ProliferatorTuning.md)
