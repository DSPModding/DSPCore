# DSPCore

**简体中文** | [English](README-EN.md)

**DSPCore** 是面向《戴森球计划》（Dyson Sphere Program）的新一代统一底层模组框架。  
它的核心目标是：**比 CommonAPI 更简单、更安全、性能零负担**，用一套统一标准承接原型注册、建造栏、UI/按键/配置、存档、模拟生命周期与大型模组跨模组互操作，同时在生态过渡期内与现有旧库平滑共存。

| 项目 | 说明 |
| --- | --- |
| Thunderstore 发布包 | `DSPModding-DSPCore`（单包内置 `patchers/DSPCore.Preloader.dll`、`plugins/DSPCore/DSPCore.dll` 与条件懒加载 `plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge`） |
| 根命名空间 | `DSPCore` |
| 目标框架 | `.NET Framework 4.7.2`（`net472`） |

---

## 为什么选择 DSPCore

- **一个底层依赖替代多套旧前置**：整合原型注册、分页/选择器、多行建造栏、独立/全局存档、按键/设置页、成就策略、错误诊断、实体/星球/星系模拟与联机抽象；不再需要同时拼凑 CommonAPI、LDBTool、DSPModSave、BuildBarTool 等零散前置。
- **字符串稳定 ID 与三阶段加载**。物品、配方、科技、教程、信号和模型都能使用 `modGuid:key`。`Data`、`DataUpdates`、`DataFinalFixes` 支持按依赖排序。首次分配时对键做哈希并探测空位，后续优先复用 `DSPCore/StableProtoIds.tsv` 中可用的编号。
- **低样板作者体验**：在 `Awake()` 中调用 `DspCore.Bind(this)` 即可复用模组 GUID、资源根、程序集与独立 `.cfg`；内置流式构建器（`CreateItem` / `CloneBuilding` / `CreateRecipe` / `CreateTech`），自动深度克隆模型与预制体、自动解析跨模组符号引用并自动执行原版 `Preload` / `Preload2`。
- **零 DLL 硬引用跨模组互操作**：通过 `DspCore.Interop` 的服务发现、命名命令（RPC）与无锁事件总线，大型模组无需硬引用对方 DLL 即可安全联动，单个订阅者异常不会拖垮其他模组。
- **过渡期运行时共存**：玩家可同时开启 `CommonAPI`、`LDBTool`、`DSPModSave`、`BuildBarTool`，DSPCore 会在运行时协调分页槽位、按键页注入、`VFPreload` 顺序以及 `CommonAPIPreloader.dll` 字段避让。
- **极简零膨胀架构**：`DSPCore.Preloader` **不向 `EntityData` 注入任何字段**（全星区百万级建筑 0 字节膨胀、保持 GC 零引用扫描）；实体组件查找使用按星球按需分配的无锁 `O(1)` 稀疏槽位表；每帧 UI / 按键 / 模拟热路径零分配。

---

## 玩家指南

### 安装

1. 通过 r2modman / Thunderstore 安装 `DSPModding-DSPCore`。
2. 如需多人联机，额外安装 Nebula 联机包即可；DSPCore 会在检测到 Nebula 时自动懒加载内置的 `DSPCore.NebulaAdapter.bridge`（单机不加载，零依赖、零报错）。

### 玩家可见功能

