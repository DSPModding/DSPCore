# 作者声明诊断

Diagnostics 模块让 DSPCore 在启动期检查作者已经注册的声明，并把可疑项写入日志和可复制诊断文本。公开表面包含 `mod.Info(...)`、`mod.Warn(...)`、`mod.Error(...)`、`Diagnostics.RunBuiltInChecks()` 和 `Diagnostics.GetIssues()`。

## 这个模块带来什么便利

- 模组作者不需要自己遍历 DSPCore 的各个 registry 来找常见声明错误。
- DSPCore 启动时会自动运行内置检查；发现 warning 或 error 时，会写入 BepInEx 日志，并进入 `Errors.BuildDiagnosticText(...)` 的 Diagnostics 段。
- 作者可以用短入口把自己的业务检查结果汇入同一份诊断文本。
- 诊断会保留模组的加载顺序和写入结果。玩家可以在主菜单看到独占域冲突。

## 功能：手动报告作者声明问题

```csharp
mod.Warn(
    code: "example.recipe.unreachable",
    message: "Recipe is registered but no machine can craft it.",
    subject: "recipe=9554");
```

`code` 应保持稳定，便于作者和玩家搜索日志。`subject` 写具体对象，例如 `item=9554`、`tab=com.example.machines` 或 `recipe=9554`。

## 功能：内置检查

启动期会自动运行一次内置检查，也可以在测试或调试代码中手动读取：

```csharp
IReadOnlyList<DiagnosticIssue> issues = Diagnostics.RunBuiltInChecks();
```

当前内置检查覆盖：

- 已注册 Proto 的 ID 是否缺失或重复。
- 已注册物品和配方的 `GridIndex` 是否重复。
- 自定义 `GridIndex` 是否指向未注册的 DSPCore tab。
- Tab 声明是否缺图标或引用未注册图标。
- Option 是否引用未注册设置页。
- 同一个本地化 key 是否缺少中文或英文基础语言条目。

## 模组冲突

在 `Awake` 调用 `DspCore.Bind(this, ModKind.Standard, b => b.Exclusive(ExclusiveDomain.GalaxyGeneration))` 可同时声明额外独占域。整体重制必须选择 `ModKind.VanillaOverhaul`。即使改动范围不同，两个整体重制也会冲突。

| 检查 | 查询入口 | 结果 |
| --- | --- | --- |
| 独占域 | `GetExclusiveDomainClaims()`、`GetExclusiveDomainConflicts()` | 每对未声明兼容的模组产生一条 `mod.conflict.exclusiveDomain` 错误。主菜单首次提示，开局、继续和读档每次再次检查。批处理模式只记录错误并拦截。 |
| 原版字段写入 | `GetVanillaMutationConflicts()` | `proto.vanilla.writeConflict` 错误会标明原型、字段、双方 GUID 和写入阶段。 |
| Harmony 补丁 | `GetHarmonyPatchCollisions()` | `harmony.patch.collision` 只记录信息。`IsOrdered` 表示每对冲突方都有明确的 `before` 或 `after` 关系。 |

这些查询都在 `Diagnostics` 上。玩家复制的错误报告会在 `== Conflict Governance ==` 下汇总三类结果。参见[适配示例](Examples/ConflictGovernance.md)和[代码](Examples/ConflictGovernanceExample.cs)。

### 独占与兼容

自定义域使用 `ExclusiveDomain.Custom("industry:balance")`。域标识和 GUID 会去除首尾空白，比较时忽略大小写。重复声明会合并兼容列表，只有非空原因才会替换旧值。整体重制和自动识别的资源冲突不能通过兼容声明解除。其他独占域中，任一方调用 `b.CompatibleWith(domain, otherGuid)` 即可消除该域中双方的冲突。兼容声明可以先于独占声明，单独使用时不会占用该域。

### 字段审计

DSPCore 在 `Data` 前保留已有原型的引用，逐个比较 `Data`、`DataUpdates` 和 `DataFinalFixes` 回调前后的值。数组按内容比较，包括原地修改。两个阶段之间的原版改动会更新比较基准。新增原型、同一模组重复修改、不同字段和没有净变化的写入都不会触发警告。

