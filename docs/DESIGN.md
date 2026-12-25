# 1 · 作者要写什么，哪些工作交给 DSPCore？

**快速复审**　先读下面的作者代码，检查是否出现重复身份、硬编码空闲编号或原版初始化细节。再看 [运行顺序与兼容](RUNTIME.md) 中谁负责数据、谁负责清理，最后用 [验收反例](ACCEPTANCE.md) 判断测试能否发现错误。复审一组提交时用 `git diff <基线>..HEAD -- 'docs/*.md'`。

## 一座建筑、两个组件、三条配方、同一项科技

[精密装配示例](../DSPCore/Authoring/Content/Builders/Examples/PrecisionAssemblyExample.cs) 在 `Awake` 中绑定一次，登记翻译，然后调用 `mod.Data(Register)`。下面的函数直接取自可编译示例。读完应当能说出建筑放在哪、怎么造、什么时候解锁。

<!-- example -->
```csharp
private static void Register(ProtoPhaseContext data)
{
    const int iron = Vanilla.Item.铁块, circuit = Vanilla.Item.电路板, assembler = Vanilla.Item.制造台MkI;
    const int blueMatrix = Vanilla.Item.电磁矩阵, electromagnetism = Vanilla.Tech.电磁学;
    var page = TabSlot.Vanilla(1);
    var plate = data.CreateItem("precision.plate", EItemType.Component, 100,
        data.GetItem(iron).IconPath, "pplate", page.GridIndex(8, 1));
    var core = data.CreateItem("precision.core", EItemType.Component, 100,
        data.GetItem(circuit).IconPath, "pcore", page.GridIndex(8, 2));
    var machine = data.CloneBuilding("precision.machine", assembler)
        .StackSize(50).IconTag("pasm").Grid(page, 8, 3).BuildBar(4);

    var a = data.CreateRecipe("precision.plate", ERecipeType.Assemble, 1, [new(iron, 2)], [new(plate)]);
    var b = data.CreateRecipe("precision.core", ERecipeType.Assemble, 2, [new(plate, 2)], [new(core)]);
    var c = data.CreateRecipe("precision.machine", ERecipeType.Assemble, 3, [new(core, 4)], [new(machine)]);

    data.CreateTech("precision.tech", ResearchCost.Seconds(300, new ItemAmount(blueMatrix, 200)))
        .Page(TechPage.Technology).Icon(data.GetTech(electromagnetism).IconPath).Position(45, -12).PreTech(electromagnetism)
        .UnlockRecipe(a.Id).UnlockRecipe(b.Id).UnlockRecipe(c.Id);
}
```
<!-- /example -->

| 设计选择 | 作者决定 | 底层和原版可以推导的内容 |
| --- | --- | --- |
| 复用制造台 | 来源、外观差异、格位与建造分类 | 克隆关联模型，分配独立编号。新预制体用 `CreateBuilding`。巨构等用途可单独建模型。 |
| 制造和解锁 | 每条配方选一种类别、秒数和两组数量，科技一次声明解锁 | 新配方默认可手搓和增产。首产物提供默认格位，空图标由原版回退。机器可接受多类，机器与配方同为标记 20 时须查实际类别。 |
| 研究与显示 | 300 秒用 200 个蓝矩阵，物品名沿用稳定键 | 每秒 60 哈希，每件 3600 点，折合每哈希 40 点。除不尽时拒绝。分页身份与标题可分别命名，改标题不改引用。 |
| 游戏与跨档 | 模组提供读写方法，决定跨档读写时机 | `mod.Save.Register` 随游戏调度。新游戏或确认缺块才用空读取器初始化。`mod.GlobalData` 按模组独立读写。玩家选项走配置。 |

<details>
<summary>展开核对常用入口的参数、返回值与默认值</summary>

以下签名取自 DLL 元数据，扩展方法按接收对象显示。`Load` 的 `BinaryReader` 可以为空。按任务查其余入口见 [作者指南](../DSPCore/Authoring/AI.md)。