- **原版设置页直接集成**：模组显式标记为展示到设置页的配置会统一出现在原版设置窗口的 **模组设置** 分页中，支持按模组切换、开关、文本、数值、下拉枚举、滑块与重置；可重绑快捷键直接出现在原版**控制（按键）**页。
- **模组开局设定独立子页面**：当已安装模组注册了新游戏开局开关时，星系创建界面仅在沙盒模式下方显示一行 **模组开局设定 → 设置模组开局 >>** 入口按钮；点击后进入可滚动的独立子页面，按模组名称分组展示各自独立的开关与说明，按 `Esc` 返回创建界面。
- **动态图标图集扩容**：当多个大型模组叠加导致物品/配方/科技图标超过原版 `25×25`（625 格）上限时，DSPCore 自动按需扩容至 `32×32` / `40×40` / `50×50` / `64×64`（最高 4,096 槽位），并在运行时同步修补 3D 传送带/分拣器等着色器，彻底消除图集溢出告警。
- **多行建造栏与热键重绑**：支持第 2 行及更多行建造栏。按住重绑键（默认 `LeftControl`）点击槽位可打开物品选择器自定义绑定；按住清空键（默认 `LeftAlt`）悬停槽位可清空（两个按键均可在原版按键页修改）。首次进入且无 DSPCore 建造栏存档时，会自动导入 `RebindBuildBar` 的 `CustomBarBind.cfg` 第 1 行配置。
- **保留本地与平台成就**：默认屏蔽原版异常检测，确保本地/平台成就可用；仅当有模组声明阻断竞争性上传时，屏蔽银河系 / 排行榜上传。
- **堆叠与增产设置**可以在原版设置的 DSPCore 分页选择模组修饰器的聚合方式，切换后立即生效。
- **玩家可排序的翻译回退链与本地覆盖**：在原版设置窗口 **模组设置 → DSPCore** 中可自由调整缺翻回退优先级（当前游戏语言永远最优先，后续可对 `模组原生语言`、8 种官方语言及 `原始 Key（立即停止回退）` 上移/下移排序，即时生效）；也可在 `BepInEx/config/DSPCore/Locales/locale-<language>.tsv`（每行 `key<Tab>文本`）覆盖任意模组词条。
- **报错窗口一键复制诊断**：原版致命错误窗口新增 **Copy** / **Close** 按钮，一键复制包含游戏状态、最近异常、候选模组命中、DSPCore 声明与 Harmony 补丁映射的诊断报告。
- **与旧库同开**：可与 `CommonAPI`、`LDBTool`、`DSPModSave`、`BuildBarTool` 同时启用，无需为了旧模组依赖卸载它们。

### 配置文件与存档文件位置

| 路径 | 作用 |
| --- | --- |
| `<存档目录>/<存档名>.dspcore` | 每个存档独立的模组状态（实体组件、星球/星系系统、建造栏覆盖、稳定 ID 快照与模组自定义存档） |
| `BepInEx/config/DSPCore/StableProtoIds.tsv` | 字符串稳定 ID 到运行时整数 ID 的持久化映射表 |
| `BepInEx/config/DSPCore/GlobalSaves.dspcore` | 跨存档全局数据（不随单个存档删除或自动存档轮换） |
| `BepInEx/config/DSPCore/keybinds.dat` | 扩展快捷键的玩家自定义按键覆盖 |
| `BepInEx/config/DSPCore/Locales/locale-*.tsv` | 玩家自建翻译覆盖文件 |

> **跨配置分享存档和蓝图**　请一起复制同名 `.dsv` 和 `.dspcore`。有受管原型时，`.dsv` 自带身份快照和玩家建造栏覆盖。换电脑后即使编号不同，DSPCore 也会按身份转换原版存档里的引用。模组私有数据仍保存在 `.dspcore`。遇到缺失或不兼容的原型、校验失败，或当前游戏版本无法安全转换时，读档会停止，请按日志检查模组和版本。分享蓝图时，原版可读取保留下来的原版建筑，DSPCore 用压缩包内的增量恢复模组内容。纯原版内容不追加扩展。

---

## 模组作者快速上手

### 1. 新模组基础模板（必选 / 推荐 / 可选）

开发一个新模组时，DSPCore 明确区分**必须遵循的规范**与**按需启用的可选能力**——只引入你真正需要的部分，不做强制样板：

