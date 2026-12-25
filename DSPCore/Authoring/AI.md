# 用 DSPCore 编写模组

**起步层**用 `DspCore.Bind(this)` 取得 `mod`，绑定资源并在 `mod.Data` 中创建内容。**进阶层**用 `mod` 登记窗口、设置、实体组件、建造栏和存档。**生态层**按需接入 `Interop`、`Multiplayer`、`Production` 和旧档迁移。遇到冲突时从 `Errors.BuildDiagnosticText()` 查看双方及目标。

附属资源 DLL 只在 `mod.UseResourceAssembly("Example.Resource.dll")` 指定一次。挂载 `mod.Resources.MountResourceAssembly("Example.Sprites", "Assets/Example/")` 后，图标字段使用 `Assets/Example/...`。翻译用 `mod.Localization.Load("Example.Locale")`。

面向在模组项目里工作的 AI。先看[作者速查表](../../README.md#添加一组由同一科技解锁的内容)与[精密装配](Content/Builders/Examples/PrecisionAssemblyExample.cs)，用目标项目引用的 `DSPCore.dll` 和同版 `DSPCore.xml` 核实签名。项目配置和已有存档格式以目标项目为准。

## 从需求到可编译代码

1. 列出新增的原型、资源、配方和解锁关系。每种原型用稳定的本地键。翻译变化、调整排列和重构类名时保持键不变。
2. 在插件的 `Awake` 中调用一次 `DspCore.Bind(this)`。整体重制使用 `mod.AsVanillaOverhaul()`。后续用 `mod` 和 `data`，只给外部引用写对方的 `modGuid:key`。
3. 在 `mod.Data` 内先声明物品和建筑，再用两个 `ItemAmount[]` 登记配方，最后创建科技并解锁配方。复用已有建筑用 `data.CloneBuilding`，自带新预制体用 `data.CreateBuilding`。必需引用直接 `data.GetTech(id).IconPath`，可选引用用 `TryGetTech`。只通过培育等途径获得的建筑可以省略制造配方。独立模型见[模型](Content/Models/README.md)。跨模组修改放在 `DataUpdates` 或 `DataFinalFixes`。
4. 纯内部物品用 `data.CreateHiddenItem(key, type, stackSize)`，图标和标签可选。创建普通物品时提供图标、文本图标标签、类型、堆叠和格位。名称键默认取稳定键，翻译交给游戏刷新。检查标签在忽略大小写后是否重复。配方默认使用首产物的图标。科技的基准秒数和消耗总量必须能精确换算成整数点数。
5. 用 `TabSlot.Vanilla(1)` 或 `mod.RegisterTab(id, titleKey, iconPath)` 取得分页，调用 `tab.GridIndex(row, index)`。向作者展示[布局编辑器](../../tools/DSPCore.LayoutEditor/README.md)里的实际排布，核对科技位置、前置和解锁。保留可编辑快照，将导出的 C# 纳入项目并调用一次。若代码已经创建同一科技，只合并变更字段，避免重复创建。文件模式选择“模组内容 JSON”，用 `mod.ImportContentFile("content.json")` 或 `mod.ImportEmbeddedContent(name, assembly)` 读取一次，避免重复生成 C# 声明。参考[文件格式](Content/DataPhases/README.md)，需要具名编号时，从 [Templates/Vanilla](../../Templates/Vanilla/) 只复制一个语言版本到目标项目，按该文件中的标识符写代码。`DSPCore.dll` 不包含 `Vanilla`。
6. 配置对象的独立值用属性，追加依赖用 `After`、`Before`，成对条件用 `RequirePlugin`、`When`。已有 BepInEx 配置先 `BindExisting`，再把返回值交给 UI。需要显示在设置页时调用 `ShowInSettings()`。开局选项用返回的句柄读取和订阅，释放订阅。
7. 编译目标模组。核对最终产物数量、翻译切换、解锁、跨档和第二个模组共存时的表现。明确记录哪些只做了静态检查，哪些已在游戏中验证。

## 按任务查入口

| 任务 | 入口与约束 |
| --- | --- |
| 配置、快捷键、面板 | [Options](Interface/Options/README.md)、[KeyBinds](Interface/KeyBinds/README.md)、[UI](Interface/UI/README.md)。输入用 `Ui.InputField`，对话框用 `UiDialogs`。建筑窗口按数字编号、本地键或外部限定键绑定。`mod.AddHudEntry(id, titleKey, onClick)` 可配置图标、排序和显隐，逐帧条件避免分配。 |
| 建筑逻辑与存档 | [Components](Simulation/Components/README.md)、[Saves](Simulation/Saves/README.md)、[Blueprints](Simulation/Blueprints/README.md)。只写本地键。游戏进度用 `mod.Save.Register(Load, Save)`，新档和缺块传空读取器。跨档数据按需调用 `mod.GlobalData.Load` 和 `mod.GlobalData.Save`。 |
| 生产与计算器 | [Production](Simulation/Production/README.md)。在 `mod.DataPostLoad` 后查询每个过程支持的机器。只以正净产量建立产物索引。自定义逻辑完全替代原版时排除对应机器。 |
| 联机 | [Multiplayer](Multiplayer/README.md)。通过 `Multiplayer.Session.Players` 枚举已知玩家。扣物仅用 `mod.TakeLocalItem` 或 `mod.TakeLocalItems`，远端库存只供查询。 |
| 资源与本地化 | [Resources](Foundation/Resources/README.md)。确认资源根、真实文件名和翻译表可用。 |

# Using DSPCore in a mod project

**Getting started** covers `DspCore.Bind(this)`, resources and content in `mod.Data`. **Advanced features** include windows, settings, components, the build bar and saves. **Ecosystem integration** covers `Interop`, `Multiplayer`, `Production` and legacy saves. Use `Errors.BuildDiagnosticText()` to identify conflicting mods and targets.

Bind a companion DLL once with `mod.UseResourceAssembly("Example.Resource.dll")`. Mount `mod.Resources.MountResourceAssembly("Example.Sprites", "Assets/Example/")` and use `Assets/Example/...` for icon paths. Load translations via `mod.Localization.Load("Example.Locale")`.

Start with the [author reference](../../README-EN.md#unlock-a-set-of-items-with-one-technology) and [Precision Assembly](Content/Builders/Examples/PrecisionAssemblyExample.cs). Verify signatures against the target project's DLL and XML. Bind once, keep local keys stable, declare products before recipes and unlock recipes from the technology. A building acquired through gameplay can omit its crafting recipe. Query production after loading and index positive net outputs by supported machine. Leave translation and derived fields to the game. Use the layout editor to review positions with the author. Merge the exported C# once and retain the editable snapshot. The game does not automatically read layout JSON. Compile the target mod and distinguish static checks from in-game results.

Use `Get*` for required prototypes and `TryGet*` for optional ones. Reuse buildings with `data.CloneBuilding` and supply new prefabs through `data.CreateBuilding`. Use `tab.GridIndex(row, index)` on a vanilla or registered page. Use `mod.Save.Register(Load, Save)` with a nullable reader. Call `mod.GlobalData.Load` and `mod.GlobalData.Save` explicitly for private cross-save data. Read known players from `Multiplayer.Session.Players` and debit only the local inventory with `mod.TakeLocalItem` or `mod.TakeLocalItems`.