<!-- signatures -->
```text
ModContext DspCore.Bind(BaseUnityPlugin plugin)
void mod.Data(Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null)
void mod.DataUpdates(Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null)
void mod.DataFinalFixes(Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null)
void mod.DataPostLoad(Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null)
TabSlot mod.RegisterTab(string id, string titleKey, string iconPath = "")
RecipeType mod.RegisterRecipeType(string id)
void mod.RegisterBlueprint(string blockId, Func<PlanetFactory, int, int[]?> copy, Action<PlanetFactory, int, int[]> paste, Action<BlueprintOptions>? configure = null)
ItemProtoBuilder ProtoPhaseContext.CreateItem(ProtoStableId stableId, EItemType type, int stackSize, string iconPath, string iconTag, int gridIndex)
ItemProtoBuilder ProtoPhaseContext.CreateHiddenItem(ProtoStableId stableId, EItemType type, int stackSize)
ItemProtoBuilder ProtoPhaseContext.CloneBuilding(ProtoStableId stableId, int sourceItemId, int modelIndex = 0)
ItemProtoBuilder ProtoPhaseContext.CloneBuilding(ProtoStableId stableId, string sourceItemKey, int modelIndex = 0)
ItemProtoBuilder ProtoPhaseContext.CreateBuilding(ProtoStableId stableId, string prefabPath, int stackSize, string iconPath, string iconTag, int gridIndex)
RecipeProtoBuilder ProtoPhaseContext.CreateRecipe(ProtoStableId stableId, RecipeType type, double seconds, ItemAmount[] inputs, ItemAmount[] outputs)
TechProtoBuilder ProtoPhaseContext.CreateTech(ProtoStableId stableId, ResearchCost cost)
ItemProtoBuilder ItemProtoBuilder.AssemblerRecipeType(RecipeType first, params RecipeType[] others)
void SaveContext.Register(Action<BinaryReader?> load, Action<BinaryWriter> save, Action<SaveOptions>? configure = null)
void GlobalDataContext.Load(Action<BinaryReader?> load)
void GlobalDataContext.Save(Action<BinaryWriter> save)
```
<!-- /signatures -->

</details>

## 一、DSPCore 要解决的根本问题

DSPCore 让《戴森球计划》的模组作者（包括人类作者与 AI）**只表达自己的游戏设计**，把需要理解原版内部实现、容易跨模组冲突、且会在每个模组重复出现的基础机制统一交给底层。

1. **作者只写玩法设计，不写原版内部杂活**
   - 作者关心的是物品/建筑叫什么、用什么模型、原料产物、解锁科技、特殊逻辑、界面交互和需要保存的业务状态。
   - 物品与模型编号分配、`LDB` 注入与 `Preload` 时机、派生缓存刷新、材质克隆隔离、GPU 实例化扩容、建造栏排布与玩家重绑保留、实体升级与拆除清理、蓝图参数透传、跨配置读档重映射、联机基础传输，全部由 DSPCore 承担。
2. **先吃透原版机制，优先开放原版已有能力，再按需扩展**
   - 不另造平行机制替代原版已经具备的流程。
   - 例如：`ItemProto.Name` 为翻译键、`name` 由原版翻译流程填充；配方图标留空时由原版从首产物继承；`recipes` / `maincraft` / `preTech` 交由原版派生并确保缓存正确失效重算；增产剂沿用原版 `1/40` 步长而不强行修改燃料扣减公式。
   - 仅在原版能力存在硬限制且具备全生态价值处做统一扩展（如稳定字符串 ID 与跨编号重映射、图集突破 625 槽、超 6 原料槽、多产物界面、自定义加工类别、自定义矿脉/主题/矩阵/巨构公共机制、可选 Nebula 软联机）。
3. **模组之间天然可组合，无需作者提前互相协调**
   - 严格区分四类多模组交互，底层可承担更高的内部算法复杂度以换取全生态开发成本下降：

| 组合情形 | DSPCore 的职责 |
| --- | --- |
| 各自新增内容（物品、配方、科技、矿脉等） | 自动分配编号，互不冲突 |
| 同名私有对象（组件、分页、蓝图块、统计源、联机包、加工类别等） | 自动绑定所属模组 GUID，严格隔离 |
| 共用同一公共机制（建造栏、增产/堆叠修饰器、开局选项、设置页等） | 按统一规则自动排布、合并或聚合（如建造栏同模组按 10 槽分组集中排布且不覆写玩家重绑） |
| 对同一目标提出不可兼容修改，或声明为原版整体重制 | 自动识别双方模组与冲突对象，明确提示并阻断进档（整体重制通过 `.AsVanillaOverhaul()` 互斥） |

