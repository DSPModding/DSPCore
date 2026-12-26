# DSPCore 公开接口总览

全库按能力分组，只列作者实际写法与关键设计取舍；带 `⚠` 项为当前可重点挑刺点。相关文档：[生命周期与兼容](RUNTIME.md) · [正反测试与缺口](ACCEPTANCE.md)

## 1. 绑定、策略与资源

```csharp
// 插件入口只绑定一次，后续自动带本模组 GUID（零手填自身 GUID）
var mod = DspCore.Bind(this)
    .SetDisplayName("mod.demo.title")                               // 设置页/开局页显示名
    .AsVanillaOverhaul()                                            // 整体重制（与其它整体重制自动互斥）
    .Exclusive(ExclusiveDomain.TechTreeOverhaul, "重写科技树")       // 附加排他域；已适配伙伴用 .CompatibleWith(...)
    .SetCompetitiveUploadBlocked()                                  // 仅禁排行榜，保留本地与 Steam 成就
    .SetVanillaAchievementsEnabled(false, "修改平衡")                // 需禁原版成就时显式声明
    .UseResourceAssembly("MyMod.Resource.dll");                     // 独立资源 DLL（主 DLL 只放代码）

// 图标、AB 包、翻译、音频
mod.Resources.MountIconDirectory("icons", "Assets/MyMod/");         // 或 MountResourceAssembly / MountAssetBundle
mod.Localization.SetDefaultLanguage("zh-CN").Load("MyMod.Locale");  // 8 国 JSON；单条用 SetText；取文本用 "key".Translate(arg)
var bgm = mod.Resources.AudioBank("MyMod.audio.ab", ["boss"]);      // bgm.Play("boss") / bgm.RestoreVanilla()
```

## 2. 物品、建筑、配方、科技与内容文件

```csharp
// 4 阶段：Data(新建) → DataUpdates(改已有) → DataFinalFixes(终修) → DataPostLoad(只读)
// 同阶段排序：mod.DataUpdates(fn, o => o.After("other.mod").Priority(10))
mod.Data(data =>
{
    var tab = TabSlot.Vanilla(1);                                   // 自定义分页：mod.RegisterTab("parts", "tab.parts", iconPath)
    var plate = data.CreateItem("plate", EItemType.Component, 100,
        "Assets/MyMod/plate", "plate", tab.GridIndex(8, 1));        // 稳定键默认作 Name 键；内部隐藏物品用 CreateHiddenItem
    var machine = data.CloneBuilding("asm", Vanilla.Item.制造台MkI)  // 一次克隆物品+模型；新预制体用 CreateBuilding
        .StackSize(50).IconTag("pasm").Grid(tab, 8, 2).BuildBar(4); // BuildBar 按模组 10 槽分组自动排位

    // 加工类别：配方 1 对 1 归属类别，机器 1 对多声明支持类别
    var casting = mod.RegisterRecipeType("casting");
    machine.AssemblerRecipeType(ERecipeType.Assemble, casting);     // 首次替换继承集，后续追加去重
    var r = data.CreateRecipe("plate", casting, 2,                  // 必填一次收齐：键/类别/秒/原料/产物；图标默认交原版继承首产物
        [new(Vanilla.Item.铁块, 2)], [new(plate)]);                 // 默认可手搓/增产；关闭用 .Handcraft(false) / .Productive(false)

    // 科技研究成本支持「秒 + 总矩阵数」（60 哈希/秒，3600 点/件，除不尽报错）或 ResearchCost.Hash(...)
    data.CreateTech("tech", ResearchCost.Seconds(300, new(Vanilla.Item.电磁矩阵, 200)))
        .Page(TechPage.Technology).Position(45, -12).PreTech(Vanilla.Tech.电磁学)
        .UnlockRecipe(r.Id);                                        // 解锁只在科技侧声明一次
});

// 替代纯代码：导入编辑器导出的声明式 JSON（与代码共用校验，未知字段直接拒）
mod.ImportContentFile("content.json");                              // 或 ImportEmbeddedContent / ImportContent
```

## 3. 模型、矩阵、矿脉、星球与跨模组查询