| 级别 | 项 | 说明 |
| --- | --- | --- |
| **必选** | `[BepInPlugin]` + `[BepInDependency(DSPCorePlugin.PluginGuid)]` | 声明模组唯一 GUID，并保证插件在 `DSPCore` 之后加载 |
| **必选** | `var mod = DspCore.Bind(this);` | 在 `Awake()` 中绑定模组上下文（复用 GUID、资源根、程序集与独立 `.cfg`），后续所有 DSPCore 注册都挂在 `mod` 上；**不需要**再像 CommonAPI 那样用 `using (StartModLoad(...))` 包裹作用域 |
| **推荐** | `mod.SetDisplayName(key)` + `xxx.Resource.dll` | 全部公开接口统一**只传本地化 Key**；翻译（8 国语言 `Locale/zh-CN.json` … `ru-RU.json`）与图片统一嵌入附属资源 DLL（`MyMod.Resource.dll`），保持主 DLL 仅含代码、体积最小，方便其他模组直接引用写兼容；`SetDisplayName` 不填时自动回退到插件名/GUID |
| **推荐（JSON 依赖）** | 复用游戏自带 `Newtonsoft.Json.dll` | 戴森球本体已在 `DSPGAME_Data\Managed\Newtonsoft.Json.dll` 内置 `13.0.2`（`AssemblyVersion=13.0.0.0`）。模组如需使用 `Newtonsoft.Json`，请直接引用游戏目录该 DLL（`<Private>false</Private>`）或 NuGet 加 `ExcludeAssets="runtime"`，**切勿打包进 Thunderstore ZIP**（避免审核拦截）；翻译 JSON 加载则由 DSPCore 零依赖内置解析器完成 |
| **推荐（按性质）** | `mod.BlockCompetitiveUpload()` | 涉及数值改动或新内容的模组建议调用：仅阻断银河系/排行榜竞争上传，同时**保留本地与 Steam 成就正常解锁**；纯 UI/信息类模组可不调用 |
| **可选（按需）** | `mod.ClaimExclusiveDomain(...)` | 仅大型总改模组需要声明独占域，冲突时在主菜单直接提示玩家 |
| **可选（按需）** | `OptionsSection` / `NewGameOptions` / `Data` / `SaveAuto` / `KeyBind` / `Multiplayer` | 完全按需接入；配置项默认仅写入 `.cfg` 不占设置页，需要显示在原版「模组设置」页时显式加 `.ForSettingsPage()` 或 `.ShowInSettingsPage()` |

最小可运行基础模板（包含必选规范 + 常见推荐项，不需要的可选段可直接删除）：

```csharp
using BepInEx;
using DSPCore;

// 【必选】声明插件元信息与 DSPCore 依赖
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumModPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.example.quantum";
    public const string PluginName = "QuantumMod";
    public const string PluginVersion = "1.0.0";

    private void Awake()
    {
        // 【必选】绑定当前模组上下文（所有 DSPCore 注册都在 Awake 内完成）
        var mod = DspCore.Bind(this);

        // 【推荐】从附属资源 DLL（MyMod.Resource.dll）按语言加载 8 国扁平 JSON 翻译与图片
        // 主 DLL 仅含代码，不含图片/翻译资源，方便其他模组引用写兼容
        var res = mod.LoadResourceAssembly("QuantumMod.Resource.dll");
        mod.Localization.LoadEmbeddedByLanguage("QuantumMod.Resource.Locale.", res, defaultLanguage: "zh-CN");
        mod.MountResourceAssembly(res, "QuantumMod.Resource.Sprites.", "Assets/quantum/");

        // 【推荐】指定模组显示名 Key（统一复用于「模组设置」「模组开局设定」等界面）
        // 也可完全省略：省略时自动回退到 PluginName / PluginGuid
        mod.SetDisplayName("mod.quantum.title");

        // 【推荐-改玩法/数值模组】仅阻断银河系/排行榜上传，保留本地与 Steam 成就
        // 纯 UI 或不改平衡的辅助模组可省略
        mod.BlockCompetitiveUpload();

        // 【可选】配置项：默认只写入独立 .cfg；加 .ForSettingsPage() 才会显示在原版「模组设置」页
        var settings = mod.OptionsSection("General").ForSettingsPage();
        OptionEntry<int> speedMul = settings.BindIntRange("SpeedMultiplier", 4, "opt.speed_mul.title", 1, 10);

        // 【可选】新游戏开局设定：自动归入星系创建界面的「模组开局设定」跳转子页面
        mod.NewGameOptions.Toggle("fastStart", "newgame.fast_start.title", "newgame.fast_start.tip", defaultValue: false);
        mod.OnNewGame(game =>
        {
            if (mod.NewGameOptions.IsEnabled("fastStart")) ApplyFastStart(game);
        });

        // 支持直接带参数翻译（无需手写 string.Format）
        string status = "ui.speed.status".Translate(speedMul.Value);
    }
}
```

