# 循环分馏塔与计算器

[示例代码](CustomProductionProcessExample.cs) 包含两个模组各自需要的代码。两边都引用 DSPCore，计算器通过 `IProductionProcess` 读取数据，无需引用分馏模组的 DLL。

## 在生产模组中注册

等建筑、原料、产物和升级配方的 ID 确定后，调用 `CustomProductionProcessExample.Register(mod, towerId, inputId, outputId, upgradeRecipeId)`。`mod` 来自 `DspCore.Bind(this)`。示例假设原料与产物不同，且塔的生产逻辑已由模组实现。保留返回的 `IDisposable`，卸载时再释放。用局部 `using` 会让注册在方法返回时失效。

一个过程直接用 `mod.RegisterProductionProcess`。如果这座塔复用了原版分馏塔预制体，但只执行自定义规则，同时保存 `mod.ExcludeVanillaProductionMachine(towerId, ERecipeType.Fractionate)` 返回的句柄，卸载时一起释放。仍能执行原版配方的塔应保留原版候选。

塔每分钟最多处理 3600 件。分离级数为 1 至 4，默认 1 级。解锁升级配方后，强化分离默认开启。计算器可以覆盖这两项，试算结果不会改动存档。每次尝试的成功率为 `1% × 级数 × 强化倍率 × 喷涂加速倍率`，最高为 100%。失败的原料会回流。

例如，每分钟送入 1800 件，选择 2 级并开启强化分离，不喷涂时成功率就是 4%。每分钟只需要补充 72 件新原料，产出也是 72 件。其余 1728 件继续循环。把 1800 当成净消耗会高估上游需求。

## 在计算器中显示

用现有 UI 实现 `IProductionView`，让 `Select` 返回选项的 `Value`。用 `ProductionCalculatorExample.Refresh(view, new ProductionEvalContext { History = GameMain.history })` 刷新页面。离线导出可以省略 `History`，也可以直接跳过控件，使用过程的默认设置。

示例每次刷新都重新取快照。若页面要保留手动选择，可按模组 GUID、过程 ID 和参数键保存用户改过的值。切换存档或 `Production.Version` 变化时要重新求值。详见[生产过程契约](../README.md)。

## Recirculating tower and calculator

Call `CustomProductionProcessExample.Register(mod, towerId, inputId, outputId, upgradeRecipeId)` once the IDs resolve. This C# 12 example publishes a single custom process for distinct input and output items. Keep the registration handle until unload. If the tower completely replaces vanilla fractionation, also keep and dispose the handle from `mod.ExcludeVanillaProductionMachine(towerId, ERecipeType.Fractionate)`.

Implement `IProductionView` and call `ProductionCalculatorExample.Refresh(view, new ProductionEvalContext { History = GameMain.history })`. Return the selected enum value from `Select`. With 1800 items per minute, two stages, boost enabled and no spray, 4% convert. The tower consumes and produces 72 net items per minute while 1728 circulate. Refresh when the scenario, save or `Production.Version` changes.
