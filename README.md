# DSPCore

**简体中文** | [English](README-EN.md)

<!-- thunderstore:start -->

**DSPCore** 是《戴森球计划》的模组开发框架。模组可以用它添加物品和配方、扩展建造栏、保存数据，并把设置和快捷键放进游戏原有的界面。

[模组作者快速上手](#模组作者快速上手) · [各模块文档与示例](#能力全景与文档导航)

## [打开布局编辑器](https://dspmodding.github.io/DSPCore/)

在游戏「设置 → 模组设置 → DSPCore」点击「导出布局快照」，将打开的文件夹中的 `dspcore-layout-snapshot.json` 和 `layout-iconset.png` 拖进编辑器，即可查看配方网格、物品网格、科技树和信号。无需修改 CFG 或重启游戏。

编辑器默认使用简体中文。点击顶部 English 或在地址后加 `?lang=en` 可切换英文导航、工具栏和导出面板。要查原型来自哪个模组，在「工程管理」里添加本地工程或公开 GitHub 仓库。要调整窗口，先在游戏里打开目标页面，再导出并载入 `dspcore-ui-snapshot.json`。具体接入方式见 [UI 框架](DSPCore/Authoring/Interface/UI/README.md)。

手动安装后双击 `BepInEx/plugins/DSPCore/LayoutEditor/index.html` 即可离线使用。管理器安装时，在当前配置的 `BepInEx/plugins` 下找到 `DSPCore.dll`，打开同目录下的 `LayoutEditor/index.html`。见[编辑器说明](tools/DSPCore.LayoutEditor/README.md)。

## 玩家指南

### 安装与兼容性

用 r2modman 或 Thunderstore 安装 `DSPModding-DSPCore` 及其依赖，然后重启游戏。手动安装时，把压缩包里的 `patchers` 和 `plugins` 合并到当前配置的 `BepInEx` 目录，保留子目录结构。

手动安装后检查 `BepInEx/patchers/DSPCore.Preloader.dll` 和 `BepInEx/plugins/DSPCore/DSPCore.dll`。保留主库同目录的 `DSPCore.xml`、`LayoutEditor/` 和 `bridges/DSPCore.NebulaAdapter.bridge`。

- 其他模组依赖的 CommonAPI、LDBTool、DSPModSave 和 BuildBarTool 可以继续启用。
- 多人游戏请另装 Nebula。DSPCore 检测到 Nebula 后会自动加载包内的联机适配器。

### 常见问题

- **在哪里改设置？** 打开游戏设置里的「模组设置」，选择模组名称。这里只有作者公开的选项。快捷键在「控制」页修改。
- **怎么换建造栏里的物品？** 默认按住左 Ctrl 点击槽位选择物品。清空时先指向目标槽，再按左 Alt。按住两键点击槽位可恢复默认绑定。
- **换电脑要复制哪些存档？** 请一起复制同名的 `.dsv` 和 `.dspcore` 文件，后者保存模组数据。
- **游戏报错怎么办？** 在报错窗口点击 **Copy**，向模组作者反馈时附上诊断报告、模组版本和触发错误的操作。

<!-- thunderstore:end -->

### 更多游戏功能

- **模组开局设定独立子页面**：当已安装模组注册了新游戏开局选项时，星系创建界面仅在沙盒模式下方显示一行 **模组开局设定 → 设置模组开局 >>** 入口按钮；点击后进入可滚动的独立子页面，按模组名称分组展示各自独立的开关与说明，按 `Esc` 返回创建界面。
- **动态图标图集扩容**：当多个大型模组叠加导致物品/配方/科技图标超过原版 `25×25`（625 格）上限时，DSPCore 自动按需扩容至 `32×32` / `40×40` / `50×50` / `64×64`（最高 4,096 槽位），并在运行时同步修补 3D 传送带/分拣器等着色器，彻底消除图集溢出告警。
- **多行建造栏**支持第 2 行及更多行。首次进入且无 DSPCore 建造栏存档时，会自动导入 `RebindBuildBar` 的 `CustomBarBind.cfg` 第 1 行配置。
- **原版成就**默认可用。模组可同时禁用本地和平台的原版成就，未解锁的条目会显示来源和原因。银河系与排行榜上传由单独的开关控制。
- **堆叠与增产设置**可以在原版设置的 DSPCore 分页选择模组修饰器的聚合方式，切换后立即生效。
- **玩家可排序的翻译回退链与本地覆盖**：在原版设置窗口 **模组设置 → DSPCore** 中可自由调整缺翻回退优先级（当前游戏语言永远最优先，后续可对 `模组原生语言`、8 种官方语言及 `原始 Key（立即停止回退）` 上移/下移排序，即时生效）；也可在 `BepInEx/config/DSPCore/Locales/locale-<language>.tsv`（每行 `key<Tab>文本`）覆盖任意模组词条。

### 配置文件与存档文件位置

| 路径 | 作用 |
| --- | --- |
| `<存档目录>/<存档名>.dspcore` | 对应世界的模组数据，包括实体组件和模组登记的进度 |
| `BepInEx/config/DSPCore/StableProtoIds.tsv` | 字符串稳定 ID 到运行时整数 ID 的持久化映射表 |
| `BepInEx/config/DSPCore/GlobalData/<guid>.dspcore` | 跨存档全局数据（不随单个存档删除或自动存档轮换） |
| `BepInEx/config/DSPCore/keybinds.dat` | 扩展快捷键的玩家自定义按键覆盖 |
| `BepInEx/config/DSPCore/Locales/locale-*.tsv` | 玩家自建翻译覆盖文件 |

> **跨配置分享存档和蓝图**　请一起复制同名 `.dsv` 和 `.dspcore`。有受管原型时，`.dsv` 自带身份快照和玩家建造栏覆盖。换电脑后即使编号不同，DSPCore 也会按身份转换原版存档里的引用。模组私有数据仍保存在 `.dspcore`。遇到缺失或不兼容的原型、校验失败，或当前游戏版本无法安全转换时，读档会停止，请按日志检查模组和版本。分享蓝图时，原版可读取保留下来的原版建筑，DSPCore 用压缩包内的增量恢复模组内容。纯原版内容不追加扩展。

---

## 模组作者快速上手

新建 BepInEx 类库，目标框架设为 `net472`。示例使用 C# 12 集合表达式，请使用支持该版本的编译器并设置 `<LangVersion>12.0</LangVersion>`。引用当前配置的 `BepInEx/core/BepInEx.dll`、游戏的 `Assembly-CSharp.dll`、所需 Unity 程序集和实际安装的 `DSPCore.dll`，设置 `<Private>false</Private>`。保留同版本的 `DSPCore.xml` 供 IDE 查询签名。

玩家包提供运行库、XML 和离线编辑器。`plugins/DSPCore/Developer/` 内含起步工程、PDF 手册、[Vanilla 模板](Templates/Vanilla/)、[模块示例](DSPCore/Authoring/) 和 [AI 接入指南](DSPCore/Authoring/AI.md)。构建后把自己的 DLL 和资源放进当前配置的 `BepInEx/plugins/<模组名>/`，重启游戏，查看 `BepInEx/LogOutput.log`。

### 添加一组由同一科技解锁的内容

[精密装配示例](DSPCore/Authoring/Content/Builders/Examples/PrecisionAssemblyExample.cs) 在第一页添加两件材料、一台制造台和三条配方。建筑本身就是第三件物品，另有一个模型。示例复用原版图标和预制体。

编译这个示例时，把 [zh-CN/Vanilla.cs](Templates/Vanilla/zh-CN/Vanilla.cs) 一并复制到模组工程。自己写代码时可以从[八种语言模板](Templates/Vanilla/)中任选一份。每份都提供相同的物品、配方和科技编号，名称使用相应语言，重复科技按起始等级区分。模板只在你的工程内可见。

| 作者要做的事 | 在 `mod.Data` 中调用 | 默认行为与可选设置 |
| --- | --- | --- |
| 添加物品 | `data.CreateItem(key, type, stackSize, iconPath, iconTag, gridIndex)` | 稳定键兼作名称键。仅名称另有翻译键时用 `.Name(...)`。文本图标标签限 1 至 6 位英文字母或数字。 |
| 添加内部物品 | `data.CreateHiddenItem(key, type, stackSize)` | 隐藏格位，可按需添加图标和标签。 |
| 复用已有建筑 | `data.CloneBuilding(key, sourceItemId)` | 一次克隆物品和模型，按需修改格位和文本标签。 |
| 添加建筑 | `data.CreateBuilding(key, prefabPath, stackSize, iconPath, iconTag, gridIndex)` | 自动关联模型。用 `.BuildBar(4)` 让框架在第 4 类排位。 |
| 添加配方 | `data.CreateRecipe("core", ERecipeType.Assemble, 2, [new(plate, 2)], [new(core)])` | 两个数组依次是原料和产物。名称键默认为配方稳定键，首产物提供标签和格位，图标交给游戏处理。 |
| 解锁配方 | `data.CreateTech(key, cost).UnlockRecipe(recipe.Id)` | 一项科技可连续解锁多条配方。按时长和总量用 `ResearchCost.Seconds`，按哈希总量和每哈希点数用 `ResearchCost.Hash`。 |

用 `TabSlot.Vanilla(1)`、`TabSlot.Vanilla(2)` 或 `mod.RegisterTab(id, titleKey, iconPath)` 取得分页。`tab.GridIndex(row, index)` 接受行 1–9、列 1–99。格位 0 表示隐藏。用 `CreateHiddenItem` 省略图标和标签。文本标签不区分大小写。见[构建器](DSPCore/Authoring/Content/Builders/README.md)。

配方时间按每秒 60 帧换算，传入正有限秒数，结果限 1–21474 帧。原料和产物数组均不能为空，数量须为正。默认允许手搓和增产，分别用 `.Handcraft(false)` 和 `.Productive(false)` 关闭。研究消耗按每秒 60 哈希、每件 3600 点换算。`ResearchCost.Seconds(300, new ItemAmount(6001, 200))` 与 `ResearchCost.Hash(18000, new ItemAmount(6001, 40))` 等价，无法整除为每哈希整数点数的总量会被拒绝。

### 1. 新模组基础模板（必选 / 推荐 / 可选）

开发一个新模组时，DSPCore 明确区分**必须遵循的规范**与**按需启用的可选能力**——只引入你真正需要的部分，不做强制样板：

| 级别 | 项 | 说明 |
| --- | --- | --- |
| **必选** | `[BepInPlugin]` + `[BepInDependency(DSPCorePlugin.PluginGuid)]` | 声明模组唯一 GUID，并保证插件在 `DSPCore` 之后加载 |
| **必选** | `var mod = DspCore.Bind(this);` | 在 `Awake()` 中绑定模组上下文（复用 GUID、资源根、程序集与独立 `.cfg`），后续所有 DSPCore 注册都挂在 `mod` 上；**不需要**再像 CommonAPI 那样用 `using (StartModLoad(...))` 包裹作用域 |
| **推荐** | `mod.SetDisplayName(key)` + `xxx.Resource.dll` | 玩家可见文案优先传本地化键，支持明文的参数以各接口说明为准；翻译（8 国语言 `Locale/zh-CN.json` … `ru-RU.json`）与图片统一嵌入附属资源 DLL（`MyMod.Resource.dll`），保持主 DLL 仅含代码、体积最小，方便其他模组直接引用写兼容；`SetDisplayName` 不填时自动回退到插件名/GUID |
| **推荐（JSON 依赖）** | 复用游戏自带 `Newtonsoft.Json.dll` | 戴森球本体已在 `DSPGAME_Data\Managed\Newtonsoft.Json.dll` 内置 `13.0.2`（`AssemblyVersion=13.0.0.0`）。模组如需使用 `Newtonsoft.Json`，请直接引用游戏目录该 DLL（`<Private>false</Private>`）或 NuGet 加 `ExcludeAssets="runtime"`，**切勿打包进 Thunderstore ZIP**（避免审核拦截）；翻译 JSON 加载则由 DSPCore 零依赖内置解析器完成 |
| **推荐（按性质）** | `mod.SetCompetitiveUploadBlocked()` | 涉及数值改动或新内容的模组建议调用：仅阻断银河系/排行榜竞争上传，同时**保留本地与 Steam 成就正常解锁**；纯 UI/信息类模组可不调用 |
| **按需** | `mod.Exclusive(ExclusiveDomain.TechTreeOverhaul)` | 绑定时声明额外的独占范围。原版整体重制调用 `mod.AsVanillaOverhaul()` |
| **可选（按需）** | `mod.OptionsSection(...)` | 在分区或单个配置项上调用 `.ShowInSettings()`，即可在模组设置页显示。其余配置项只写入配置文件。 |

下面的插件会在模组设置页显示一个数值选项，无需额外的资源 DLL。把示例 GUID 换成自己的模组标识。

```csharp
using BepInEx;
using DSPCore;

[BepInPlugin("com.example.quantum", "QuantumMod", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumModPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        var mod = DspCore.Bind(this); // 整体重制可接 .AsVanillaOverhaul()
        var settings = mod.OptionsSection("General").ShowInSettings();
        var speedMul = settings.BindIntRange("SpeedMultiplier", 4, (1, 10), "速度倍率");
        Logger.LogInfo(speedMul.Value);
    }
}
```

需要额外功能时，在 `Awake()` 中按需添加。下节的 `Assets/quantum/` 图标路径使用下面的资源挂载，需要先准备 `QuantumMod.Resource.dll`。开局选项见[新游戏示例](DSPCore/Authoring/Interface/NewGame/Examples/NewGameOptionsExample.cs)。

```csharp
mod.UseResourceAssembly("QuantumMod.Resource.dll");
mod.Resources.MountResourceAssembly("QuantumMod.Resource.Sprites", "Assets/quantum/");
mod.Localization.SetDefaultLanguage("zh-CN");
mod.Localization.Load("QuantumMod.Resource.Locale");
mod.SetDisplayName("mod.quantum.title");
```

### 2. 用流式构建器添加物品、建筑、配方与科技

在上面的 `Awake()` 中登记回调。`Data` 声明新内容，首轮初始化后在 `DataUpdates` 修改已有原型，`DataFinalFixes` 做最后修正，第二轮刷新后在 `DataPostLoad` 只读查询。每个阶段先满足 `After` / `Before` 依赖，再从可执行回调中按 `Priority` 从小到大、同值按登记顺序执行。请在当前回调内完成写入。

```csharp
// 自定义分页（标题传 Key，图标支持虚拟路径或资源文件）
TabSlot tab = mod.RegisterTab("quantum", "tab.quantum.title", "Assets/quantum/tab");

// Data 阶段：按字符串稳定键创建物品、克隆建筑、定义配方与科技（无需手填数字 ID）
mod.Data(data =>
{
    var chip = data.CreateItem("quantum-chip", EItemType.Component, 200,
        "Assets/quantum/chip", "qchip", tab.GridIndex(1, 1))
        .Description("item.quantum_chip.desc");

    var assembler = data.CloneBuilding("quantum-assembler", sourceItemId: 2305)
        .Grid(tab, row: 1, index: 2)
        .IconTag("qasm").BuildBar(4)
        .Icon("Assets/quantum/assembler")
        .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMul.Value);

    var chipRecipe = data.CreateRecipe("quantum-chip", ERecipeType.Assemble, 2, [new(1305)], [new(chip)]);
    var machineRecipe = data.CreateRecipe("quantum-assembler", ERecipeType.Assemble, 3,
        [new(2305), new(chip, 2)], [new(assembler)]);

    data.CreateTech("quantum-tech", ResearchCost.Seconds(60, new ItemAmount(6004, 10)))
        .Description("tech.quantum_crafting.desc", "tech.quantum_crafting.conclusion")
        .Page(TechPage.Technology).Icon(data.GetTech(1312).IconPath).Position(45, -12)
        .PreTech(1312)
        .UnlockRecipe(chipRecipe.Id).UnlockRecipe(machineRecipe.Id);
});
```

### 3. 跨模组联动（无硬引用 DLL）

可选兼容在 `DataUpdates` 查询对方物品。插件已加载，也可能没有登记目标原型。强依赖用 `GetItem`，缺失时会抛出异常。

```csharp
mod.DataUpdates(data =>
{
    if (data.TryGetItem("com.example.quantum:quantum-chip", out var chip))
        chip.StackSize = 300;
}, o => o.After("com.example.quantum"));
```

强依赖原料可在自己的 `Data` 配方里写 `new ItemAmount("com.example.quantum:quantum-chip", 2)`。双方约定的命令与事件见 [Interop](DSPCore/Authoring/Foundation/Interop/README.md)。保留订阅句柄，卸载时释放。

### 4. 游戏存档、模拟组件与蓝图参数

```csharp
int charges = 0;
mod.Save.Register(reader => charges = reader?.ReadInt32() ?? 0,
    writer => writer.Write(charges));

// 按字符串键把自定义实体组件挂到自定义建筑（无 EntityData 结构体膨胀，运行时无锁 O(1) 查询）
mod.RegisterComponentForItem<QuantumAssemblerComponent>("assembler", "quantum-assembler");

// QuantumAssemblerComponent 继承 CoreFactoryComponent，提供 int 类型的 Mode。
mod.RegisterBlueprint("mode",
    (factory, id) => mod.TryGetComponent<QuantumAssemblerComponent>(factory, id, "assembler", out var part)
        ? new[] { part.Mode } : null,
    Apply, options =>
    {
        options.CanPaste = (factory, id, values) => values.Length == 1 && values[0] is 0 or 1
            && mod.TryGetComponent<QuantumAssemblerComponent>(factory, id, "assembler", out _);
        options.ApplyPrebuild = Apply;
    });

void Apply(PlanetFactory factory, int id, int[] values)
{
    if (values.Length == 1 && values[0] is 0 or 1 &&
        mod.TryGetComponent<QuantumAssemblerComponent>(factory, id, "assembler", out var part))
        part.Mode = values[0];
}
```

新游戏或确认缺块时读取器为 `null`，每次加载都要重建本档默认值。只在开局执行的操作用 `mod.OnNewGame`。玩家设置用 Config，跨档筛选等状态由模组主动调用 `mod.GlobalData.Load` 和 `mod.GlobalData.Save`。

上例只允许向已有对应组件的实体粘贴。直接粘贴到负编号预建筑需要单独的目标校验。蓝图建成后由 `ApplyPrebuild` 接收新实体编号。批量机器可用 `mod.OnFactoryTick`，由模组维护每座工厂的数据。

---

## 能力全景与文档导航

总改模组可直接声明[研究矩阵](DSPCore/Authoring/Content/Matrices/README.md)、[配方耗电与溢出](DSPCore/Authoring/Content/Recipes/README.md)、[自定义矿脉](DSPCore/Authoring/Content/Veins/README.md)和[新游戏选项](DSPCore/Authoring/Interface/NewGame/README.md)。[多产物配方界面](DSPCore/Systems/Interface/RecipeSurfaces/README.md)自动扩展。电网节点连接数超过原版 2048 个槽位时，DSPCore 会按需扩容并复用临时数组。

跨模组迁移可从[嵌入翻译表](DSPCore/Authoring/Foundation/Resources/README.md)、[具名存档块](DSPCore/Authoring/Simulation/Saves/README.md)、[选择器](DSPCore/Authoring/Interface/Pickers/README.md)、[分页与卡片](DSPCore/Authoring/Interface/UI/README.md)和[配置元数据](DSPCore/Authoring/Interface/Options/README.md)入手。

所有作者侧 API 均位于 `namespace DSPCore;`，每个能力目录都提供详细的中文 `README.md`、英文 `README-EN.md` 以及 `Examples/` 场景示例代码（`.cs` 示例单独编译验证，不打入主库）。

### Foundation（基础框架）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 核心生命周期与上下文 | `DspCore.Bind(this)` / `mod.DataPostLoad` / `Lifecycle` / `mod.Patch` | 模组上下文、原型加载后初始化、启动/更新/存读档回调、条件补丁平台 | [Core](DSPCore/Authoring/Foundation/Core/README.md) |
| 跨模组互操作 | `mod.RegisterCommand` / `Interop.TryInvoke` / `mod.Subscribe` / `mod.Publish` / `mod.PublishService` | 零 DLL 引用跨模组服务、RPC 与无锁隔离事件总线 | [Interop](DSPCore/Authoring/Foundation/Interop/README.md) |
| 资源与本地化 | `mod.Resources` / `mod.Localization` / `ModResources.Translate` | 资源根解析、虚拟图标挂载、双语本地化与玩家 TSV 翻译覆盖 | [Resources](DSPCore/Authoring/Foundation/Resources/README.md) |
| 声明诊断 | `mod.Warn(...)` / `mod.Error(...)` | `VFPreload` 后自动检查 Proto ID、GridIndex、分页图标、配置页与语言配对 | [Diagnostics](DSPCore/Authoring/Foundation/Diagnostics/README.md) |
| 模组冲突 | `mod.Exclusive(...)`、`Errors.BuildDiagnosticText()` | 主菜单提示冲突，未解决时阻止新游戏、继续和读档，诊断报告列出原版字段覆盖和 Harmony 补丁冲突 | [冲突诊断](DSPCore/Authoring/Foundation/Diagnostics/README.md#模组冲突) |
| 错误与诊断报告 | `mod.ReportException(...)`、`Errors.BuildDiagnosticText(...)` | 致命报错窗口复制/关闭按钮、带星球/实体上下文的错误报告与 Harmony 补丁图 | [Errors](DSPCore/Authoring/Foundation/Errors/README.md) |
| 成就策略 | `mod.SetVanillaAchievementsEnabled(false)`、`mod.SetCompetitiveUploadBlocked()` | 原版成就本地与平台同步开关，竞争性上传单独控制 | [Achievements](DSPCore/Authoring/Foundation/Achievements/README.md) |

### Content（内容与原型）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 流式构建器 | `data.CreateItem` / `CloneItem` / `CloneBuilding` / `CreateRecipe` / `CreateTech` | 字符串稳定 ID、延迟符号解析、一键克隆建筑与自动派生缓存重建 | [Builders](DSPCore/Authoring/Content/Builders/README.md) |
| 四个数据阶段 | `mod.Data` / `mod.DataUpdates` / `mod.DataFinalFixes` / `mod.DataPostLoad` | 声明、修改、最终修正、只读查询 | [DataPhases](DSPCore/Authoring/Content/DataPhases/README.md) |
| 内容文件 | `mod.ImportContentFile` / `mod.ImportEmbeddedContent` | 从模组目录或程序集导入编辑器 JSON | [数据阶段](DSPCore/Authoring/Content/DataPhases/README.md) |
| 自定义矿脉与星球主题 | `mod.CreateVein` / `mod.ModifyPlanetTheme` / `theme.SetVeinDistribution` | 稳定分配 15..63 中的编号，必选普通或珍奇分区，自动着色，生成分布单独设置 | [Veins](DSPCore/Authoring/Content/Veins/README.md) / [PlanetThemes](DSPCore/Authoring/Content/PlanetThemes/README.md) |
| 原型查询与修改 | `data.GetItem` / `GetRecipe` / `GetTech` / `TryGetItemId` | 阶段感知查询（支持整数 ID 与 `"modGuid:key"` 跨模组字符串键） | [ProtoAccess](DSPCore/Authoring/Content/ProtoAccess/README.md) |
| 底层原型注册 | `data.RegisterItem` / `ProtoStableId` / `ProtoIds` | 聚合注册、稳定 ID 分配与别名迁移（`< 12000` 安全区间） | [ProtoRegistration](DSPCore/Authoring/Content/ProtoRegistration/README.md) |
| 物品 / 配方 / 科技 / 指引 | `ItemProto` / `RecipeProto` / `TechProto` 扩展方法，`data.RegisterTutorial` / `data.CreateTutorial` | 链式配置原型，用已有对象注册指引或按稳定键创建指引 | [Items](DSPCore/Authoring/Content/Items/README.md) · [Recipes](DSPCore/Authoring/Content/Recipes/README.md) · [Techs](DSPCore/Authoring/Content/Techs/README.md) · [Tutorials](DSPCore/Authoring/Content/Tutorials/README.md) |
| 研究矩阵 | `mod.RegisterMatrix(itemId, color)` / `Matrices.TryGetIndex` | 将已有物品登记为研究矩阵，保持登记顺序以兼容存档库存 | [Matrices](DSPCore/Authoring/Content/Matrices/README.md) |
| 游戏枚举扩展 | `mod.RegisterRecipeType` / `mod.RegisterItemType`、`SetCustomItemType` | 自定义配方类型过滤（跨星球安全）与预留自定义物品类型槽位 | [GameEnums](DSPCore/Authoring/Content/GameEnums/README.md) |
| 模型与预制体 | `data.CloneModel(...)`、`data.RecolorModel(...)`、`data.ImportModel(...)` | 深拷贝数组字段的 `ModelProto`/`PrefabDesc` 克隆并自动重建 `modelArray` 与 `PrefabDescByModelIndex` | [Models](DSPCore/Authoring/Content/Models/README.md) |
| 图标加载与绑定 | `mod.Resources.MountResourceAssembly` / `mod.Resources.MountAssetBundle` / `mod.Resources.MountIconDirectory` | 资源 DLL、AB 包和 PNG 目录共用虚拟路径，构建器可直接绑定图标 | [Icons](DSPCore/Authoring/Content/Icons/README.md) |

### Simulation（模拟与存档）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 实体组件 | `mod.RegisterComponent<T>` / `mod.RegisterComponentForItem<T>` / `factory.TryGetComponent<T>` | 实体生命周期钩子、无锁 `O(1)` 稀疏查询、零 `EntityData` 膨胀与 `.dspcore` 持久化 | [Components](DSPCore/Authoring/Simulation/Components/README.md) |
| 星球系统 | `mod.OnFactoryTick` / `mod.OnPowerTick` | 工厂生产、电力与绘制 | [Planets](DSPCore/Authoring/Simulation/Planets/README.md) |
| 恒星与银河系统 | `mod.OnStarTick` / `mod.OnGalaxyTick` | 模拟阶段订阅 | [Galaxy](DSPCore/Authoring/Simulation/Galaxy/README.md) |
| 蓝图参数块 | `mod.RegisterBlueprint` | 追加式 tagged block，在复制/蓝图/粘贴/预建筑落地全链路保真 | [Blueprints](DSPCore/Authoring/Simulation/Blueprints/README.md) |
| 堆叠修饰器 | `mod.RegisterStackModifier` / `mod.RefreshStacks` | 分别调整背包、储物箱和物流配送栏的单格容量 | [Stacks](DSPCore/Authoring/Simulation/Stacks/README.md) |
| 增产修饰器 | `mod.RegisterProliferatorModifier` | 按喷涂点数调整额外产出、加速和耗电 | [Proliferators](DSPCore/Authoring/Simulation/Proliferators/README.md) |
| 量化生产过程 | `mod.RegisterProductionProvider(...)`、`Production.GetProcesses()`、`process.EvaluateSafe(...)` | 让计算器和导出工具查询原版与自定义过程的单机净流量、功率和可调参数 | [Production](DSPCore/Authoring/Simulation/Production/README.md) |
| 战斗回调 | `mod.RegisterCombatHooks` / `hooks.Dispose` | 单机和主机的伤害、归零与装填回调 | [Combat](DSPCore/Authoring/Simulation/Combat/README.md) |
| 恒星巨构 | `mod.CreateMegaStructure` / `mod.RequestMegaStructureAssignment` | 按恒星分配类型，统一接收器、编辑器、存档与联机同步 | [MegaStructures](DSPCore/Authoring/Simulation/MegaStructures/README.md) |
| 巨构渲染 | `StellarVirtualMapping`、`VirtualMappedMesh.Draw(...)` | 按相机距离逐顶点映射，让远处巨构与戴森壳保持正确遮挡 | [逐顶点映射](DSPCore/Authoring/Simulation/MegaStructures/README.md#逐顶点映射) |
| 虚拟工厂统计 | `mod.RegisterVirtualStatSource(key, starIndex, titleKey)` / `mod.TryGetVirtualFactoryStat` / `mod.TryGetVirtualTrafficStat` | 将轨道生产和研究来源纳入原版统计、图表与提示 | [Statistics](DSPCore/Authoring/Simulation/Statistics/README.md) |
| 物流运输船 | `mod.RegisterLogisticsShipModifier` / `mod.RegisterLogisticsTripEnergyModifier` | 逐船组合巡航和曲速速度，按航程调整耗电 | [Logistics](DSPCore/Authoring/Simulation/Logistics/README.md) |
| 存档与跨档数据 | `mod.Save.Register(Load, Save)` / `mod.GlobalData.Load` / `mod.GlobalData.Save` / `SaveBlockFormat` | 随游戏保存本局进度，按需读写本模组跨档数据 | [Saves](DSPCore/Authoring/Simulation/Saves/README.md) |

### Interface（界面与交互）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 分页投射 | `mod.RegisterTab` / `TabSlot.TryGet` | 分配 `TabSlot` 并投射到物品/配方/制造器/信号/标签图标五大原版界面 | [Tabs](DSPCore/Authoring/Interface/Tabs/README.md) |
| 模组悬浮球 | `mod.AddHudEntry(id, titleKey, onClick)` | 可拖动、可折叠的共享入口 | [界面](DSPCore/Authoring/Interface/UI/README.md) |
| 选择器弹窗 | `mod.PickItem()` / `mod.PickRecipe()` / `mod.PickSignal()` | 实时过滤、重复 `GridIndex` 兜底与动态行列扩容 | [Pickers](DSPCore/Authoring/Interface/Pickers/README.md) |
| 多行建造栏 | `mod.RegisterBuildBarItem` / `ItemProtoBuilder.BuildBar` | 冲突显式策略、第 2 行+ 扩展按钮、玩家热键覆盖与 `RebindBuildBar` 导入 | [BuildBar](DSPCore/Authoring/Interface/BuildBar/README.md) |
| 快捷键 | `mod.BindKey` | 组合键轮询、原版按键页 `BuiltinKey` 注入与独立 `keybinds.dat` 存储 | [KeyBinds](DSPCore/Authoring/Interface/KeyBinds/README.md) |
| 模组设置 | `mod.OptionsSection` / `OptionSection.ShowInSettings` / `OptionEntry<T>` / `BindBool` / `BindIntRange` | 响应式配置、模组独立 `.cfg`、按需展示到原版设置窗口「模组设置」分页与配置快照导入导出 | [Options](DSPCore/Authoring/Interface/Options/README.md) |
| 新游戏开局设定 | `mod.NewGameOptions.Toggle / Choice / IntRange / FloatRange`、`mod.OnNewGame(...)` | 星系创建单行入口 + 按模组分组的可滚动子页面、开关、枚举、数值与新游戏创建回调 | [NewGame](DSPCore/Authoring/Interface/NewGame/README.md) |
| 通用 UI 框架 | `mod.CreateWindow<T>`、`UiWindow`、控件与网格脚手架 | 通用窗口生命周期、控件、声明式网格与卡片辅助（不含具体业务页面） | [UI](DSPCore/Authoring/Interface/UI/README.md) |

### Multiplayer（可选联机）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 联机软桥 | `mod.RegisterPacket` / `mod.RegisterHostRelay` / `mod.RegisterPlanetData` | 主包零 Nebula 硬引用；检测到 Nebula 后自动加载包内适配器 | [Multiplayer](DSPCore/Authoring/Multiplayer/README.md) |

---

## 旧库共存与迁移指南

在生态过渡期内，玩家无需卸载旧前置库即可与 DSPCore 并存；新模组与迁移模组请直接使用 DSPCore 原生 API：

| 旧库 | 运行时共存策略 | 推荐 DSPCore 替代 |
| --- | --- | --- |
| `CommonAPI` | [接管可投射的分页、按键和翻译](DSPCore/Compatibility/Takeover/README.md)，保留原编号和旧调用对象 | `ModContext`、`Builders`、`Tabs`、`KeyBinds`、`GameEnums`、`Components`、`mod.OnFactoryTick` |
| `LDBTool` | 按原型类型接管可用队列与编辑回调，冲突组保留旧处理 | `mod.Data` / `mod.DataUpdates` / `mod.DataFinalFixes` 与流式构建器 |
| `DSPModSave` | 独立 `.dspcore` 存档互不干扰，兼容桥接旧 `.moddsv` 迁移导入 | `mod.Save.Register(Load, Save)` |
| `BuildBarTool` | `UIBuildMenu.StaticLoad` 补丁排在其后，保护作者默认与玩家覆盖层 | `mod.RegisterBuildBarItem` / `ItemProtoBuilder.BuildBar` |
| `RebindBuildBar` | 首次无 DSPCore 建造栏存档时导入 `CustomBarBind.cfg` 第 1 行配置；不接管其自有 UI | 玩家可直接使用 DSPCore 原版建造栏热键重绑/清空 |

> [旧库接管范围](DSPCore/Compatibility/Takeover/README.md)涵盖部分翻译、建造栏和存档回调。错误诊断会列出实际路由与回落原因。

---

## 项目架构与非目标边界

```text
DSPCore.sln
├── DSPCore/
│   ├── Authoring/         # 作者侧公开 API、描述对象、注册表与 Examples/（按 5 大领域划分）
│   ├── Systems/           # 游戏运行时桥接、投射与 Harmony 补丁（全部 internal）
│   │   ├── Content/IconProjection/            # 图标加载、原型绑定和虚拟前缀
│   │   ├── Simulation/{Stacks,Proliferators}/ # 堆叠容量和增产数据表
│   │   ├── Simulation/{MegaStructures,Statistics,Logistics}/ # 恒星巨构、虚拟工厂和运输船修饰器
│   │   └── Simulation/Production/             # 原版配方与建筑的稳态速率计算
│   ├── Compatibility/     # Coexistence/（运行时共存）、Takeover/（接管策略）
│   └── Internal/          # net472 编译器 polyfill
├── DSPCore.Preloader/     # BepInEx patchers：仅注入 PrefabDesc.customData、PlanetData 出生资源点、枚举扩展等（绝不碰 EntityData）
├── DSPCore.NebulaAdapter/ # 可选 Nebula 传输适配器（唯一硬引用 NebulaAPI 的项目）
├── DSPCore.Packaging/     # Thunderstore 打包工具
└── tests/
    ├── DSPCore.LogicTests/ # 离线单元测试（无需启动游戏）
    └── DSPCore.SmokeMod/   # 手动游戏内实机与 Nebula 双端验收插件（不进正式包）
```

**明确边界**：
- **不做 UI 业务页面**：`UI` 模块仅提供通用窗口、控件、布局与卡片脚手架，不包含具体业务面板或玩家便利功能（如 RecipeFinder、FreeMechaCustom 等）。
- **主程序集零 Nebula 硬引用 + 单包条件懒加载**：`DSPCore.dll` 不硬引用 `NebulaAPI`，Nebula 传输隔离在包内 `bridges/DSPCore.NebulaAdapter.bridge` 中，仅在检测到 Nebula 时由 `DSPCorePlugin` 按需加载。
- **不向 `EntityData` 注入字段**：确保全星区实体数组 `entityPool[]` 零内存膨胀且保持纯值类型（GC 零扫描）。
- **选择器行列自动计算**：由运行时统计全部相关 `GridIndex` 动态扩展，模组无需也不能单独声明选择器尺寸；自建且不复用原版 picker 的第三方界面需独立 adapter。

---

## 构建、测试与打包

### 1. 本机环境配置

复制 `DefaultPath.props.example` 为 `DefaultPath.props`（已加入 `.gitignore`），填写本机游戏目录与 BepInEx Profile 路径。

### 2. 构建与离线验证

```bash
# 构建完整解决方案（期望 0 Warning, 0 Error）
dotnet build DSPCore.sln

# 运行离线逻辑测试（Windows PowerShell 可直接执行下一行）
tests/run-logic-tests.sh
# dotnet run --project tests/DSPCore.LogicTests/DSPCore.LogicTests.csproj

# 源码接线与 SmokeMod 边界守卫
tests/verify-runtime-wiring.sh
tests/verify-smoke-mod.sh
powershell -NoProfile -File tests/verify-public-api.ps1
```

### 3. Thunderstore 打包与包边界校验

先构建 Release。打包器读取已有的同配置产物，省略程序参数时默认读取 Release。

```bash
dotnet build DSPCore.sln -c Release
dotnet run --project DSPCore.Packaging/DSPCore.Packaging.csproj -c Release -- Release
tests/verify-thunderstore-packages.sh
tests/verify-multiplayer-adapter-boundaries.sh
```

打包时，`DSPCore.Packaging` 提取两份根 README 中 `<!-- thunderstore:start -->` 和 `<!-- thunderstore:end -->` 之间的正文，合并成包内的双语 `README.md`。每份文档保留一对标记。区段内的页内链接和相对文档链接会指向 GitHub 上的 `main` 分支。

输出产物位于 `artifacts/thunderstore/`：
- `DSPModding-DSPCore-<version>.zip`（内置 `Preloader`、`DSPCore.dll` 与条件懒加载 `bridges/DSPCore.NebulaAdapter.bridge`，不含 `SmokeMod`）

### 4. 游戏内实机与 Nebula 双端验收

如需验证真实游戏界面或 Nebula 双端房间收发，参见 [tests/DSPCore.SmokeMod/README.md](tests/DSPCore.SmokeMod/README.md)，并配合 `tests/install-smoke-mod.sh`、`tests/verify-smoke-evidence.sh` 及 `tests/*nebula*.sh` 辅助脚本使用。
