# 建造栏

## 按原版分类自动排布

在加载结束前，用绑定得到的 `mod` 和已有物品声明分类。无需指定行列或自行扫描空位。

```csharp
mod.RegisterBuildBarItem(category: 3, item: itemProto);
```

创建物品时可在 `ItemProtoBuilder` 上调用 `.BuildBar(3)`，两种入口共用下述分类排布规则。`BuildBarSlot` 用 `category`、`row`、`index` 描述固定槽位。

只接受原版分类 1–9。空物品、分类越界或加载结束后声明返回 `false`。`true` 表示接受声明。物品可稍后取得 ID，排布时最终 ID 应在 1–11999 且已写入 LDB，否则跳过并警告。

- 加载回调结束且原版静态表就绪后只排一次。按分类和模组分组，组内按最终 ID 升序每 10 件拆一组，余数保持连续。同分类同 ID 只排一次，原版和明确绑定已有的物品优先，重复声明跨模组时按 GUID 字典序取首个。
- 先排长组，同长按 GUID 字典序，从第 1 行向上逐行找最左侧能容纳整组的空段，仅使用第 1–10 格。空栏中 5+2 共用一行，8+8 分两行，12+8 排成 10 和 8+2。到第 64 行仍放不下则整组跳过并警告。
- 避开原版、固定绑定（含待解析）、已存在的玩家覆盖（含显式清空）和第 9 类首行迁移槽 2、3。未解锁物品保留位置。解锁、切档和重新打开不会重排。之后的玩家重绑只覆盖目标槽，删除覆盖即可恢复默认。

同一物品可以出现在多个分类。每个槽位独立生效。原版 `ItemProto.BuildIndex` 只能记录一个位置，DSPCore 在本次投射的首行默认绑定中选择编号最小的位置，玩家覆盖不参与选择。

## 库存显示

库存模组可调用 `mod.RegisterInventoryDisplay(getItemCount, hasAnyItem)`。省略 `hasAnyItem` 时按 `getItemCount(id) > 0` 判断持有。扩展行显示总数，持有的物品也可在扩展行和物品选择器中使用。回调只查询库存，实际取物仍由模组处理。同一作者可更新回调，其他作者重复注册返回 `false`。

每个提供方都返回完整库存总数。为避免重复计算背包，DSPCore 同时只接受一个提供方。切档时保留注册，模组卸载时调用 `mod.UnregisterInventoryDisplay()`。成功释放返回 `true`。

`hasAnyItem` 抛异常时按未持有处理，`getItemCount` 抛异常时回退到原版背包数量。每次注册后两个回调各自最多警告一次，后续查询继续调用，库存就绪后可自行恢复。

## 固定槽位

BuildBar 模块也可把已有物品放到快捷建造栏指定位置。它不负责创建物品，而是把你已经创建或拿到的 `ItemProto` / item id 映射到 `category`、`row`、`index` 槽位，并在游戏 UI 加载时把这些绑定投射到建造栏。

## 这个模块带来什么便利

- 你不需要自己改 `UIBuildMenu.protos` 或复制建造栏按钮。
- 你可以用同一套槽位模型描述原版第 1 行和 DSPCore 扩展行。
- 旧 BuildBarTool / LDBTool 风格的 `SetBuildBar` 调用会桥接到同一套绑定模型，减少多套建造栏 patch 互相覆盖的风险。
- 扩展行按钮会复用原版点击逻辑、图标、物品数量显示和解锁状态检查，不需要每个模组自己重做 UI 行为。
- DSPCore 自有玩家覆盖层可以覆盖作者默认绑定，并随 `.dspcore` 存档保存。
- 玩家可在建造栏上直接重绑、清空或恢复某一槽位。

## 功能：绑定已有物品到建造栏

把已有物品放到快捷建造栏指定位置时，用 `mod.BindBuildBar` 传入槽位和物品编号：

```csharp
bool accepted = mod.BindBuildBar(new BuildBarSlot(3, 2, 5), itemId: 9554);
```

创建物品时也可以在 `ItemProtoBuilder` 上调用 `.BuildBar(category, row, index, conflictPolicy)`，由构建器处理稍后分配的物品编号。