### 2. 用流式构建器添加物品、建筑、配方与科技

在上面的 `Awake()` 中继续使用 `mod.Data(...)` 即可（所有文本参数只传翻译 Key；DSPCore 自动按 `Data` → `DataUpdates` → `DataFinalFixes` → `DataPostLoad` 分阶段并批量提交）：

```csharp
// 自定义分页（标题传 Key，图标支持虚拟路径或资源文件）
TabSlot tab = mod.AddTab("quantum", "tab.quantum.title", "Assets/quantum/tab");

// Data 阶段：按字符串稳定键创建物品、克隆建筑、定义配方与科技（无需手填数字 ID）
mod.Data(data =>
{
    data.CreateItem("quantum-chip", nameKey: "item.quantum_chip.name")
        .Description("item.quantum_chip.desc")
        .StackSize(200)
        .Grid(tab, row: 1, index: 1)
        .Icon("Assets/quantum/chip");

    data.CloneBuilding("quantum-assembler", sourceItemId: 2305, nameKey: "item.quantum_assembler.name")
        .Grid(tab, row: 1, index: 2)
        .BuildBar(category: 3, row: 2, index: 1)
        .Icon("Assets/quantum/assembler")
        .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMul.Value);

    data.CreateRecipe("make-quantum-chip", ERecipeType.Assemble, timeSpend: 120, nameKey: "recipe.make_quantum_chip.name")
        .Input(1305, 1)                 // 原版量子芯片（整数 ID）
        .Output("quantum-chip", 1)      // 本模组字符串稳定键
        .Grid(tab, row: 1, index: 1);

    data.CreateTech("quantum-tech", nameKey: "tech.quantum_crafting.name")
        .Description("tech.quantum_crafting.desc", "tech.quantum_crafting.conclusion")
        .PreTech(1312)
        .Matrix(6004, 10)
        .UnlockRecipe("make-quantum-chip");
});
```

### 3. 跨模组联动（无硬引用 DLL）

两个大型模组可以通过 `DataUpdates` + `"modGuid:key"` 引用彼此的物品/配方，并通过 `Interop` 调用命令或订阅事件：

```csharp
// 模组 A：提供命令并发布事件
mod.RegisterCommand<int, int>("com.example.quantum:get-bonus", planetId => CalcBonus(planetId), "查询星球量子加成");
Interop.Publish("com.example.quantum:reactor-overloaded", planetId);

// 模组 B：无需引用模组 A 的 DLL，直接按字符串键联动
mod.DataUpdates(data =>
{
    if (data.TryResolveItemId("com.example.quantum:quantum-chip", out var chipId))
    {
        data.CreateRecipe("super-core", ERecipeType.Assemble, timeSpend: 180)
            .Input("com.example.quantum:quantum-chip", 2)
            .Output("super-core-item", 1);
    }
}, after: new[] { "com.example.quantum" });

mod.Subscribe<int>("com.example.quantum:reactor-overloaded", planetId => OnOverload(planetId));

if (Interop.TryInvoke<int, int>("com.example.quantum:get-bonus", planetId, out var bonus))
{
    // 使用模组 A 的加成值
}
```

### 4. 自动存档、模拟组件与蓝图参数

```csharp
private sealed class ModSaveState
{
    [CoreSaveField("charges")]
    public Dictionary<int, int> PlanetCharges { get; set; } = new();

    [CoreSaveField("unlocked_tags")]
    public HashSet<string> UnlockedTags { get; set; } = new();
}

// 自动序列化基本类型、数组、List<T>、HashSet<T>、Dictionary<K,V> 与嵌套 [CoreSaveField] 对象
var state = mod.SaveAuto<ModSaveState>(version: 1);

// 按字符串键把自定义实体组件挂到自定义建筑（无 EntityData 结构体膨胀，运行时无锁 O(1) 查询）
mod.ComponentForItem<QuantumAssemblerComponent>("com.example.quantum.assembler", "quantum-assembler");

// 蓝图复制粘贴参数块（追加到 BuildingParameters.parameters 尾部，不与其他模组抢固定槽位）
mod.Blueprint(
    "com.example.quantum.mode",
    copy: (factory, entityId) => new[] { ReadMode(factory, entityId) },
    paste: (factory, entityId, data) => WriteMode(factory, entityId, data[0]));
```

