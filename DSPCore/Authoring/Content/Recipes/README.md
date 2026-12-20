# 配方注册

Recipes 是配方原型注册入口。它只表达“注册 RecipeProto”这一个作者能力；三阶段执行时机由 DataPhases 提供，底层写入和缓存重建由 `Systems/Content/ProtoPipeline/` 处理。

配方超过六种原料时，分拣器也能从弹射器和发射井取出第七项及以后的弹药。原版过滤器和库存门槛保持不变：弹射器须超过 5 件，发射井须超过 1 件，取出时由游戏分摊增产点。

## 这个模块带来什么便利

- 已经拿到 `RecipeProto` 时，可以直接在对象上设置 `GridIndex`、绑定图标并注册；普通路径、嵌入 PNG 和 AssetBundle 图标都有对象入口。
- 常见配方字段有链式入口：`SetIconTag(...)` 和 `SetNonProductive(...)`。
- 配方依赖物品 ID 时，仍可通过 `CoreDataPhase.DataUpdates` 表达“物品先声明，配方后挂接”的时机。
- `Recipes.Register(...)` 仍保留为低层入口。

## 功能：对象链式注册

```csharp
var mod = DspCore.Bind(this, ModKind.Standard, "assets/icons");
var pack = mod.Resources;

recipeProto
    .SetIconTag("example-recipe")
    .SetNonProductive()
    .SetGridIndex(tab, row: 1, index: 6)
    .BindIcon(pack, "example-recipe", "example-recipe.png");
mod.RegisterRecipe(recipeProto, CoreDataPhase.DataUpdates, "Attach example recipe");
```

`SetIconTag(...)` 写入新版 DSP 常用的 `RecipeProto.IconTag`，`SetNonProductive(...)` 写入原版 `RecipeProto.NonProductive`。`SetGridIndex(...)` 写入原版 `RecipeProto.GridIndex`。`BindIcon(...)`、`BindEmbeddedIcon(...)` 和 `BindAssetBundleIcon(...)` 只注册图标 descriptor，图标仍由 Icons runtime 在缓存重建时应用。`RegisterRecipe(...)` 会把当前配方登记到 DSPCore 的 ProtoPipeline。

## 功能：配方耗电倍率与产物溢出

```csharp
recipeProto
    .SetPowerFactor(2)
    .SetOverflowMask(RecipeOverflowMasks.FirstProduct | RecipeOverflowMasks.ThirdProduct);
```

- `SetPowerFactor(int)` / `GetPowerFactor()`：额外耗电倍率，默认 1。倍率大于等于 2 时，装配机运行时耗电在原有 `workEnergyPerTick * (1000 + extraPowerRatio) / 1000` 基础上增加 `(speedOverride * factor / 2) * (1000 + extraPowerRatio) / 1000`；装配机窗口状态文字显示 `[+额外功率 ]`，配方提示按 1 倍速、无增产显示额外功率。例如系数 3 对应 900 kW。
- `SetOverflowMask(int)` / `GetOverflowMask()`：产物溢出掩码，默认 0。位 0 到 4 分别对应第 1 到第 5 项产物，位 5（`RecipeOverflowMasks.All`）表示全部产物，与 ProjectGenesis 数据位布局兼容。
- 未启用溢出时运行时保持原版多产物停机逻辑。启用后，允许溢出的产物放不下完整一批时跳过该批，不补齐库存，也不计入产量；已有库存超过原版上限时按上限截断，其他产物继续生产；任一不允许溢出的产物到达上限，或全部产物都已满时停机。
- 产物上限始终按配方投影自定义类型前的原版类型判定，例如由原版冶炼配方派生的自定义冶炼类型仍使用 100 上限；`Rebuild()` 在配方 ID 重映射和自定义类型投影之后再次调用时，会保留这份原版类型。
- 增产额外产出周期同样遵守溢出规则：允许溢出且已满仓的产物在额外周期直接跳过，既不增加库存也不写入产量统计，避免下个常规周期截断库存后留下虚增统计。
- 简体中文和英文的物品提示会追加溢出与耗电说明，其他语言保留原描述。调用 `recipe.SetRecipeHints(false)` 可单独关闭该配方的追加说明，传 `true` 恢复。即时生效，不影响模拟或装配机功率显示。
- 声明只记录在 DSPCore 内部，不向 `RecipeProto` 注入字段。`Systems/Content/RecipeProjection/RecipeProjectionRuntime.Rebuild()` 在 `ProtoRegistrationRuntime.RebuildDerivedCaches()` 中按最终配方 ID 重建只读 `int[]` 查表；热路径按配方 ID 一次数组读取，零分配。声明应在 `Data` / `DataUpdates` / `DataFinalFixes` 阶段完成；如果在重建后修改声明或配方 ID，请在主线程批量修改结束时调用一次 `Recipes.Rebuild()`。

## 功能：超 6 原料 / 多产物 / 超 6 科技消耗槽位自动扩容

作者直接按原版 `RecipeProto.Items` / `RecipeProto.Results` 和 `TechProto.Items` 填写超过 6 种原料、超过 2 种产物或超过 6 种科技消耗物品即可，无需额外声明或依赖第三方槽位扩展 mod：

- **模拟与物流热路径（`Systems/Simulation/RecipeSlots/`）**：当 `requires.Length > 6` 时自动按需扩容 `AssemblerComponent.needs` 与 `LabComponent.needs`（读档与切配方同步生效），并贯通 `UpdateNeeds` / `UpdateNeedsAssemble`、分拣器 `InserterComponent` 的需求探测（覆盖槽位 5+，同时惠及 >6 矩阵研究站）、传送带 `CargoPath`、储物箱 `StorageComponent`、物流站 `StationComponent` 以及 `PlanetFactory.PickFrom` / `InsertInto`。对 ≤6 种原料的原版配方保持零分配与原版快速路径。
- **界面表面**：`UIAssemblerWindow` 自动随原料数/产物数加宽并兼容原版 `servingBox` 交互，`UILabWindow` 在矩阵生产模式下按需扩容原料槽位，`UIRecipeEntry` / `UIReplicatorWindow` 自动展开多原料与多产物显示，`UITechNode` / `UITechTip` 按需扩容超过 6 种的科技消耗物品槽位。

## 功能：低层注册

```csharp
mod.RegisterRecipe(recipeProto, CoreDataPhase.DataUpdates, "Attach example recipe");
```

需要稳定分配编号时，将本地键对应的 `ProtoStableId` 作为 `mod.RegisterRecipe` 的第二个参数。阶段回调内使用 `data.RegisterRecipe(proto)`。两者都返回原对象。当前 `Recipes.Register(...)` 仍是 `ProtoRegistration.RegisterRecipe(...)` 的薄入口。配方类型或机器可用性限制不属于这里，放在 GameEnums。

## 这个模块不负责什么

- 不自动创建 `RecipeProto`，配方字段仍由作者按 DSP 语义准备。
- 不负责自定义配方类型或机器可用性限制；这些属于 GameEnums。
- 不负责科技解锁、教程链路或玩家便利页面。

## 示例

- `Examples/RecipeAuthoringChain.md`
- `Examples/RecipeAuthoringChainExample.cs`
- `Examples/RecipeProjection.md`
- `Examples/RecipeProjectionExample.cs`