`category`、`row`、`index` 都从 1 开始。`row = 1` 是原版建造栏行；`row > 1` 是 DSPCore 扩展行。

实际支持范围：
- 原版第 1 行：`category` 1–15、`index` 1–12，包含防御栏。
- DSPCore 扩展行：`row` 2–64、`category` 1–9、`index` 1–12，包含防御栏的扩展行。

槽位越界或 `itemId` 非正数返回 `false`，不会写入注册表，也不会触发延迟绑定解析。玩家覆盖允许传 0 清空槽位，负数无效。

背景随当前分类的行数向上扩展。按 `Tab` 在有快捷槽的行之间循环，只有当前行显示并响应 `F1`～`F10`。切换分类或关闭建造栏后回到第一行。鼠标可直接点击任意行。

默认绑定不会静默覆盖已有作者默认绑定。`mod.BindBuildBar` 在槽位已有其他作者默认绑定且本次没有覆盖时返回 `false`，并记录 `buildbar.bind.failed` 诊断；诊断包含槽位、结果状态、请求物品编号和已有物品编号。参数非法时同样返回 `false` 并记录该诊断。写入空槽位、相同物品重复绑定或显式替换成功时返回 `true`，不记录失败诊断。

需要明确覆盖已有作者默认绑定时，必须显式传入覆盖策略：

```csharp
bool replaced = mod.BindBuildBar(
    new BuildBarSlot(3, 2, 5),
    itemId: 9554,
    conflictPolicy: BuildBarConflictPolicy.ReplaceExisting);
```

沿用原版位置时可用 `new BuildBarSlot(buildIndex / 100, row, buildIndex % 100)`。物品编号尚未分配时，通过 `ItemProtoBuilder.BuildBar(category, row, index, conflictPolicy)` 排队，编号解析后再按冲突策略写入。

## 功能：玩家覆盖槽位

原版按键页可修改 `DSPCore Build Bar Reassign`（默认左 Ctrl）和 `DSPCore Build Bar Clear`（默认左 Alt）。以下操作都跟随改键。

- 按住重绑键点击槽位，用原版物品选择器绑定物品。取消选择保留原值。
- 将鼠标移到目标槽位，再按下清空键。按住后滑过其他槽位不会继续清空。
- 同时按住重绑键和清空键并点击目标槽位，删除本档覆盖，恢复原版或作者默认值。此时会临时显示有覆盖的分类及已清空的槽位，不会解锁建筑。两个操作应使用不同的按键。

第 9 类（`category = 9`）同样支持原版第 1 行的重绑与清空交互。该分类在沙盒模式下使用槽位 2、非沙盒模式使用槽位 3，原版会在切换沙盒时迁移其中的物品；DSPCore 投射第 9 类槽位 2/3 时会记录原版地基/植树物品，并在玩家覆盖被清空或移除时把原物品还原到当前生效槽位。显式清空第 9 类槽位会同时清空这两个迁移槽位。

玩家覆盖保存在 `.dspcore`。有受管原型和玩家覆盖时，`.dsv` 也会带上覆盖记录。读档时优先读取侧车中的建造栏块，缺少该块时使用内嵌记录。换号只影响物品编号，分类、行、槽位和显式清空标记保持原值。

玩家覆盖层和绑定查询保留为 DSPCore 内部能力，不作为作者公开接口；玩家仍可通过原版建造栏重绑/清空交互和 DSPCore 存档维护覆盖。覆盖层优先于作者默认绑定，并通过 DSPCore 自有 `.dspcore` 存档保存。传入 `0` 表示玩家显式清空该槽位，删除覆盖后回到作者默认绑定。

## 调用后 DSPCore 会怎么处理

