# ItemAuthoringChain

本场景用于把已经准备好的 `ItemProto` 接入 DSPCore 的作者侧短链路。

## 适用时机

- 物品字段已经由模组按 DSP 语义准备好。
- 需要给物品设置分页位置、绑定图标并注册到 ProtoPipeline。
- 图标嵌入与插件并排发布的 `Example.Icons.dll`。

## 关键参数

- `ItemProto`：要注册的物品原型。
- `TabSlot` / `tab`、`row`、`index`：用于生成原版 `GridIndex`。
- `mod` 来自 `DspCore.Bind(this)`。在 `Awake` 调用 `ItemAuthoringChainExample.Register(mod, itemProto, tab)` 打开资源 DLL，在 `CreateProtos` 回调里登记新物品。

## 运行时前提

准备好新建筑物品的 `Name`、`Type`、`StackSize` 和有效模型。将 `icons/example-machine.png` 嵌入资源 DLL，用 `source.Path("icons/example-machine")` 取得 `IconPath`。`exmach` 是文本图标标签，限 1–6 位 ASCII 字母或数字。示例让建筑直接解锁，并在建造栏第 4 类自动排位。

Supply a new building item with a name key, type, positive stack size and valid model. Embed `icons/example-machine.png` in `Example.Icons.dll` beside the plugin. During `CreateProtos`, the example assigns the icon path, sets a six-character text icon tag, unlocks the building and places it in build category 4.

## 常见误用

- 不要把 Items 当成自动构造器；它不填充 `ItemProto` 的业务字段。
- 不要把建造栏位置塞进 `GridIndex`；建造栏仍使用 `mod.RegisterBuildBarItem(category, item)`。

代码示例见 `ItemAuthoringChainExample.cs`。
