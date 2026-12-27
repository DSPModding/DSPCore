# 数据阶段

在插件 `Awake` 里只登记需要的阶段。小例可直接传 lambda，大型模组按任务传具名方法，见[完整示例](../Builders/Examples/PrecisionAssemblyExample.cs)。新增原型统一在 `CreateProtos` 回调里登记。最终值在 `OnProtosLoaded` 中只读查询，回调外可用 `ProtoIds` 查编号。旧调用迁移到下列四个方法后需重新编译。

调用后立即登记一个回调，不需要排序时直接结束。需要排序时写 `mod.ModifyProtos(ModifyRecipes).After("other.mod").Before("last.mod").Priority(10).Purpose("调整配方")`。两个 GUID 都指对方模组，只影响这一次回调在同阶段的顺序。重复追加依赖会去重。就绪的回调按优先级数值从小到大执行，默认 0，同值按登记顺序。优先级和用途以最后一次为准。阶段开始后再改会抛出异常。

- `mod.CreateProtos(...)` 用[流式构建器](../Builders/README.md)声明基础内容。
- `mod.ModifyProtos(...)` 用 `data.GetItem(...)`、`data.GetRecipe(...)` 或 `data.GetTech(...)` 读取和调整前面阶段声明的数据。
- `mod.FinalizeProtos(...)` 做最终调整。若后续回调需要立即看到修改后的关联，调用 `data.RefreshVanillaProtos()` 刷新原版和模组原型的关系。通常可直接等待本阶段末尾的统一刷新。
- `mod.OnProtosLoaded(...)` 在模型挂载和 LDB 派生缓存重建完成后执行，可读取最终预制体。所有新原型须在 `CreateProtos` 结束前提交。构建器只能在创建它的回调内配置。不要在只读阶段写入原生字段。

已有原型可用 `data.RegisterItem`、`data.RegisterRecipe`、`data.RegisterTech` 或 `data.RegisterTutorial`。每个方法接收对应类型的原型并返回原对象。向已开始的阶段追加回调，或向已关闭的阶段声明原型，会抛出 `InvalidOperationException`。

在回调中用 `data.Items`、`data.Recipes`、`data.Techs` 遍历当前阶段可见的原型。每次读取都取得新的[集合快照](../ProtoAccess/README.md)。跨模组修改请放在 `ModifyProtos` 或 `FinalizeProtos`。

## 迁移已有存档

创建物品、配方或科技时使用稳定的本地键和 `preferredId`。编号被占用时可能另行分配。用 `data.RegisterLegacyId` 为已识别的来源格式声明旧编号。特定建筑的旧模型编号用 `data.RegisterLegacyBuildingModel`。参见[稳定身份](../ProtoRegistration/README.md)和[建筑示例](Examples/BuildingMigrationExample.cs)。

`data.AddBuildingModel("model-key", item, prefabPath)` 沿用 `item.DescFields` 和 `item.BuildIndex`，未设置属性数组时使用空数组。新建建筑可直接使用 `data.CreateBuilding`。

## 代码与文件两种写法

从[原版编号模板](../../../../Templates/Vanilla/)选一种语言，将 `Vanilla.cs` 复制到模组工程。中文示例使用 `Vanilla.Item.铁块`、`Vanilla.Recipe.铁块`、`Vanilla.Tech.电磁学`。同名科技按起始等级区分，例如 `Vanilla.Tech.机甲核心_1`。切换游戏语言不影响已编译的模组。

在 `Awake` 绑定后，为每份内容选择一种[导入方式](Examples/ContentImportExample.cs)，调用一次。

- `mod.ImportContentFile("content.json")` 从插件目录读取。`mod.ImportEmbeddedContent("Example.Assets.content.json")` 按完整清单名读取插件或 `assembly:` 指定的程序集。
- `mod.ImportContent(source, "content.json")` 从独立 DLL、目录或包内 TextAsset 读取。若 JSON 使用固定图标路径，先调用 `source.Mount("icons", "Assets/Example/")`。
- `mod.ImportContent(json)` 直接接收 JSON 文本。

三种入口在登记分页和回调前执行相同校验，内容最多 16 × 1024 × 1024 个字符。读取失败会抛出异常。可直接把[示例文件](Examples/content.json)拖进[布局编辑器](../../../../tools/DSPCore.LayoutEditor/README.md)，排好格位与科技连线，选择“模组内容 JSON”保存，再用它替换模组下次加载的文件。请勿用代码再次创建相同内容。

- 根对象要求 `format: "dspcore-content"`、`schemaVersion: 1`。每个表内的 `id` 唯一，范围 1–11999。带 `key` 的行在 CreateProtos 新建，引用它时使用文件中的编号，运行时按稳定键解析。已有模组内容用 `target` 引用稳定键。两者都不填时，编号直接指向已有原型，适用于原版。不同表可以重用相同编号。
- `tabs` 的 `slot` 从 3 开始。带标题时按本地 `id` 注册，引用别人的分页只填 `slot` 和完整 `id`。`gridIndex` 按文件槽位、行、列编码，0 表示隐藏。1 和 2 始终对应原版页。
- 新物品填写类型、堆叠、图标、标签和格位。建筑填写 `prefabPath`，省略 `type` 时默认为 Production。普通物品显式填写 `gridIndex: 0` 可省略图标和标签。隐藏建筑仍须填写这两项。导入时会拒绝拼错的字段名。制造台的 `assemblerRecipeTypes` 字符串数组可混用原版名称（如 `Assemble`）和已登记的类别键。
- 兼容旧模组的独立数字槽须在导入前登记。共享标记 20（配方）、100（物品）无法单独标识类别。新配方优先用登记得到的稳定键。
- 新配方必填原版数字 `type` 或已登记的 `recipeType` 键。时间填写正有限 `seconds` 或整数帧 `timeSpend`（1–21474），二选一。原料与产物各自配对数量数组。`handcraft` 和 `productive` 默认为 true。格位、标签沿用首产物，`iconTag` 可用 1–6 位 ASCII 字母或数字覆盖。科技的 `itemPoints` 是每哈希点数，`hashNeeded` 是总哈希数。
- 无标题分页引用按本模组解析，跨模组使用限定键。创建失败或声明遭拒后，同一文件不执行更新。
- ModifyProtos 仅调整已有物品的格位和建造索引、配方格位、科技的名称、位置、页面、隐藏状态、前置、解锁和哈希总量。文件格式错误会在登记前报错，阶段中缺少目标时查看日志。文件不包含翻译和资源本体。
