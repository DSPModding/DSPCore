# Builders（流式原型构建器与字符串稳定 ID 联动）

`Builders` 在 `ProtoPhaseContext` 上提供类似异星工厂（Factorio）的**字符串 ID 优先**流式构建体验，大幅减少创建物品、克隆建筑（联动模型与预制体）、配方和科技时的模板代码与隐式空字段坑。

`data.CreateItem("chip", EItemType.Component, 100, "chip.png", "chip", GridIndexes.From(1, 8, 1)).CargoColors(face, side)` 可为稳定 ID 物品设置传送带货物配色；`.CargoIconDesc(material)` 可传入完整 `IconToolNew.IconDesc` 材质参数。两个方法都返回同一构建器，并分别和 `ItemProto.SetCargoColors`、`ItemProto.SetCargoIconDesc` 共用设置。

`ResearchCost.Seconds(300, new ItemAmount(6001, 200))` 表示每秒 60 哈希的基准下五分钟消耗 200 个蓝矩阵，等同于 `ResearchCost.Hash(18000, new ItemAmount(6001, 40))`。点数不能整除时拒绝。实际时间受电力、研究站和升级影响。

配方默认沿用可查到的首产物名称、描述、标签和格位。图标留空由原版继承。文本图标标签为 1 至 6 位英文字母或数字，不区分大小写。

`ItemProto token = data.CreateHiddenItem("token", EItemType.Material, 100)` 创建不占格位的内部物品。必须指定有效类型和正数堆叠。默认图标路径和标签为空，不登记图标。可分别追加 `.Icon("token.png")` 和 `.IconTag("token")`。`CreateItem` 和 `CreateBuilding` 即使传入格位 0 也要求提供图标和标签。

## 图标、耗时与建造栏

三个构建器都用 `IconFromEmbedded("Example.Icons.chip.png")` 从绑定插件程序集读取图标。`Icon("chip.png")` 按绑定资源根解析路径。单张图标可用 `.IconFromEmbedded("Example.Icons.chip.png", assembly: icons)` 指定已加载的程序集。第二个参数仍为备用图标 ID。批量挂载附属 DLL 后可把虚拟路径传给 `Icon`。

`TimeSeconds(0.125)` 按每秒 60 帧换算为 8 帧。半帧向上取整，最少一帧。非正、非有限或换算后超出整数范围的输入会抛出异常并保留旧值。`ShowAsExplicit(false)` 关闭新配方默认开启的 Explicit 标志。手搓和增产分别由 `Handcraft` 和 `Productive` 控制。参见[配方类型与建筑键](../GameEnums/README.md)。

固定槽位 `BuildBar(category, row, index)` 遇到非法坐标或保留已有物品时记录 `builder.buildbar.failed`，包含物品键、槽位和双方编号。延迟编号在解析出冲突时报告一次。同物品重复绑定和显式替换成功时无警告。

## 解决什么问题

- **彻底告别硬编码整数 ID 冲突**：每个物品、配方、科技以模组内字符串键声明（跨模组引用格式为 `"modGuid:key"`），DSPCore 自动分配严格低于原版 `12000` 数组上限的安全运行时 ID，并在存档中持久化记录。
- **一键克隆新建筑 + 独立模型与预制体**：`data.CloneBuilding(...)` 自动克隆源 `ItemProto`、分配空闲 `ModelIndex`、深拷贝 `ModelProto` 与 `PrefabDesc` 数组，并直接在链式调用中提供 `.ConfigurePrefab(...)` 与 `.ConfigureModel(...)`。
- **支持前向/跨模组字符串引用**：`CreateRecipe` 的 `.Input("com.other.mod:item-key", 2)`、`.Output(...)`、`.UnlockByTech(...)` 以及 `CreateTech` 的 `.PreTech(...)`、`.UnlockRecipe(...)` 和研究消耗中的 `new ItemAmount("com.other.mod:matrix", 10)` 均可在 `DataFinalFixes` 后自动解析为最终运行时整数 ID，无需担心注册先后顺序。
- **自动填充安全默认值并执行原版 `Preload`**：自动初始化空数组/字符串、`TechProto.Published = true`，并在缓存重建期自动调用原版 `Preload` / `Preload2`。

## 公开 API

在 `mod.Data(data => ...)`、`mod.DataUpdates(data => ...)` 或 `mod.DataFinalFixes(data => ...)` 回调内使用：

- `data.CreateItem("chip", EItemType.Component, 100, "chip.png", "chip", GridIndexes.From(1, 8, 1)).Name("chip.name")`
- `data.CreateBuilding("mill", prefabPath, 50, "mill.png", "mill", GridIndexes.From(2, 8, 1)).Configure(item => item.DescFields = new[] { 1, 40 })`
- `data.CloneItem("new-chip", "chip")`
- `data.CloneBuilding("fast-mill", "mill", modelIndex: 1100)`
- `data.CreateRecipe("make-chip", [new(1101)], [new("chip")]).TimeSeconds(2)`
- `data.CreateTech(new ProtoStableId("research", preferredId: 1201), ResearchCost.Hash(7200, new ItemAmount(6001, 10)))`