```csharp
// 独立模型、矩阵、矿脉与星球主题
var model = data.CloneModel("tower", 65).OverridePrefabMaterials(...); // 或 RecolorModel / ImportModel
mod.RegisterMatrix(matrixItemId, color);                            // 扩展研究矩阵；Matrices.SetResearchSpeedMultiplier(modelIdx, mul)
mod.CreateVein("quartz", oreId, VeinCategory.Normal, color).Register(); // 编号由底层自动分配；原版矿改色用 SetVeinColor
mod.ModifyPlanetTheme(themeId, t => t.SetRareVein(veinId, 0.2f, 1, 2, 1f)); // 全部主题用 ModifyAllPlanetThemes

// 阶段外/跨模组只读查询（外部目标写 "other.mod:key"）
ProtoIds.TryGetItemId("other.mod:plate", out int itemId);           // 同理 TryGetRecipeId / TryGetTechId / TryGetVeinId / TryGetStableKey
GameEnums.CanMachineUseRecipe(machineItemId, recipeId);             // 查真实类别匹配（不能比对标记值 20）
GameEnums.TryGetRecipeType(recipeId, out var rType);                // 机器支持列表：TryGetAssemblerRecipeTypes(machineItemId, out types)
```

## 4. 设置、快捷键、开局、建造栏、选择器与 UI

```csharp
// 设置页（只对玩家项调 .ShowInSettings()，其余只写 .cfg）
var sec = mod.OptionsSection("General").ShowInSettings();
var mul = sec.BindIntRange("Mul", 4, (1, 10), "倍率");              // 另有 BindBool / FloatRange / Enum / Choice / String / BindExisting / AddButton
Options.OpenWindow();                                               // 打开原版设置并切到 DSPCore 页；另有 Options.ExportText/ImportText

// 快捷键、开局选项、建造栏、选择器
mod.BindKey("open", "key.open", "Ctrl+K", OpenPanel);
var hard = mod.NewGameOptions.Toggle("hard", "opt.hard", false);    // 另有 Choice / IntRange / FloatRange；mod.OnNewGame(...)
mod.BindBuildBar(new BuildBarSlot(3, 1, 11), itemId);               // 指定坐标；自动排位用 builder.BuildBar(cat) / RegisterBuildBarItem
mod.PickItem().Filter(p => p.StackSize > 1).OnSelected(Use).Open(); // 同理 PickRecipe() / PickSignal()

// 通用窗口、建筑检查窗、悬浮球、控件与布局
var win = mod.CreateWindow<MyWin>("demo", "win.title");             // 自动托管 Esc/暂停/焦点/语言刷新；弹窗用 UiDialogs.Confirm/Input/Message
mod.BindBuildingWindow<MyInsp>(buildingKey, (w, f, id) => ...);     // 选中指定建筑时自动挂载/重开窗口
mod.AddHudEntry("entry", "hud.title", OpenPanel);                   // 共享模组悬浮球入口（返回 IDisposable）
// 控件与声明式布局：Ui.InputField / ComboBox / Slider / CheckBox / CardBrowser / PagedList + GridDsl.Grid(...) + window.ApplyLayout(json)
```

## 5. 实体组件、蓝图、模拟周期与数值修饰

```csharp
// 实体组件（按星球稀疏表挂载，绝不往 EntityData 塞字段）与蓝图
mod.RegisterComponentForItem<TowerComp>("tower", "asm");            // 升级自动重匹配，拆除即清；查询 factory.TryGetComponent<TowerComp>(id, out c)
mod.RegisterBlueprint("tower", CopyParams, PasteParams,             // 整数负载；自动追加带标记的蓝图尾块，不影响原版蓝图
    o => o.ApplyPrebuild = OnPrebuildLanded);                       // 预建筑落地时显式应用参数

// 模拟阶段与全局生命周期（均返回 IDisposable）
mod.OnBeforeFactoryTick((f, tick) => ...);                          // 主线程 1400
mod.OnFactoryTick((f, tick) => ...);                                // 主线程独占 1710（生产汇合后）
mod.OnAfterLabOutput((f, tick) => ...);                             // 主线程独占 1810（研究站输出后）
mod.OnPowerTick((f, tick) => ...);                                  // ⚠ 随原版多线程并发执行，不可碰 Unity UI
mod.OnStarTick((star, tick) => ...); mod.OnGalaxyTick((g, t) => ...);
Lifecycle.OnBeforeSave(name => ...); Lifecycle.OnAfterLoad(() => ...); // 另有 OnNewGame / OnLoadFinished / OnUpdate / OnDestroyed

// 堆叠、增产、物流、战斗、统计、巨构、生产计算
mod.RegisterStackModifier("bag", StackScope.PlayerPackage, (2.0, 0));   // 分容器修饰；卸载后仍保护超量物品与增产点
mod.RegisterProliferatorModifier("pro", (ProliferatorTarget.Speed, 4), (0.25, 0)); // 保持原版 1/40 步长
mod.RegisterLogisticsShipModifier("ship", ...);                     // 另有 RegisterLogisticsTripEnergyModifier / RegisterCombatHooks
mod.RegisterVirtualStatSource("ring", starIdx, "stat.ring", ...);   // 虚拟工厂/物流统计；性能采样用 RegisterProfilerEntry
mod.CreateMegaStructure("cannon", "mega.cannon")...Register();      // 公共巨构注册；分配用 MegaStructures.AssignMegaStructure；弹药用 RegisterSilo/EjectorAmmoOverride
Production.GetProcesses();                                          // 生产计算统一消费（原版+自定义）；扩展用 RegisterProductionProcess / Provider
```