4. **降低的是“必须懂游戏源码”的认知门槛，而不只是代码字数**
   - 作者只输入自己在设计模组时本来就知道的信息（如研究秒数、总消耗矩阵数、`Vanilla.Item.*`、分页与行列），由 DSPCore 推导原本需要查反编译才能知道的数值（Tick 换算、每哈希点数、数字 ID、`GridIndex` 编码、模型编号、Unity Resources 路径）。
   - 面向作者的代码必须“没学过 DSPCore 也能看懂意图”。
5. **稳定字符串身份贯通全链路，支撑“AI 生成 + 人类可视化参与”闭环**
   - 同一套稳定字符串身份同时贯穿模组源码、AI 理解、可视化布局编辑器导入导出、跨模组引用、跨配置存档迁移与联机一致性。
   - 作者可在布局编辑器确认分页、科技坐标和连线，再导出代码或内容文件。对两种模式都支持的字段，比较 C# 与内容 JSON 的最终游戏结果和诊断。布局快照、内容文件和 UI 面板各有格式。导出不支持的字段时应明确报告，不能承诺任意代码无损往返。
6. **清晰划清“公共机制”与“模组业务”的边界**
   - DSPCore 负责共享机制、运行时安全、数据一致性和生命周期回调（如巨构分配/生命周期/接收器/多弹药/标签/同步、可复用原版风格控件与窗口输入隔离、安全工厂更新时机）。
   - 具体玩法公式、业务状态管理与专属数据结构留在模组自身（如存档收敛为 `mod.Save.Register(Load, Save)` 与 `mod.GlobalData.Load/Save`，模组自行用 Manager 管状态；不替每个巨构强塞固定业务面板）。
7. **简单入口直接，复杂能力可延展，且玩家不承担无谓代价**
   - 常用场景一步可达，复杂需求在原机制上扩展而不迫使作者绕过底层重写。
   - 游戏官方更新时，公共机制在 DSPCore 一处维护即可惠及下游。
   - 零订阅/未启用某高级能力时，不得引入无谓的启动风险或热路径性能损耗（同时保留在模组卸载后仍必须生效的数据保护，如跨编号存档重映射与降堆叠容量的库存/增产保护）。

---

## 二、历史反模式（明确禁止再犯）

以下五类问题曾在早期演进中导致大面积返工，后续任何设计必须主动避开：

1. **先设计框架内部概念，再给作者包“短入口”**：禁止把 `Registry`、`Descriptor`、内部调度器（如已移除的 `RegisterModule`）直接暴露成作者必须理解的前置概念，或为同一操作叠多套重叠入口。
2. **为了链式而链式，拆散必填数据**：`Create*` 必须一次收齐构成合法游戏对象的全部必填信息（例如配方创建即收齐稳定键、加工类别、秒数、原料、产物），链式调用仅用于真正可选的覆盖项；避免可创建出残缺对象。
3. **用代码结构代替真实游戏领域关系**：新增抽象前先核对戴森球本体的领域归属（例如配方属于一种加工类别，建筑支持一种或多种加工类别，而非把配方 ID 和建筑 ID 塞进类别对象）。
4. **事后逐模块打补丁补身份隔离**：设计任何新注册项时，第一步就明确归属四分法——模组私有（自动带 GUID）、原版公共、跨模组显式目标（`other.mod:key`）、运行时实体实例（绑定工厂与创建/拆除/升级/读档生命周期）。
5. **用“复述自己赋值”的假桩测试替代真实契约**：测试必须验证可观察的游戏契约与真实失败反例（如注册翻译键并走真实本地化初始化验证中英切换），不得只断言自己刚赋过的值；离线测试通过不得冒充真机、性能或混装验证。

---

## 三、改接口前给用户看的半页契约

新增、删除或调整公开 API 前，先把以下四项写成半页契约给用户看。写明现有调用卡在哪一步、改动会让哪些旧调用失效。用户已批准同一份契约时直接沿用，新增的高影响分歧单列。

