# 科技注册

已有 `TechProto` 时，先用对象扩展配置，再用 `data.RegisterTech` 注册。创建新科技请用 [CreateTech 构建器](../Builders/README.md)。

## 这个模块带来什么便利

- 使用 `data.RegisterTech("key", proto)` 分配稳定编号，或用 `data.RegisterTech(proto)` 保留预设编号。两者都返回原对象。
- 常见科技字段有链式入口：`SetIconTag(...)`、`SetHidden(...)`、`SetPreTechsImplicit(...)`、`AddPreTechsImplicit(...)`、`GrantItems(...)` 和 `SetPropertyOverrideItems(...)`。

## 功能：对象链式注册

准备好新科技的名称键、图标、位置和研究消耗，在 `mod.CreateProtos` 登记。稳定键与文本图标标签分开填写，标签限 1–6 位 ASCII 字母或数字，匹配时忽略大小写。示例奖励一个铁块（1101）。每个物品编号都要配一个数量。

```csharp
mod.CreateProtos(data =>
{
    techProto.PreTechs = new[] { 1001 };
    data.RegisterTech("example.tech", techProto
        .SetIconTag("extech")
        .SetPage(TechPage.Technology)
        .VisibleWhen(history => history.TechUnlocked(1001))
        .GrantItems(new[] { 1101 }, new[] { 1 })
        .SetPropertyOverrideItems(new[] { 6001 }, new[] { 200 }));
});
```

`SetHidden(...)` 写入原版 `TechProto.IsHiddenTech`。`SetPreTechsImplicit(...)` 会替换隐式前置科技数组，`AddPreTechsImplicit(...)` 会追加。`GrantItems(...)` 写入 `AddItems` / `AddItemCounts`，`SetPropertyOverrideItems(...)` 写入 `PropertyOverrideItems` / `PropertyItemCounts`。`data.RegisterTech(...)` 只把当前科技登记到 DSPCore 的 ProtoPipeline，其他未覆盖字段仍可由作者直接设置。

## 科技树页面与连线

`SetPage(TechPage.Technology)` 选择科技页（0），`SetPage(TechPage.Upgrade)` 选择升级页（1）。请在数据阶段设置，最后一次设置生效。页面跟随原型，换号后科技树、信号选择器和升级引导都会使用新编号查询。原版、LDBTool 和直接注册的原型未指定页面时，编号达到 2000 就进入升级页。

科技数据库尚未建立或暂时为空时设置页面不会抛异常，页码先按对象记录，数据库就绪并重建后再投射到编号表。

`ModifyProtos` 或 `FinalizeProtos` 可以直接修改已有科技的 `PreTechs`。数据阶段结束后，DSPCore 按最终前置关系刷新父子节点的连线，移除过期连线，并沿显式和隐式前置重新计算累计解锁消耗。隐式前置不画线。刷新已有节点的依赖时会保留自定义图标。

## 动态显隐

`VisibleWhen(history => history.TechUnlocked(1001))` 会在科技树检查节点时读取当前存档。返回 `true` 时打开节点，返回 `false` 时关闭节点。该条件替换原版显隐判断，研究资格、发布状态和解锁进度仍由游戏管理。重复设置时使用最后一个条件。条件抛出异常时，DSPCore 记录错误并恢复该节点的原版判断。

同一条件也控制各显式前置科技指向该节点的箭头和布局。分支全部隐藏时收起公共连线，仍有其他可见分支时保留。隐式前置不画线，研究条件保持原样。每帧可能多次调用条件，请避免副作用。

当前页每帧都会检查显隐，请在回调里只做轻量查询，避免分配对象。所有模组都未设置条件时，DSPCore 跳过显隐补丁。

## 前置条件覆盖与节点 UI 装饰

`tech.WithoutPrerequisite()` 关闭额外的节点条件，包括 2701–2706 的原版产量门槛。它和 `PrerequisiteWhen` 以后一次调用为准，两者都隐藏原产量面板，保留前置科技关系。

`mod.OnTechNodeUpdate((node, step) => ...)` 在完整信息、布局和连线更新后分别收到 `Info`、`Layout`、`Connections`。`mod.OnTechUnlocked((id, level, direct) => ...)` 跟随游戏历史的解锁通知，无需打开科技树。回调按登记顺序执行，单个回调抛错后继续通知，执行期间新加的回调从下次开始生效。

- `tech.PrerequisiteWhen(history => ...)`：返回 `false` 时，科技节点的研究和元数据购买按钮按前置条件未满足处理。自定义科技沿用原版布局，不显示原版专属的元数据产量面板。该条件只作用于节点 UI。
- `tech.OnNodeRefresh(node => ...)` 与 `mod.OnTechNodeRefresh(node => ...)`：在 `UITechNode.UpdateInfoDynamic`、切换科技页和解锁科技后回调，方便模组装饰图标/文本/颜色而无需手写 Harmony 补丁（同样懒安装）。

`mod.OnTechNodeRefresh`、`mod.OnTechNodeUpdate` 和 `mod.OnTechUnlocked` 都返回 `IDisposable`。请保存句柄并在卸载时调用 `Dispose()`。同一回调登记两次时，每个句柄只移除对应的一次。通知按开始时的快照执行，增删从下次通知生效。单个科技的 `tech.OnNodeRefresh` 也返回可释放句柄。

## 自定义科技解锁效果

可以只提供回调、只提供文本，或一次传入两者。`mod.RegisterTechUnlockEffect(effectKey, callback, text)` 为不小于 100 的自定义效果键登记 `GameHistoryData.UnlockTechFunction` 之后的回调，参数为游戏历史、`UnlockValues` 数值和科技等级。`mod.RegisterTechUnlockEffect(effectKey, text: text)` 为同一效果键登记科技面板文本：`TechProto.UnlockFunctionText` 执行后保留原版文本在前，自定义行按 `UnlockFunctions` 顺序追加到末尾，原版文本为空时直接作为结果。

效果键被另一个模组占用时保留先注册者，后注册调用返回 `false` 并记录 `tech.unlockEffect.conflict` 诊断；同一模组重复注册会覆盖自己的回调或文本。回调或文本提供器抛出异常时记录错误，本次解锁或该行文本被跳过。没有任何模组注册时，这两处补丁不会安装，回调与文本提供器只在对应入口调用，不在每帧路径上。

## 这个模块不负责什么

- 不自动创建 `TechProto`，科技字段仍由作者准备。
- 不负责物品、配方、教程或 UI 页面；对应能力分别在 Items、Recipes、Tutorials 和 UI。
- 不负责调整其他模组已注册科技；跨模组查询和修改放在 ModifyProtos / FinalizeProtos 的 `ProtoPhaseContext`。

## 示例

- `Examples/TechAuthoring.md`
- `Examples/TechAuthoringExample.cs`
- `Examples/TechUnlockEffect.md`
- `Examples/TechUnlockEffectExample.cs`
