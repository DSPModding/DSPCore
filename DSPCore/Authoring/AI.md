# 用 DSPCore 编写模组

面向在模组项目里工作的 AI。先看[作者速查表](../../README.md#添加一组由同一科技解锁的内容)与[精密装配](Content/Builders/Examples/PrecisionAssemblyExample.cs)，用目标项目引用的 `DSPCore.dll` 和同版 `DSPCore.xml` 核实签名。项目配置和已有存档格式以目标项目为准。

## 从需求到可编译代码

1. 列出新增的原型、资源、配方和解锁关系。每种原型用稳定的本地键。翻译变化、调整排列和重构类名时保持键不变。
2. 在插件的 `Awake` 中调用一次 `DspCore.Bind(this)`。整体重制使用 `mod.AsVanillaOverhaul()`。后续用 `mod` 和 `data`，只给外部引用写对方的 `modGuid:key`。
3. 在 `mod.Data` 内先声明物品和建筑，再用两个 `ItemAmount[]` 登记配方，最后创建科技并解锁配方。建筑已经包含物品和模型。只通过培育等途径获得的建筑可以省略制造配方。独立模型见[模型](Content/Models/README.md)。跨模组修改放在 `DataUpdates` 或 `DataFinalFixes`。
4. 创建物品时提供图标、文本图标标签、类型、堆叠和格位。名称键默认取稳定键，翻译交给游戏刷新。检查标签在忽略大小写后是否重复。配方默认使用首产物的图标。科技的基准秒数和消耗总量必须能精确换算成整数点数。
5. 使用 `mod.RegisterTab` 返回的分页计算格位。向作者展示[布局编辑器](../../tools/DSPCore.LayoutEditor/README.md)里的实际排布，核对科技位置、前置和解锁。保留可编辑快照，将导出的 C# 纳入项目并调用一次。若代码已经创建同一科技，只合并变更字段，避免重复创建。文件模式选择“模组内容 JSON”，将 `content.json` 的文本一次传给 `mod.ImportContent`，避免重复生成 C# 声明。参考[文件格式](Content/DataPhases/README.md)，优先使用 `Vanilla.Item`、`Vanilla.Recipe` 和 `Vanilla.Tech`。
6. 编译目标模组。核对最终产物数量、翻译切换、解锁、跨档和第二个模组共存时的表现。明确记录哪些只做了静态检查，哪些已在游戏中验证。

## 按任务查入口

| 任务 | 入口与约束 |
| --- | --- |
| 配置、快捷键、面板 | [Options](Interface/Options/README.md)、[KeyBinds](Interface/KeyBinds/README.md)、[UI](Interface/UI/README.md)。保留输入焦点和关闭时的清理。 |
| 建筑逻辑与存档 | [Components](Simulation/Components/README.md)、[Saves](Simulation/Saves/README.md)、[Blueprints](Simulation/Blueprints/README.md)。区分实体和预建，明确保存的原型编号种类。 |
| 生产与计算器 | [Production](Simulation/Production/README.md)。在 `mod.DataPostLoad` 后查询每个过程支持的机器。只以正净产量建立产物索引。自定义逻辑完全替代原版时排除对应机器。 |
| 联机 | [Multiplayer](Multiplayer/README.md)。先核实主机权限、入房状态、重入与断线清理。 |
| 资源与本地化 | [Resources](Foundation/Resources/README.md)。确认资源根、真实文件名和翻译表可用。 |

# Using DSPCore in a mod project

Start with the [author reference](../../README-EN.md#unlock-a-set-of-items-with-one-technology) and [Precision Assembly](Content/Builders/Examples/PrecisionAssemblyExample.cs). Verify signatures against the target project's DLL and XML. Bind once, keep local keys stable, declare products before recipes and unlock recipes from the technology. A building acquired through gameplay can omit its crafting recipe. Query production after loading and index positive net outputs by supported machine. Leave translation and derived fields to the game. Use the layout editor to review positions with the author. Merge the exported C# once and retain the editable snapshot. The game does not automatically read layout JSON. Compile the target mod and distinguish static checks from in-game results.
