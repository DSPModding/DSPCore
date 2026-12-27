# 量化生产过程

生产模组实现 `IProductionProcess`，就能把单台建筑的稳态净消耗、净产出和功率提供给计算器或导出工具。双方只需引用 DSPCore。概率、回流和升级效果都由生产模组计算，工具无需读取对方的存档格式或复制其模拟代码。DSPCore 按需查询过程，不添加模拟 Tick 钩子。

## 计算器查询

在 `mod.OnProtosLoaded` 或之后，只将可用结果中正净产量的 `Outputs` 纳入产物索引。每条记录保留建筑物品编号，同一过程在不同机器上的速率可能不同。机器列表为空或求值不可用时跳过。

等原型加载完成后，在游戏主线程获取快照。下面按每分钟 1800 件、4 点加速试算所有机器，省略 `History` 即可离线查询。

```csharp
var context = new ProductionEvalContext(4, ProliferatorMode.Accelerate);
foreach (var process in Production.GetProcesses())
foreach (var machine in process.MachineItemIds)
{
    var rate = process.EvaluateSafe(machine, context);
    if (!rate.IsAvailable) continue;
    foreach (var item in rate.Outputs)
        if (item.PerMinute > 0)
            System.Console.WriteLine($"{process.OwnerModGuid} / {process.ProcessId} / {machine} / {item.ItemId} = {item.PerMinute}/min");
}
```

`GetProcesses()` 每次都汇总 `LDB.recipes` 和已注册的提供器。传入 `includeVanilla: false` 会排除整个 LDB 适配器，包括写入 LDB 的模组配方。提供器在枚举中途抛错时，DSPCore 会丢弃该提供器本次返回的全部过程，按注册 GUID 报错，继续查询其他来源。`EvaluateSafe` 会按过程的 `OwnerModGuid` 记录求值异常并返回 `ProductionRateResult.Unavailable`。

| 数据 | 计算器的用法 |
|---|---|
| `OwnerModGuid`、`ProcessId` | 联合标识一个过程。LDB 过程使用 DSPCore 的 GUID 和 `recipe:<当前配方 ID>`，跨存档保存选择时应另存稳定键。 |
| `Category`、`DisplayNameKey`、`IconPath` | 按类别分组，翻译名称键，图标路径为空时由工具选用占位图。 |
| `MachineItemIds`、`Mechanisms` | 选择建筑物品 ID，按标志显示喷涂、带速或采矿设置。空建筑列表表示当前找不到匹配机器。 |
| `Inputs`、`Outputs` | 每分钟的正数净流量。同一物品先合并并抵消回流。概率过程返回期望值，允许小数。 |
| `MaxThroughputPerMinute` | 含回流的处理上限，可用于规划传送带。`null` 表示过程未提供上限。 |
| `WorkEnergyWatts`、`IdleEnergyWatts` | 单台设备工作和待机时各自的功率，单位为瓦。按工作占比加权即可求平均功率。 |

`new ProductionEvalContext()` 默认不喷涂，带速为 1800 件/分，采矿速度倍率为 1。结构体的 `default` 会把带速和采矿倍率都置零。`FactorySpeedMultiplier` 在建筑基础速度上相乘，留空时按 1 计算。`MiningSpeedMultiplier` 供声明了 `MiningSpeed` 的过程使用。若传入 `History`，LDB 适配器会调用 `RecipeUnlocked` 检查配方。工具可以传入 `GameMain.history`，也可以省略进度以规划未解锁的生产线。

## 发布过程与刷新缓存

在 `DspCore.Bind(this)` 返回的 `ModContext` 上调用 `mod.RegisterProductionProcess(process)` 即可发布一个过程。实现 `IProductionProcess` 时可继承 `ModProductionProcess(mod)` 自动取得 `OwnerModGuid`。多条过程可通过 `mod.RegisterProductionProvider(provider, providerId)` 按需列出。单独注册其他模组的过程会抛出 `ArgumentException`。若提供器返回归属不同的过程，本次查询会报告错误并跳过该提供器，其他来源继续返回。

提供器 ID 默认取模组 GUID。同一模组重复注册同名提供器会替换旧实例。单过程按 `ProcessId` 单独替换。请在同一模组内为各来源的过程分配不同的 ID，工具会收到各来源返回的全部过程。释放注册句柄会注销当前实例，重复释放或释放已被替换的句柄都不会移除新实例。

工具可缓存快照并比较 `Production.Version`。注册、替换、注销、原型缓存重建和 [Proliferators](../Proliferators/README.md) 写完 Cargo 表后，版本会自动递增。模组自己变更公式或配置后调用 `mod.NotifyProductionChanged()`。版本变化时重新获取快照并求值，切换存档、改变计算条件或解锁科技时也要更新对应结果。版本号支持并发读取和递增，读取游戏原型和模组回调时仍应遵循游戏的线程要求。

## 可选参数