调用时立即登记。第一个参数可传本地键，指定优先编号或旧键时用 `new ProtoStableId(key, preferredId, aliases)`。新原型默认以稳定键为名，克隆默认沿用源名称，`.Name(...)` 只更改翻译键 `Name`，原版翻译刷新时再写入 `name`。克隆接受可见编号、本地键或限定键，找不到来源会抛错。只有 `CloneBuilding` 复制模型。配方默认使用 Assemble，耗时 60 帧，输入输出数量默认各为 1。

## 物品字段和排布

加载期间用 `.BuildBar(category)` 在 1 到 9 类建造栏中按模组分组排布。`.AsStorageFighter()` 允许战斗机仓位接收物品。`.UnlockByEnemyDrop()` 把解锁键设为 −2，`.UnlockKey(value)` 直接设值，`.PreTechOverride(0)` 清除前置科技覆盖。`.IconTag(tag)` 设置图标标签。先在 `DescFields` 列出不小于 80 的属性键，再用 `.PropertyDisplay(field, name, value)` 绑定显示内容，冲突规则见[物品文档](../Items/README.md)。

## 科技页面、消耗和前置条件

`data.CreateTech("quantum-tech", ResearchCost.Seconds(300, new ItemAmount(6001, 200)))` 自动分配 `9000..11999` 的编号，默认显示在科技页。传入 `preferredId >= 2000` 时默认显示在升级页，即使该编号被占用后另行分配也保留选择。用 `.Page(TechPage.Technology)` 或 `.Page(TechPage.Upgrade)` 覆盖默认值，最后一次调用生效。

| 入口 | 游戏行为 |
| --- | --- |
| `.LabTech(false)` | 默认在研究站研究，传入 `false` 后改用物品解锁。 |
| `ResearchCost.Hash(hashes, new ItemAmount(item, points))` | 创建科技时一次传入全部消耗，按顺序写入 `Items` 和 `ItemPoints`。基础数量为 `HashNeeded * ItemPoints / 3600`，例如 7200 哈希和 10 点对应 20 件。 |
| `.PreTech(tech)`、`.PreTechImplicit(tech)` | 追加显式或隐式前置。只有显式前置会在树上连线。`.RequirePreTechsMax()` 设置 `PreTechsMax`，要求前置达到最高等级。 |
| `.Hidden().PreItem(item)` | 原版隐藏节点在所有指定物品解锁或该科技已解锁时显示。未指定物品时检查显式前置科技。 |
| `.Published(false)` | 将默认已发布的科技标为开发中。用 `.Published()` 恢复。 |
| `.PrerequisiteWhen(predicate)`、`.WithoutPrerequisite()` | 替换或关闭节点额外判定，最后一次调用生效，保留前置连线。 |
| `.Proto.OnNodeRefresh(callback)` | 在全局刷新回调前装饰当前科技节点。 |
| `.GrantItems(ids, counts)`、`.PropertyOverrideItems(ids, counts)` | 分别替换奖励和元数据消耗，两者都复制等长数组。 |
| `.VisibleWhen(predicate)` | 按当前存档控制节点显隐，详见[动态显隐](../Techs/README.md#动态显隐)。 |

表中的物品和科技引用接受整数 ID、本模组键和 `modGuid:key`。暂时找不到的键在数据阶段结束后重试，仍缺失时会跳过并记录警告。跳过消耗物品时会一起跳过对应的点数。

## 默认值、冲突与边界

- **本地 vs 跨模组字符串键**：不带冒号的字符串键（如 `"quantum-chip"`）自动解析为当前模组；带冒号的字符串键（如 `"com.other.mod:super-alloy"`）按 `modGuid:key` 跨模组解析。
- `CreateBuilding(key, prefabPath, stackSize, iconPath, iconTag, gridIndex)` 创建新建筑，`CloneBuilding(key, sourceItemKey)` 从当前阶段可见的来源克隆全部模型变体。`CreateSignal(stableId, iconPath, gridIndex)` 和 `CreateTutorial(stableId, layoutFileName, determinatorName)` 接受本地键或带优先编号、旧键的 `ProtoStableId`，直接返回原型。编号范围见[稳定身份](../ProtoRegistration/README.md)。
- **缺失跨模组目标**：当引用的可选联动模组未安装时，无法解析的符号项会记录警告日志而不抛出未处理异常。
- **声明校验**：`.StackSize(...)` 必须为正数；`.Input(...)`、`.Output(...)` 和 `ItemAmount` 的整数 ID、数量与点数必须为正，字符串键不能为空白；`.UnlockLike(sourceItemId)` 要求正数来源物品 ID。非法参数立即抛出 `ArgumentException` 或 `ArgumentOutOfRangeException`，不会进入延迟解析。
- **虚拟图标顺序**：`.Icon(...)` 传入尚未挂载的虚拟路径时先记录待写 `IconPath`，对应虚拟图标挂载完成后自动回写到 `Proto.IconPath`；挂载顺序不影响最终路径。
- 物品、配方和科技构建器可单向隐式转换为对应的原生原型。与 `.Proto` 取得的是同一对象，空构建器转换为空值。链内可用 `.Configure(...)` 修改字段。

## 示例

- [FluentBuilders.md](Examples/FluentBuilders.md)
- [FluentBuildersExample.cs](Examples/FluentBuildersExample.cs)
