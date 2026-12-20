# TechAuthoring

本场景用于把已经准备好的 `TechProto` 接入 DSPCore 的作者侧短链路。

## 适用时机

- 科技字段、前置科技、解锁关系和配方引用已经由模组按 DSP 语义准备好。
- 需要把科技注册到 DSPCore 的 ProtoPipeline。
- 科技依赖已经声明的物品或配方时，适合放在 `DataUpdates`。

## 关键参数

- `TechProto`：要注册的科技原型。
- `mod` 来自插件首次绑定，`mod.DataUpdates` 将模组归属传给 `data.RegisterTech`。
- `CoreDataPhase.DataUpdates`：常用于依赖已声明物品或配方的科技。

## 运行时前提

在数据阶段前登记回调。示例在科技 1001 解锁后显示节点和显式前置连线。`Techs.OnUnlocked` 在科技树关闭时也会接收通知。保留 `Register` 的返回值，卸载时调用 `Dispose()` 退订。使用 `SetPreTechsImplicit` 可让前置条件生效且不绘制连线。

Register before the data phases. The node and its incoming arrow appear after tech 1001 unlocks. `Techs.OnUnlocked` also runs with the tree closed. Keep the handle returned by `Register` and call `Dispose()` on unload. Use `SetPreTechsImplicit` for prerequisites without arrows.

## 常见误用

- 不要把 Techs 当成自动构造器；它不填充 `TechProto` 的业务字段。
- 不要在 Techs 中修改其他模组科技；跨模组读取和修改应放在 `DataUpdates` 或 `DataFinalFixes` 的 `ProtoPhaseContext.Access`。

代码示例见 `TechAuthoringExample.cs`。
