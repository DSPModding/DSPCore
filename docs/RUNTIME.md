# 2 · 运行顺序与模组兼容

[作者调用](DESIGN.md) · **复审时沿一个对象从登记追到释放，尤其检查未启用和卸载之后** · [正反例与证据](ACCEPTANCE.md)

## 以一条新配方为例

| 时机 | 谁处理什么 | 复审时追问 |
| --- | --- | --- |
| 游戏程序集载入前 | [Preloader](../DSPCore.Preloader/Preloader.cs) 检查字段与枚举冲突，避让已启用的 CommonAPI 注入 | 是否把每座建筑都要付出的开销塞进了 `EntityData`？组件应按星球按需分配。 |
| 插件启动 | [Awake](../DSPCore/Systems/Foundation/Lifecycle/DSPCorePlugin.cs) 安装公共挂点，作者绑定后登记资源和回调。`Start` 重查旧库、条件补丁和 Nebula | 未装 Nebula 时主库能否独立启动？重复激活会不会多装一次？ |
| `VFPreload.InvokeOnLoadWorkEnded` 前置 | [Data](../DSPCore/Systems/Content/ProtoPipeline/ProtoRegistrationRuntime.cs) 新增内容，统一解析引用并做首轮初始化，接着 `DataUpdates` 修改已有对象 | 一个原料键写错时，整条配方应被拒绝，邻近合法内容仍可用。启动期即时登记与本阶段新增都要查。 |
| 同一方法后置 | `DataFinalFixes` 调整已有内容。完成最终缓存刷新、建造栏、堆叠、增产与声明检查后进入只读 `DataPostLoad` | 计算器能否查到新配方和原版首产物的对应关系？保留的构建器不能再写。直接拿到的游戏对象依旧可变，框架守卫只覆盖自己的入口。 |
| 建造、升级、拆除 | [组件](../DSPCore/Authoring/Simulation/Components/README.md) 按实例挂载，升级时重新匹配。蓝图新建需显式提供 `ApplyPrebuild` | 拆除后复用实体编号，新建筑不得继承旧实例。物品稳定键只能标识建筑种类。 |
| 切档、卸载、退出 | [读档](../DSPCore/Authoring/Simulation/Saves/README.md) 校验内嵌编号快照，缺尾块才回退侧车。模组重置本档状态，按需读历史块。插件销毁时撤销自身补丁、释放图标、恢复音乐 | 即便卸掉堆叠模组，原物品数量和增产点仍须保留。健康尾块也不能掩盖损坏的模组数据。 |

## 哪些代价在没有订阅时仍然存在？

- [工厂更新](../DSPCore/Systems/Simulation/PlanetLifecycle/PlanetLifecycleRuntime.cs) 在多线程任务表中加入 `1710`、`1810`。主线程在 `1400` 分派生产前回调，在 `1700` 生产汇合后、`1751` 运输前分派更新，在 `1800` 研究站输出汇合后、`2000` 分拣前分派后置。工作线程在新增阶段末尾等待。零订阅可跳过遍历，两个同步点仍在，等待耗时待实测。单线程沿用原工厂路径，电力回调可并发，不能操作 Unity 界面。
- 插件每帧调用音乐、本地化、按键、分页、选择器、联机和更新事件入口。检查提前返回之前的分配、扫描与锁等待。首次登记才安装的补丁也要检查最后一个订阅释放后的行为。
- [巨构预设](../DSPCore/Authoring/Simulation/MegaStructures/README.md) 在主机或单机分配时执行。抛错会拒绝切换，已写入的几何由作者清理。入房不重建球壳，分配键同步后仍须核对 Nebula 的实际几何和施工进度。
- [联机选型](../DSPCore/Authoring/Multiplayer/README.md) 中，玩家请求由主机命令校验，获准的变化再同步。迟加入要有快照，按星球加载的数据另走星球请求。远端库存是快照，扣物只操作本机。请求拒绝、断线或回执丢失时须核对谁持有余量，禁止把已排队的余量再退一次。

## 两个模组同时工作

| 场景 | 交换加载顺序后检查 |
| --- | --- |
| 各自新增 | 实际编号可变，存档、蓝图和编辑器引用仍指向同一个稳定身份。 |
| 私有同名 | 两个 `casting` 可共存。按限定键查找失败，不能退回另一方同名对象。 |
| 共享机制 | 同类建造栏 5+2 可共行，8+8 各占一行，12 拆成 10+2。解锁时不挪位，玩家覆盖优先。 |
| 排他冲突 | 核实同一原版目标的互斥修改，或双方都声明整体重制。报告双方及对象，阻止新建、继续、读档和可玩演示。主菜单背景演示保留。 |

