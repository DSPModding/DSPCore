# TechAuthoring

本场景用于把已经准备好的 `TechProto` 接入 DSPCore 的作者侧短链路。

## 适用时机

- 科技字段、前置科技、解锁关系和配方引用已经由模组按 DSP 语义准备好。
- 需要把科技注册到 DSPCore 的 ProtoPipeline。
- 新科技在 `mod.CreateProtos` 中登记一次。已有科技的兼容修改放在 `ModifyProtos` 或 `FinalizeProtos`。

## 关键参数

- `TechProto`：要注册的科技原型。
- `mod` 来自插件首次绑定，`mod.CreateProtos` 将模组归属传给 `data.RegisterTech`。
- `example.tech` 是稳定键。`extech` 是单独的文本标签，只允许 1–6 位 ASCII 字母或数字，忽略大小写。示例奖励一个铁块（1101）。

## 运行时前提

在数据阶段前登记回调。示例在科技 1001 解锁后显示节点和显式前置连线。`mod.OnTechUnlocked` 在科技树关闭时也会接收通知。保留 `Register` 的返回值，卸载时调用 `Dispose()` 退订。使用 `SetPreTechsImplicit` 可让前置条件生效且不绘制连线。

Pass a prepared new tech with a name, icon, position and research cost. Register it once in `mod.CreateProtos` under `example.tech`. The separate `extech` text tag uses six ASCII letters. The reward is one iron ingot (1101). The node and its incoming arrow appear after tech 1001 unlocks. `mod.OnTechUnlocked` also runs with the tree closed. Keep the handle returned by `Register` and call `Dispose()` on unload. Use `SetPreTechsImplicit` for prerequisites without arrows.

## 常见误用

- 不要把 Techs 当成自动构造器；它不填充 `TechProto` 的业务字段。
- 不要在 Techs 中修改其他模组科技；跨模组读取和修改应放在 `ModifyProtos` 或 `FinalizeProtos` 的 `ProtoPhaseContext`。

代码示例见 `TechAuthoringExample.cs`。