- 注册阶段只记录槽位到 item id 的作者默认绑定；同一个槽位已有其他默认绑定时，默认保留已有绑定，`mod.BindBuildBar` 返回 `false` 并记录 `buildbar.bind.failed` 诊断，不会静默覆盖。
- 作者需要覆盖已有默认绑定时，必须使用 `BuildBarConflictPolicy.ReplaceExisting`；显式替换成功后返回 `true`。
- `UIBuildMenu.StaticLoad` 后，`row = 1` 的绑定会写入原版 `UIBuildMenu.protos`，并同步设置物品 `BuildIndex`。
- 第 9 类原版第 1 行槽位 2/3 按沙盒状态迁移到生效槽位（沙盒为槽位 2，非沙盒为槽位 3）；投射和清除时保留原版地基/植树物品，并在覆盖移除后还原。
- 建造栏打开和刷新时，`row > 1` 的绑定会创建或刷新 DSPCore 扩展按钮。
- 扩展按钮点击时，DSPCore 会临时把目标物品放入当前分类的原版槽位，并调用原版建造栏点击逻辑。
- 运行时读取作者默认绑定叠加玩家覆盖后的有效绑定；玩家覆盖会随 DSPCore 存档导入和导出。
- 延迟绑定解析回调抛异常时会按单条绑定隔离并最多警告一次，其他延迟绑定继续解析；抛异常的条目会转入隔离状态，不再随每次读取或每帧建造栏刷新重试。隔离条目会在明确的刷新时机重新启用一次尝试：读档或 `UIBuildMenu.StaticLoad` 后的建造栏投射（`BuildBarRuntime.Apply`），以及下次打开建造栏（`UIBuildMenu._OnOpen`）。再次失败会继续隔离且不重复警告，成功则按冲突策略写入并刷新缓存版本；返回非正值但仍未抛异常的延迟绑定保持原有的待解析语义。解析回调重入注册表时不会递归展开同一批延迟绑定，最终结果仍按冲突策略确定。
- 玩家通过建造栏热键交互改动槽位后，DSPCore 会立即刷新当前建造栏投射。
- 如果当前存档还没有 DSPCore BuildBar 数据，DSPCore 会读取 RebindBuildBar 的 `RebindBuildBar/CustomBarBind.cfg`，把 `[BuildBarBinds]` 中第 1～8 类的原版第 1 行配置导入玩家覆盖层，跳过第 9 类特殊槽位以保留地基/植树和沙盒迁移。
- 旧配置中的物品编号按本次读档映射转换一次。显式清空仍为 `0`，缺失的受管物品会跳过并警告。读取失败会报告错误并恢复默认栏位，不保留上个存档或半份配置。
- 没有玩家覆盖时通常省略建造栏块。若旧配置仍有可导入的绑定，DSPCore 会保存空块，避免玩家恢复默认后旧绑定在下次读档时重新出现。显式清空槽位的 `0` 是有效覆盖，不会被省略。
- 建造栏存档块读取会按剩余字节校验记录数上界（每条记录 16 字节），并拒绝超出支持范围的槽位和重复槽位；畸形数据不会驱动后续分配或覆盖。

## 迁移说明

新模组优先用 `mod.RegisterBuildBarItem(category, item)` 或构建器的 `.BuildBar(category)`。需要固定槽位时用 `mod.BindBuildBar(slot, itemId, conflictPolicy)`，创建物品时也可用构建器的 `.BuildBar(category, row, index, conflictPolicy)`。

## 这个模块不负责什么

- 不创建 `ItemProto`、配方、图标或本地化；这些属于 `mod.CreateProtos(...)`、Icons 和 Resources。
- 不决定物品是否解锁；扩展按钮会按原版历史解锁状态和沙盒即时物品状态设置可点击性。
- 不接管 RebindBuildBar 的重绑 UI、快捷键或后续配置写回；DSPCore 只把已有 `CustomBarBind.cfg` 配置导入自己的玩家覆盖层。后续玩家改动由 DSPCore 的建造栏热键交互写入 `.dspcore` 存档。
- `row = 1` 受原版 `UIBuildMenu.protos` 尺寸限制，支持 `category` 1–15 与 `index` 1–12；扩展行支持 `row` 2–64、`category` 1–9 与 `index` 1–12。超出范围会在注册、玩家覆盖、建造栏投射和存档块读取时按同一上限拒绝。
- 不公开结构化绑定结果、全量绑定查询或玩家覆盖写入入口；这些能力保留在 DSPCore 内部，由运行时、热键交互和存档逻辑使用。

## 示例

- `Examples/QuickBarBinding.md`
- `Examples/QuickBarBindingExample.cs`
