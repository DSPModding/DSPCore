# 科技注册

已有 `TechProto` 时，可以用对象扩展方法指定页面、控制节点显隐并注册科技。要从稳定键创建科技，请用 [CreateTech 构建器](../Builders/README.md)。

## 这个模块带来什么便利

- 已经拿到 `TechProto` 时，可以直接调用对象扩展方法注册，避免回到大的 ProtoRegistration 聚合入口。
- 常见科技字段有链式入口：`SetIconTag(...)`、`SetHidden(...)`、`SetPreTechsImplicit(...)`、`AddPreTechsImplicit(...)`、`GrantItems(...)` 和 `SetPropertyOverrideItems(...)`。
- `Techs.Register(TechProto, ...)` 会注册科技并返回同一个对象，适合和其他作者侧配置代码串起来。
- `Techs.Register(object, ...)` 仍保留为低层入口，用于兼容旧代码或批量注册。

## 功能：对象链式注册

```csharp
techProto
    .SetIconTag("example-tech")
    .SetPage(TechPage.Technology)
    .VisibleWhen(history => history.TechUnlocked(1001))
    .SetPreTechsImplicit(1001)
    .GrantItems(new[] { 9554 }, new[] { 1 })
    .SetPropertyOverrideItems(new[] { 6001 }, new[] { 200 })
    .RegisterTech(
        ownerModGuid: "com.example.my-mod",
        phase: CoreDataPhase.DataUpdates,
        purpose: "Unlock example machine");
```

`SetHidden(...)` 写入原版 `TechProto.IsHiddenTech`。`SetPreTechsImplicit(...)` 会替换隐式前置科技数组，`AddPreTechsImplicit(...)` 会追加。`GrantItems(...)` 写入 `AddItems` / `AddItemCounts`，`SetPropertyOverrideItems(...)` 写入 `PropertyOverrideItems` / `PropertyItemCounts`。`RegisterTech(...)` 只把当前科技登记到 DSPCore 的 ProtoPipeline，其他未覆盖字段仍可由作者直接设置。

## 科技树页面与连线

`SetPage(TechPage.Technology)` 选择科技页（0），`SetPage(TechPage.Upgrade)` 选择升级页（1）。请在数据阶段设置，最后一次设置生效。页面跟随原型，换号后科技树、信号选择器和升级引导都会使用新编号查询。原版、LDBTool 和直接注册的原型未指定页面时，编号达到 2000 就进入升级页。

科技数据库尚未建立或暂时为空时设置页面不会抛异常，页码先按对象记录，数据库就绪并重建后再投射到编号表。

`DataUpdates` 或 `DataFinalFixes` 可以直接修改已有科技的 `PreTechs`。数据阶段结束后，DSPCore 按最终前置关系刷新父子节点的连线，移除过期连线，并沿显式和隐式前置重新计算累计解锁消耗。隐式前置不画线。刷新已有节点的依赖时会保留自定义图标。

## 动态显隐

`VisibleWhen(history => history.TechUnlocked(1001))` 会在科技树检查节点时读取当前存档。返回 `true` 时打开节点，返回 `false` 时关闭节点。该条件替换原版显隐判断，研究资格、发布状态和解锁进度仍由游戏管理。重复设置时使用最后一个条件。条件抛出异常时，DSPCore 记录错误并恢复该节点的原版判断。

当前页每帧都会检查显隐，请在回调里只做轻量查询，避免分配对象。所有模组都未设置条件时，DSPCore 跳过显隐补丁。

## 前置条件覆盖与节点 UI 装饰

`tech.WithoutPrerequisite()` 关闭额外的节点条件，包括 2701–2706 的原版产量门槛。它和 `PrerequisiteWhen` 以后一次调用为准，两者都隐藏原产量面板，保留前置科技关系。

`Techs.OnNodeUpdate((node, step) => ...)` 在完整信息、布局和连线更新后分别收到 `Info`、`Layout`、`Connections`。`Techs.OnUnlocked((id, level, direct) => ...)` 跟随游戏历史的解锁通知，无需打开科技树。回调按登记顺序执行，单个回调抛错后继续通知，执行期间新加的回调从下次开始生效。

- `tech.PrerequisiteWhen(history => ...)`：返回 `false` 时，科技节点的研究和元数据购买按钮按前置条件未满足处理。自定义科技沿用原版布局，不显示原版专属的元数据产量面板。该条件只作用于节点 UI。
- `tech.OnNodeRefresh(node => ...)` 与 `Techs.OnNodeRefresh(node => ...)`：在 `UITechNode.UpdateInfoDynamic`、切换科技页和解锁科技后回调，方便模组装饰图标/文本/颜色而无需手写 Harmony 补丁（同样懒安装）。

## 自定义科技解锁效果

`Techs.OnUnlockEffect(effectKey, ownerModGuid, callback)` 为不小于 100 的自定义效果键登记 `GameHistoryData.UnlockTechFunction` 之后的回调，参数为游戏历史、`UnlockValues` 数值和科技等级。`Techs.SetUnlockEffectText(effectKey, ownerModGuid, text)` 为同一效果键登记科技面板文本：`TechProto.UnlockFunctionText` 执行后保留原版文本在前，自定义行按 `UnlockFunctions` 顺序追加到末尾，原版文本为空时直接作为结果。

效果键被另一个模组占用时保留先注册者，后注册调用返回 `false` 并记录 `tech.unlockEffect.conflict` 诊断；同一模组重复注册会覆盖自己的回调或文本。回调或文本提供器抛出异常时记录错误，本次解锁或该行文本被跳过。没有任何模组注册时，这两处补丁不会安装，回调与文本提供器只在对应入口调用，不在每帧路径上。

## 功能：低层注册

```csharp
Techs.Register(techProto, "com.example.my-mod", CoreDataPhase.DataUpdates, "Unlock example machine");
```

需要在数据阶段回调里和其他 Proto 一起声明时，也可以继续使用 `ProtoPhaseContext.RegisterTech(...)`。

## 这个模块不负责什么

- 不自动创建 `TechProto`，科技字段仍由作者准备。
- 不负责物品、配方、教程或 UI 页面；对应能力分别在 Items、Recipes、Tutorials 和 UI。
- 不负责调整其他模组已注册科技；跨模组查询和修改放在 DataUpdates / DataFinalFixes 的 `ProtoPhaseContext.Access`。

## 示例

- `Examples/TechAuthoring.md`
- `Examples/TechAuthoringExample.cs`
- `Examples/TechUnlockEffect.md`
- `Examples/TechUnlockEffectExample.cs`