[旧库路由表](../DSPCore/Compatibility/Takeover/README.md) 按能力给出回落条件。CommonAPI 分页保留既有编号，确认新按钮后才隐藏旧按钮。LDBTool 的前后队列分阶段执行，插入后查回同一对象才抑制重复工作。BuildBarTool 按分类处理上排，冲突时整类回落。DSPModSave 仅在同实例、同处理方法、同键和阶段等条件成立时去重，普通旧模组继续写 `.moddsv`。诊断 `Partial` 意味着已有成功和回落两种调用，不能据此宣布整库接管成功。

<details>
<summary>展开核对启动安装、首次登记与独立安装调用</summary>

插件启动时直接安装配方槽、矩阵、巨构等补丁。战斗、内容展示及三类科技回调等待首次登记。以下取自插件源码，按调用位置排列。`Install` 表示进入专用安装逻辑，旧库在 Awake 和 Start 各检查一次。实际安装结果需看游戏日志。

<!-- hooks -->
```text
Awake -> ProtoRegistrationRuntimePatches
Awake -> PowerNodeCapacityPatches
Awake -> RecipeProjectionPatches
Awake -> MatrixRuntimePatches
Awake -> UILabWindowMatrixPatches
Awake -> NewGamePatches
Awake -> MultiProductRuntimePatches
Awake -> RecipeSlotRuntimePatches
Awake -> TechPagePatches
CombatHooks.OnFirstRegistration -> CombatPatches
ContentPresentationRuntime.OnFirstRegistration -> ContentPresentationPatches
TechPageRuntime.OnFirstPredicate -> TechVisibilityPatch
TechPageRuntime.OnFirstPrerequisiteOverride -> TechPrerequisitePatch
TechPageRuntime.OnFirstNodeRefresh -> TechNodeRefreshPatch
Awake -> VeinRuntimePatches
Awake -> VirtualIconRuntimePatches
Awake -> IconSetAtlasPatches
Awake -> CargoIconColors
Awake -> ModelCapacityPatches
Awake -> StackRuntimePatches.Install
Awake -> LogisticsRuntimePatches
Awake -> MegaAmmoPatches
Awake -> MegaEnergyPatches
Awake -> MegaStructureUi
Awake -> ReceiverPatches
Awake -> VirtualStatsPatches
Awake -> VirtualStatsPatches.Production
Awake -> VirtualStatsView
Awake -> VirtualStatsView.Projection
Awake -> BuildBarRuntimePatches
Awake -> SaveRuntimePatches
Awake -> ImportIdTranspiler.Install
Awake -> AchievementRuntimePatches
Awake -> ErrorRuntimePatches
Awake -> ConflictAlertRuntime
Awake -> LocalizationRuntimePatches
Awake -> ProfilerRuntimePatches
Awake -> TabRuntimePatches
Awake -> PickerRuntimePatches
Awake -> PickerSurfaceUpgrade
Awake -> RecipeTypeRuntimePatches
Awake -> UiWindowRuntimePatches
Awake -> OptionPageRuntimePatches
Awake -> KeyBindRuntimePatches
Awake -> EntityLifecycleRuntimePatches
Awake -> PlanetLifecycleRuntimePatches
Awake -> BuildingParameterRuntimePatches
Awake -> BlueprintIdentityPatches
Awake -> GalaxyLifecycleRuntimePatches
Awake -> LegacyTakeoverPatches.Install
Start -> LegacyTakeoverPatches.Install
```
<!-- /hooks -->

</details>

<details>
<summary>展开核对各类型中带 HarmonyTranspiler 特性的编译方法数</summary>

按主 DLL 中声明特性的方法计数。手工传给 Harmony 的无特性方法不在表内。一个方法可以改写多个目标或站点，实际命中位置见 IL 检查。

<!-- transpilers -->
```text
BuildBarRuntimePatches 1
IconSetAtlasPatches 1
KeyBindRuntimePatches 7
LocalizationRuntimePatches 1
LogisticsRuntimePatches 1
MatrixRuntimePatches 9
MegaAmmoPatches 2
MegaEnergyPatches 3
ModelCapacityPatches 4
PickerRuntimePatches 4
PickerSurfaceUpgrade 12
PlanetLifecycleRuntimePatches 1
ProfilerRuntimePatches 1
ReceiverPatches 2
RecipeProjectionPatches 2
RecipeSlotRuntimePatches 7
RecipeTypeRuntimePatches 5
SaveRuntimePatches 2
TechPagePatches 7
TechPrerequisitePatch 2
TechVisibilityPatch 1
UILabWindowMatrixPatches 1
VeinRuntimePatches 5
VirtualStatsPatches 1
VirtualStatsView 3
```
<!-- /transpilers -->

</details>