## 6. 存档、联机、跨模组互操作与补丁

```csharp
// 存档：本局随游戏保存，跨档由作者显式读写（按模组独立文件）
mod.Save.Register(Load, Save);                                      // Load(BinaryReader? r)：新档或缺块传 null，损坏抛异常绝不当缺块
mod.Save.OnProtoIdsRemapped(map => ...);                            // 私有存档中的旧原型 ID 转换一次
mod.GlobalData.Load(LoadGlobal); mod.GlobalData.Save(SaveGlobal);   // BepInEx/config/DSPCore/GlobalData/<guid>.dspcore

// 联机（主库零 Nebula 硬引用；离线自动返回 false / 降级）
mod.RegisterModSync("1.0", o => o.ImportWhenWorldReady = Import);   // 入房全量同步；星球按需同步用 RegisterPlanetData
var ch = mod.RegisterAutoSync("state", Write, Read);                // 脏标记节流快照；单值同步用 RegisterSyncedValue
var cmd = mod.RegisterHostCommand<int>("set-mode", OnHost, ch);     // 客机请求→主机校验→标脏广播；低层包用 RegisterPacket / RegisterHostRelay / RegisterStateChange
mod.TakeLocalItem(itemId, 10);                                      // 扣物只扣本机；主机发物用 RequestGivePlayerItem（满包进重连余量队列）

// 条件补丁、跨模组协议与诊断
mod.Patch("compat", Apply, o => o.RequirePlugin("other.mod"));      // 条件满足自动打补丁
mod.PublishService(svc); Interop.TryGetService<ISvc>(out var s);    // 另有 RegisterCommand / TryInvoke / Publish / Subscribe
mod.Warn("code", "msg"); mod.ReportException(ex); Errors.BuildDiagnosticText();
```

## 7. 关键设计取舍与待你拍板的现存疑点

| 位置 | 现状 / 疑点 | 可供拍板的方向 |
| --- | --- | --- |
| `ProtoPhaseContext` | `Data` / `DataUpdates` / `DataFinalFixes` / `DataPostLoad` 共用同一类型，靠运行时拦错，**编译期允许在 `DataUpdates` 调 `CreateRecipe`** | 是否拆出只读/更新阶段上下文，让错调用在补全里直接消失 |
| 联机 8 个入口 | 同时暴露 `RegisterModSync` / `AutoSync` / `SyncedValue` / `HostCommand` / `StateChange` / `HostRelay` / `Packet` / `PlanetData` | 选型负担偏重，是否收拢推荐主路或降级低层入口可见度 |
| `GameEnums` 查询 | `CanAssemblerUseRecipe(entityId, recipeId)` 缺 `PlanetFactory` 参数，与 `CanMachineUseRecipe(machineItemId, recipeId)` 易混 | 是否补 `PlanetFactory` 重载或收敛为按物品 ID / 实体显式传工厂 |
| `ModExtensions` 扁平度 | 顶层类型压到了 154 个，但 `mod.` 下仍挂了 **103 个扩展方法** | `mod.Save`/`mod.Resources`/`mod.Localization` 子上下文清晰，其余是否需要按领域再分组 |
| `MegaStructureDescriptor` | 公共巨构与接收器/多弹药收口在底层，但 `.BuildPreset(...)` 抛错不自动清已写入的半成品几何 | 是否补事务/清理兜底，或维持由预设回调自清 |