1. **原版机制核对**：确认游戏自身如何处理该机制，哪些直接交由原版、哪些缓存需失效、哪些确实需要扩展。
2. **最短作者写法**：写出 10–20 行真实作者调用代码，逐项检查是否存在作者原本不必知道的游戏内部细节、重复声明、自身 GUID 或多余适配类。
3. **四类多模组场景与卸载边界**：逐一核对独立新增、同名私有隔离、共用合并、不可兼容冲突，以及模组卸载后旧存档的数据保护。
4. **空闲开销与补丁分级**：区分 Preloader 必需项、启动前必挂项、按需首次注册挂点、以及热路径每帧工作。列清零订阅时保留的工作、必要性与测量方案，单独标注未测成本。

实现时对照 [运行边界](RUNTIME.md) 和 [正反例](ACCEPTANCE.md)，把新增场景的关键签名加入机审，示例用真实 DLL 编译。交付时逐项对照契约，标明漏测、已知限制和旧版本证据。

---

## 四、验收标准（什么叫“足够好”）

DSPCore 的成熟度按五个维度共同判定，缺一不可：

1. **原版等价性与性能基线**
   - 仅安装 DSPCore（无功能模组）时，原版玩法、快捷键、筛选、研究、存档与蓝图契约完全等价，无新增错误。
   - 同档同版本对比 `纯原版` / `BepInEx` / `+DSPCore` / `+功能模组` 的启动耗时、`VFPreload`、逻辑帧均值与 P95/P99、主线程同步等待（重点核查 `1710`/`1810` 等任务阶段屏障）、GC 分配、内存及存取档耗时。
2. **单项能力端到端闭环**
   - 验证真实游戏侧结果而非仅查注册表条目（如自定义加工类别需走通选择器→机器设置→复制粘贴→蓝图建造→生产→读档→计算器查询）。
3. **多模组组合、存档安全与旧库接管**
   - 验证两个未协调模组使用相同局部键、互换加载顺序、插新模组重映射、移除/恢复模组、降堆叠上限、侧车损坏/写盘失败拒错、切档无串味后的数量与身份守恒。
   - 验证真实 `CommonAPI` / `LDBTool` / `DSPModSave` / `BuildBarTool` 与旧模组混装时，双方注册与查询一致、游戏侧仅执行一次、接管失败可回退。
4. **外部 AI 盲测与真实生态验证**
   - 外部独立 AI 仅凭发布包（不含 DSPCore 源码与仓库 `AGENTS.md`）完成六类典型任务：
     1. 避开照抄入门示例的小型内容模组（改外观、原版+自定义双加工类别、借原版科技图标建分页、双语）；
     2. 分馏式功能模组（`BuildingType.Other` 建筑窗口、搜索分页、存档、蓝图复制粘贴与 `ApplyPrebuild`、拆建重建、输入框焦点与热键隔离）；
     3. 双盲双模组组合（两独立 AI 使用相同局部键 `gear`/`production`/`machine`/`settings`，交叉顺序/重排读档/卸载/真冲突）；
     4. 计算器式只读消费者模组（`DataPostLoad`、全量物品/配方/机器/额外生产过程/增产加速/耗电与 `Production.Version` 刷新）；
     5. C# 代码模式与编辑器 JSON 文件模式一致性及错误字段诊断定位；
     6. 联机守恒场景（扣本机 10 铁块改建筑模式，同步给其他玩家与迟加入玩家，主机拒绝不丢物、断线重连、未加载星球）。
   - 记录首次编译率、首次运行通过率、查阅源码/反编译次数、自写 Harmony 次数、**多 AI 同时虚构的合理方法名**、存档/联机错误率、两次实现主路一致性与耗时。
   - 结合真实代表性生态场景（万物分馏、更多巨构、深空来敌、星环、创世之书、`DSPCalculator`）完成实机验证。
5. **版本可维护性与兼容性**
   - 分别守护源码兼容、**已编译 DLL 二进制兼容**、存档兼容、模组私有数据兼容、联机协议兼容与编辑器文件兼容；通过公开 API 差异检查跟踪变更，经真实作者使用收敛后再冻结稳定大版本。