> **大型工业模组性能提示**：若你的模组会在单星区生成数万台同类型自定义机器，推荐注册一个 `CorePlanetSystem` 自行维护 `struct[]` 紧凑数据池，而不是为每台机器分配一个独立的托管 `CoreFactoryComponent` 对象。

---

## 能力全景与文档导航

总改模组可直接声明[研究矩阵](DSPCore/Authoring/Content/Matrices/README.md)、[配方耗电与溢出](DSPCore/Authoring/Content/Recipes/README.md)、[固定矿脉编号](DSPCore/Authoring/Content/Veins/README.md)和[新游戏选项](DSPCore/Authoring/Interface/NewGame/README.md)。[多产物配方界面](DSPCore/Systems/Interface/RecipeSurfaces/README.md)自动扩展。电网节点连接数超过原版 2048 个槽位时，DSPCore 会按需扩容并复用临时数组。

跨模组迁移可从[嵌入翻译表](DSPCore/Authoring/Foundation/Resources/README.md)、[具名存档块](DSPCore/Authoring/Simulation/Saves/README.md)、[选择器](DSPCore/Authoring/Interface/Pickers/README.md)、[分页与卡片](DSPCore/Authoring/Interface/UI/README.md)和[配置元数据](DSPCore/Authoring/Interface/Options/README.md)入手。

所有作者侧 API 均位于 `namespace DSPCore;`，每个能力目录都提供详细的中文 `README.md`、英文 `README-EN.md` 以及 `Examples/` 场景示例代码（`.cs` 示例排除编译，仅供查阅）。