用 `ProductionParameterSpec.CreateBool(key, label, defaultValue)` 声明开关。整数范围用 `CreateIntRange(key, label, (min, max), defaultValue)`，枚举用 `CreateEnum(key, label, choices, defaultValue)`。三种工厂都可以在最后传入读取当前值的回调。开关回调返回 `bool`。用对象初始化器指定 `new ProductionEvalContext { History = GameMain.history }` 或在结果上设置 `MaxThroughputPerMinute`。

`Evaluate` 应只读传入条件，直接返回单机稳态期望值。无需公开参数时，`Parameters` 返回 `Array.Empty<ProductionParameterSpec>()` 即可。要让用户试算不同配置，可以声明类似 Config 的参数，由计算器生成控件。DSPCore 不会把试算值写入模组配置。

`spec.Resolve(context)` 优先读取 `context.Parameters[spec.Key]`。没有覆盖值时才调用 `GetCurrentValue(context.History)`，没有读取器时使用 `DefaultValue`。读取器要处理 `History == null`。`context.GetParam(key, fallback)` 只查原始覆盖值。参数键和名称键须非空，默认值须合法。

| 类型 | 控件与取值 |
|---|---|
| `Bool` | 开关，值限制在 0 和 1 之间。 |
| `IntRange` | 整数滑条，越界时取最近的端点，`Max` 须大于或等于 `Min`。 |
| `Enum` | 下拉菜单，至少一个选项，每项有唯一整数值和非空名称键。未知值回退到默认选项。 |

[循环分馏塔示例](Examples/CustomProductionProcess.md) 和 [C# 代码](Examples/CustomProductionProcessExample.cs) 展示了带两个参数的单个过程、控件渲染和安全求值。

## 原版适配器与喷涂

`context.ApplyStandardProliferator(productive)` 返回速度、产出和工作功率三个倍率。它读取当前 `Cargo.accTableMilli`、`incTableMilli` 和 `powerTableRatio`，点数限制在 0 到 10 及对应数组的有效范围内，缺表时对应倍率为 1。`None` 按 0 点计算。返回值已含基础倍率，计算器无需再次给 `Evaluate` 的结果乘增产倍率。

- 制造类建筑按 `assemblerRecipeType` 匹配。研究配方使用研究站的 `labAssembleSpeed`。两种速度都以 10000 为一倍速，每分钟有 3600 个 Tick。正常周期需要 `TimeSpend × 10000` 进度，额外周期需要 `TimeSpend × 100000` 进度。只有正常周期消耗原料。制造台使用 `SetPowerFactor` 倍率至少为 2 的配方时，先按当前速度计入配方额外耗电。工作能耗按 `powerTable` 的千分比做整数除法，再乘 60 换成瓦，待机能耗不随喷涂改变。
- 可增产配方选择 `ExtraProducts` 时，额外进度按 `速度 × incTableMilli[点数] × 10` 计算。若 `recipe.productive` 为假，选择增产也会走加速分支，按 `速度 × (1 + accTableMilli[点数])` 同时提高消耗和产出。两条分支都按游戏规则加 0.1 后截断为整数，并在极大速度倍率下封顶，避免溢出反转投入产出。
- [配方类别](../../Content/GameEnums/README.md) 按与选择器相同的建筑物品编号和配方编号匹配。复合机器可加工多个类别，每个生产过程归入一个类别。向 `mod.ExcludeVanillaProductionMachine` 传入 `RecipeType` 只排除指定类别。
- 分馏按每秒最多 30 个货物、原版每个货物最多 4 件计算。`BeltItemsPerMinute` 包含堆叠和回流。每次成功只消耗一件并产出一件。成功率为 `min(1, ResultCounts[0] / (float)ItemCounts[0] × (1 + accTableMilli[点数]))`。`None` 按未喷涂计算。两种喷涂模式都按原料点数查加速表。每秒处理 `q` 件时，工作功率的千分比为 `(1000 + 50 × max(0, q - 30)) × powerTableRatio[点数]`，先四舍五入再计算整 Tick 能耗。
- 若自定义建筑复用了原版预制体标记（如 `isFractionator`）但走模组自有生产逻辑，可调用 `mod.ExcludeVanillaProductionMachine(machineItemId, ERecipeType.Fractionate)`将其从原版 LDB 适配器候选建筑中排除，避免计算器把原版配方错配到自定义建筑。
- 能量交换按满负载计算充放电速率，功率栏只列消耗。光子生成按射线接收站预热完成、满额接收且无透镜计算。稳态速率假设供电充足、进出料畅通，不模拟启动、堵塞或随机序列。

### 复合制造台

新建筑在 `CreateProtos` 中用 `.AssemblerRecipeType(ERecipeType.Assemble, ERecipeType.Smelt, kind)` 声明类别，`kind` 来自 `mod.RegisterRecipeType("casting")`。首次调用替换继承值，再次调用追加去重。加载后用 `GameEnums.CanMachineUseRecipe(itemId, recipeId)` 查询。`mod.RegisterRecipeTypeMatcher` 用于兼容原版或已有独立枚举值。注册、替换或移除匹配器都会递增 `Production.Version`。计算器应在版本变化后重新获取生产过程列表。见[配方类型](../../Content/GameEnums/README.md)。