| 原型 | 跟踪字段 |
| --- | --- |
| 物品 | `GridIndex`、`StackSize`、`Type`、`FuelType`、`HeatValue`、`SubID`、`BuildIndex`、`MainCraft`（`maincraft.ID`） |
| 配方 | `GridIndex`、`Type`、`TimeSpend`、`Items`、`ItemCounts`、`Results`、`ResultCounts`、`Explicit`、`Handcraft` |
| 科技 | `PreTechs`、`Items`、`ItemPoints`、`HashNeeded`、`UnlockRecipes`、`Position`、`IsHiddenTech` |

`before` 和 `after` 只决定执行顺序。写入同一受审计字段的冲突会阻止进入游戏。原版矿脉按矿种检查，`mod.SetVeinColor` 与回调内对开采、模型、图标等字段的修改共用同一归属检查。

### 补丁扫描

加载结束后，DSPCore 检查同一方法上来自不同所有者的多个 Transpiler，或返回 `bool` 的 Prefix 与其他所有者补丁的组合。单纯叠加 Postfix 或普通 `void` Prefix 不会触发。`RunBuiltInChecks()` 可以重新检查声明，字段记录和补丁扫描结果沿用加载时的快照。

## 边界

- 普通诊断只提示。缺失或冲突的模组绑定、未解决的独占域和原版字段冲突会阻止进入游戏。
- 内置检查只使用当前已经注册到 DSPCore 的声明快照；如果模组在更晚阶段才注册声明，应在注册后自行调用 `Diagnostics.RunBuiltInChecks()` 或手动报告。
- 诊断集合和内置检查结果可并发读写；内置检查运行期间其他线程调用 `mod.Info(...)`、`mod.Warn(...)` 或 `mod.Error(...)` 会保留在手动列表中，不会被并入本次内置结果或被清空。
- `GridIndex` 重复占格检查只覆盖通过 DSPCore 注册的物品和配方。原版对象的字段审计仅覆盖上述三个阶段的回调。
- 本地化检查只要求常见中文/英文基础条目，不判断文本质量或所有语言覆盖率。
- 运行时错误报告仍由 ErrorWindow / Errors 负责；Diagnostics 负责作者声明质量。

## 示例

- `Examples/DeclarationDiagnostics.md`
- `Examples/DeclarationDiagnosticsExample.cs`

## CPU 采样

启动时用 `mod.RegisterProfilerEntry(id, displayName, parentId)` 登记计时项。请先登记父项。`id` 和同模组的 `parentId` 使用本地名称，例如先登记 `factory`，再以 `parentId: "factory"` 登记 `tick`。引用其他模组的父项时使用 `other.mod:factory`。`id`、绑定的 GUID 和 `parentId` 会先去掉首尾空白再比较。重复登记相同内容会复用句柄。如果同一 ID 的声明不同，或找不到父项，注册会抛出异常。

`displayName` 同时按 DSPCore 本地化键解析，找不到时显示原字符串；切换语言或本地化修订变化时性能面板会刷新标签，保留现有层级缩进和计时数据。

保存返回的 `ProfilerSampleHandle`，在测量前调用 `Begin()`，在 `finally` 中调用 `End()`。同一线程上的嵌套采样按相反顺序结束，最多记录 64 层。若内层漏掉 `End()`，外层的 `End()` 会丢弃未配对的内层帧并照常记录耗时，之后的采样恢复；对未开始的句柄调用 `End()` 不会记录计时，也不会弹掉其他句柄的活动帧。关闭 CPU 统计时两个调用都会立即返回。性能面板按原版平均窗口显示耗时和占比，父项耗时包含子项；负值、`NaN` 和 `Infinity` 会显示为带符号或符号文本。重置统计会清空计时结果并保留注册。见[采样示例](Examples/DeclarationDiagnosticsExample.cs)。

用 `using var scope = child.Sample(root)` 可以同时统计子项和总耗时。已有外层计时时省略 `root`。作用域是值类型，须在同一线程结束。