### Foundation（基础框架）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 核心生命周期与上下文 | `DspCore.Bind(this)`、`Features`、`Modules`、`Lifecycle`、`Patches` | 模组上下文、功能/模块拓扑初始化、启动/更新/存读档回调、条件补丁平台 | [Core](DSPCore/Authoring/Foundation/Core/README.md) |
| 跨模组互操作 | `Interop.RegisterCommand` / `TryInvoke` / `Subscribe` / `Publish` / `PublishService` | 零 DLL 引用跨模组服务、RPC 与无锁隔离事件总线 | [Interop](DSPCore/Authoring/Foundation/Interop/README.md) |
| 资源与本地化 | `ModResources.Pack(...)`、`mod.Text(...)`、`ModResources.Translate(...)` | 资源根解析、虚拟图标挂载、双语本地化与玩家 TSV 翻译覆盖 | [Resources](DSPCore/Authoring/Foundation/Resources/README.md) |
| 声明诊断 | `Diagnostics.Warn(...)` / `Error(...)` | `VFPreload` 后自动检查 Proto ID、GridIndex、分页图标、配置页与语言配对 | [Diagnostics](DSPCore/Authoring/Foundation/Diagnostics/README.md) |
| 模组冲突 | `mod.ClaimExclusiveDomain(...)`、`Diagnostics.GetExclusiveDomainConflicts()` | 主菜单提示独占域冲突，诊断报告列出原版字段覆盖和 Harmony 补丁冲突 | [冲突诊断](DSPCore/Authoring/Foundation/Diagnostics/README.md#模组冲突) |
| 错误与诊断报告 | `Errors.ReportException(...)`、`Errors.BuildDiagnosticText(...)` | 致命报错窗口复制/关闭按钮、带星球/实体上下文的错误报告与 Harmony 补丁图 | [Errors](DSPCore/Authoring/Foundation/Errors/README.md) |
| 成就策略 | `Achievements.BlockCompetitiveUpload(...)` | 默认保留本地/平台成就并屏蔽异常检测，按需聚合阻断银河系/排行榜上传 | [Achievements](DSPCore/Authoring/Foundation/Achievements/README.md) |

### Content（内容与原型）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 流式构建器 | `data.CreateItem` / `CloneItem` / `CloneBuilding` / `CreateRecipe` / `CreateTech` | 字符串稳定 ID、延迟符号解析、一键克隆建筑与自动派生缓存重建 | [Builders](DSPCore/Authoring/Content/Builders/README.md) |
| 三阶段数据管线 | `ProtoRegistration.Data` / `DataUpdates` / `DataFinalFixes` | Factorio 风格三阶段回调，支持 `after` / `before` 模组依赖拓扑排序 | [DataPhases](DSPCore/Authoring/Content/DataPhases/README.md) |
| 原型查询与修改 | `data.FindItem` / `FindRecipe` / `FindTech` / `TryResolveItemId` | 阶段感知查询（支持整数 ID 与 `"modGuid:key"` 跨模组字符串键） | [ProtoAccess](DSPCore/Authoring/Content/ProtoAccess/README.md) |
| 底层原型注册 | `ProtoRegistration`、`ProtoStableId` | 聚合注册、稳定 ID 分配与别名迁移（`< 12000` 安全区间） | [ProtoRegistration](DSPCore/Authoring/Content/ProtoRegistration/README.md) |
| 物品 / 配方 / 科技 / 指引 | `ItemProto` / `RecipeProto` / `TechProto` / `TutorialProto` 扩展方法 | 对象链式短入口设置 `GridIndex`、图标绑定与直接注册 | [Items](DSPCore/Authoring/Content/Items/README.md) · [Recipes](DSPCore/Authoring/Content/Recipes/README.md) · [Techs](DSPCore/Authoring/Content/Techs/README.md) · [Tutorials](DSPCore/Authoring/Content/Tutorials/README.md) |
| 游戏枚举扩展 | `GameEnums.RegisterRecipeType` / `RegisterItemType`、`SetCustomItemType` | 自定义配方类型过滤（跨星球安全）与预留自定义物品类型槽位 | [GameEnums](DSPCore/Authoring/Content/GameEnums/README.md) |
| 模型与预制体 | `ModelProto.CloneAsModel(...)`、`Models.CloneModel(...)` | 深拷贝数组字段的 `ModelProto`/`PrefabDesc` 克隆并自动重建 `modelArray` 与 `PrefabDescByModelIndex` | [Models](DSPCore/Authoring/Content/Models/README.md) |
| 图标加载与绑定 | `mod.MountResourceAssembly`、`MountAssetBundle`、`MountIconDirectory`、`Icons.FromAssemblyFile` | 资源 DLL、AB 包和 PNG 目录共用虚拟路径，构建器可直接绑定图标 | [Icons](DSPCore/Authoring/Content/Icons/README.md) |

### Simulation（模拟与存档）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 实体组件 | `Components.Register<T>`、`mod.ComponentForItem<T>`、`Components.TryGet<T>` | 实体生命周期钩子、无锁 `O(1)` 稀疏查询、零 `EntityData` 膨胀与 `.dspcore` 持久化 | [Components](DSPCore/Authoring/Simulation/Components/README.md) |
| 星球系统 | `PlanetSystems.Register<T>`、`mod.PlanetSystem<T>` | 按 `PlanetFactory` 管理的绘制/电力/工厂 Tick 与延迟恢复 | [Planets](DSPCore/Authoring/Simulation/Planets/README.md) |
| 恒星与银河系统 | `GalaxySystems.RegisterStar<T>` / `RegisterGalaxy<T>` | 恒星与银河级模拟生命周期与持久化 | [Galaxy](DSPCore/Authoring/Simulation/Galaxy/README.md) |
| 蓝图参数块 | `Blueprints.Register(...)`、`mod.Blueprint(...)` | 追加式 tagged block，在复制/蓝图/粘贴/预建筑落地全链路保真 | [Blueprints](DSPCore/Authoring/Simulation/Blueprints/README.md) |
| 堆叠修饰器 | `Stacks.Register(...)`、`mod.StackModifier(...)` | 分别调整背包、储物箱和物流配送栏的单格容量 | [Stacks](DSPCore/Authoring/Simulation/Stacks/README.md) |
| 增产修饰器 | `Proliferators.Register(...)`、`RegisterRange(...)` | 按喷涂点数调整额外产出、加速和耗电 | [Proliferators](DSPCore/Authoring/Simulation/Proliferators/README.md) |
| 量化生产过程 | `mod.RegisterProductionProvider(...)`、`Production.GetProcesses()`、`Production.EvaluateSafe(...)` | 让计算器和导出工具查询原版与自定义过程的单机净流量、功率和可调参数 | [Production](DSPCore/Authoring/Simulation/Production/README.md) |
| 战斗回调 | `CombatHooks.Register(...)` | 单机和主机的伤害、归零与装填回调 | [Combat](DSPCore/Authoring/Simulation/Combat/README.md) |
| 恒星巨构 | `MegaStructures.Register(...)`、`MegaStructures.RequestAssign(...)` | 按恒星分配类型，统一接收器、编辑器、存档与联机同步 | [MegaStructures](DSPCore/Authoring/Simulation/MegaStructures/README.md) |
| 巨构渲染 | `StellarVirtualMapping`、`VirtualMappedMesh.Draw(...)` | 按相机距离逐顶点映射，让远处巨构与戴森壳保持正确遮挡 | [逐顶点映射](DSPCore/Authoring/Simulation/MegaStructures/README.md#逐顶点映射) |
| 虚拟工厂统计 | `VirtualStats.Register(...)`、`VirtualStats.TryGetFactoryStat(...)` | 将轨道生产和研究来源纳入原版统计、图表与提示 | [Statistics](DSPCore/Authoring/Simulation/Statistics/README.md) |
| 物流运输船 | `Logistics.RegisterShipModifier(...)`、`Logistics.RegisterTripEnergyModifier(...)` | 逐船组合巡航和曲速速度，按航程调整耗电 | [Logistics](DSPCore/Authoring/Simulation/Logistics/README.md) |
| 自定义矿脉与星球主题 | `mod.AddVein(...)`、`mod.ModifyPlanetTheme(...)`、`theme.SetVeinDistribution(...)` | 连续分配自定义矿脉 ID（15..63）、自动着色与矿脉分布数组扩容 | [Veins](DSPCore/Authoring/Content/Veins/README.md) / [PlanetThemes](DSPCore/Authoring/Content/PlanetThemes/README.md) |
| 存档与全局存档 | `Saves.Auto<T>`、`Saves.GlobalAuto<T>`、`Saves.Register`、`SaveBlockFormat` | `.dspcore` 独立存档、集合/嵌套对象自动序列化与跨存档 `GlobalSaves.dspcore` | [Saves](DSPCore/Authoring/Simulation/Saves/README.md) |

### Interface（界面与交互）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 分页投射 | `Tabs.AddTab(...)`、`mod.AddTab(...)` | 分配 `TabSlot` 并投射到物品/配方/制造器/信号/标签图标五大原版界面 | [Tabs](DSPCore/Authoring/Interface/Tabs/README.md) |
| 选择器弹窗 | `Pickers.Open(...)` | 实时过滤、重复 `GridIndex` 兜底与动态行列扩容 | [Pickers](DSPCore/Authoring/Interface/Pickers/README.md) |
| 多行建造栏 | `ItemProto.SetBuildBar(...)`、`BuildBar.BindQuickBar(...)` | 冲突显式策略、第 2 行+ 扩展按钮、玩家热键覆盖与 `RebindBuildBar` 导入 | [BuildBar](DSPCore/Authoring/Interface/BuildBar/README.md) |
| 快捷键 | `KeyBinds.Register(...)`、`mod.KeyBind(...)` | 组合键轮询、原版按键页 `BuiltinKey` 注入与独立 `keybinds.dat` 存储 | [KeyBinds](DSPCore/Authoring/Interface/KeyBinds/README.md) |
| 模组设置 | `mod.OptionsSection(...)`、`.ForSettingsPage()`、`BindBool` / `BindIntRange` / `OptionEntry<T>` | 响应式配置、模组独立 `.cfg`、按需展示到原版设置窗口「模组设置」分页与配置快照导入导出 | [Options](DSPCore/Authoring/Interface/Options/README.md) |
| 新游戏开局设定 | `mod.NewGameOptions.Toggle(...)`、`mod.OnNewGame(...)` | 星系创建单行入口 + 按模组分组的可滚动子页面、独立开关与新游戏创建回调 | [NewGame](DSPCore/Authoring/Interface/NewGame/README.md) |
| 通用 UI 框架 | `UiWindowManager`、`UiWindow`、控件与网格脚手架 | 通用窗口生命周期、控件、声明式网格与卡片辅助（不含具体业务页面） | [UI](DSPCore/Authoring/Interface/UI/README.md) |

### Multiplayer（可选联机）

| 能力 | 推荐入口 | 说明 | 文档 |
| --- | --- | --- | --- |
| 联机软桥 | `Multiplayer.RegisterPacket` / `RegisterHostRelay` / `RegisterPlanetData` | 主包零 Nebula 硬引用；安装 `DSPCore.NebulaAdapter` 后自动接入真实 Nebula 传输 | [Multiplayer](DSPCore/Authoring/Multiplayer/README.md) |

---

## 旧库共存与迁移指南

在生态过渡期内，玩家无需卸载旧前置库即可与 DSPCore 并存；新模组与迁移模组请直接使用 DSPCore 原生 API：

| 旧库 | 运行时共存策略 | 推荐 DSPCore 替代 |
| --- | --- | --- |
| `CommonAPI` | 自动探测外部 `TabSystem` 槽位与按钮偏移、`CustomKeyBindSystem` 最大按键 ID、`CommonAPIPreloader.dll` 字段避让，以及补丁执行顺序 | `ModContext`、`Builders`、`Tabs`、`KeyBinds`、`GameEnums`、`Components`、`PlanetSystems` |
| `LDBTool` | `VFPreload` 阶段补丁排在 `LDBTool` 之后，安全追加并重建缓存 | `ProtoRegistration.Data` / `DataUpdates` / `DataFinalFixes` 与流式构建器 |
| `DSPModSave` | 独立 `.dspcore` 存档互不干扰，兼容桥接旧 `.moddsv` 迁移导入 | `Saves.Auto<TState>`、`Saves.GlobalAuto<TState>`、`Saves.Register` |
| `BuildBarTool` | `UIBuildMenu.StaticLoad` 补丁排在其后，保护作者默认与玩家覆盖层 | `ItemProto.SetBuildBar(...)`、`BuildBar.BindQuickBarWithResult(...)` |
| `RebindBuildBar` | 首次无 DSPCore 建造栏存档时导入 `CustomBarBind.cfg` 第 1 行配置；不接管其自有 UI | 玩家可直接使用 DSPCore 原版建造栏热键重绑/清空 |

> `DSPCore/Compatibility/Takeover/` 中的运行时接管策略**默认禁用**，状态可在错误诊断文本中查看。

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
```

### 3. Thunderstore 打包与包边界校验

先运行 `dotnet build DSPCore.sln`（打包工具直接打包已有输出，不重新编译）：

```bash
dotnet run --project DSPCore.Packaging/DSPCore.Packaging.csproj
tests/verify-thunderstore-packages.sh
tests/verify-multiplayer-adapter-boundaries.sh
```

输出产物位于 `artifacts/thunderstore/`：
- `DSPModding-DSPCore-<version>.zip`（内置 `Preloader`、`DSPCore.dll` 与条件懒加载 `bridges/DSPCore.NebulaAdapter.bridge`，不含 `SmokeMod`）

### 4. 游戏内实机与 Nebula 双端验收

如需验证真实游戏界面或 Nebula 双端房间收发，参见 [tests/DSPCore.SmokeMod/README.md](tests/DSPCore.SmokeMod/README.md)，并配合 `tests/install-smoke-mod.sh`、`tests/verify-smoke-evidence.sh` 及 `tests/*nebula*.sh` 辅助脚本使用。
