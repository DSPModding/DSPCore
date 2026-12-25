# ItemAuthoringChain

本场景用于把已经准备好的 `ItemProto` 接入 DSPCore 的作者侧短链路。

## 适用时机

- 物品字段已经由模组按 DSP 语义准备好。
- 需要给物品设置分页位置、绑定图标并注册到 ProtoPipeline。
- 同一个模组资源根会被多个图标复用。

## 关键参数

- `ItemProto`：要注册的物品原型。
- `TabSlot` / `tab`、`row`、`index`：用于生成原版 `GridIndex`。
- `mod` 来自 `DspCore.Bind(this)`。用 `mod.Resources` 复用资源根，在 `mod.Data` 回调里登记新物品。

## 运行时前提

准备好新建筑物品的 `Name`、`Type`、`StackSize` 和有效模型。在资源根放置 `icons/example-machine.png`，挂载目录后写入 `IconPath`。`exmach` 是文本图标标签，限 1–6 位 ASCII 字母或数字。示例让建筑直接解锁，并在建造栏第 4 类自动排位。

Supply a new building item with a name key, type, positive stack size and valid model. Place `icons/example-machine.png` under the resource root. The example mounts it, sets a six-character text icon tag, unlocks the building and places it in build category 4.

## 常见误用

- 不要把 Items 当成自动构造器；它不填充 `ItemProto` 的业务字段。
- 不要把建造栏位置塞进 `GridIndex`；建造栏仍使用 `mod.RegisterBuildBarItem(category, item)`。

代码示例见 `ItemAuthoringChainExample.cs`。
