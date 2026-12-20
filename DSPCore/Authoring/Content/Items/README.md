# 物品注册

Items 提供物品注册、货物颜色和动态提示属性。

用 `item.SetCargoColors(face, side)` 设置传送带货物的正面和侧面颜色。方法返回原物品，可在分配编号前调用。创建图集时按最终编号写入，同一物品多次设置以最后一次为准。

在数据阶段调用 `item.AsStorageFighter()`，让战斗机仓位接收这个物品。可以在分配编号前调用，也可以重复调用。DSPCore 只为最终进入物品库的对象设置 `StorageComponent.itemIsFighter`，飞行和战斗行为仍由模组提供。如果仓储表提前初始化，原型加载结束时会同步已注册物品的堆叠、燃料、弹药、炸弹和战斗机标记。

## 这个模块带来什么便利

- 已经拿到 `ItemProto` 时，可以直接在对象上设置 `GridIndex`、绑定图标并注册，避免反复跳到 registry 风格入口。
- 常见原版字段有语义化入口：`SetIconTag(...)`、`UnlockAlways()`、`UnlockByEnemyDrop()`、`UnlockLike(...)`、`UnlockByRecipe()`、`SetPreTechOverride(...)` 和 `SetProductive(...)`。
- 图标绑定可以直接接 `ModResourcePack`，复用 owner 和资源根；普通路径、嵌入 PNG 和 AssetBundle 图标都有对象入口。
- `Items.Register(...)` 仍保留为低层入口，用于批量注册或不想使用扩展方法的代码。

## 功能：对象链式注册

```csharp
var mod = DspCore.Bind(this, ModKind.Standard, "assets/icons");
var pack = mod.Resources;

itemProto
    .SetIconTag("example-machine")
    .UnlockAlways()
    .SetProductive()
    .SetGridIndex(tab, row: 1, index: 5)
    .BindIcon(pack, "example-machine", "example-machine.png");
mod.RegisterItem(itemProto, purpose: "Declare example machine");

itemProto.SetBuildBar(category: 3, row: 2, index: 5);
```

`SetIconTag(...)` 写入新版 DSP 常用的 `ItemProto.IconTag`。`UnlockAlways()` 等解锁入口写入原版 `UnlockKey`，其中 `-1` 表示直接解锁、`-2` 表示黑雾掉落、正数表示跟随另一个物品解锁；也可以用 `SetUnlockKey(...)` 直接写原始值。`SetGridIndex(...)` 写入原版 `ItemProto.GridIndex`，行号须为 1..9、格子编号须为 1..99，越界会抛出 `ArgumentOutOfRangeException`，不会进位覆盖相邻行或相邻分类；`GridIndexes.From(...)` 使用同一范围校验。`BindIcon(...)`、`BindEmbeddedIcon(...)` 和 `BindAssetBundleIcon(...)` 只注册图标 descriptor，图标仍由 Icons runtime 在缓存重建时应用。`RegisterItem(...)` 会把当前物品登记到 DSPCore 的 ProtoPipeline。

## 自定义物品属性显示

`mod.SetPropertyDisplay(item, descField, name, value)` 绑定当前 `ItemProto` 对象，在解析提示时读取该对象当前的 `item.ID`，因此可在 ID 分配前调用，也会跟随稳定 ID 分配或读档重映射后的编号；`mod.SetPropertyDisplay(itemId, descField, name, value)` 只按调用时给出的运行时物品 ID 登记，适合调用方只有编号的场景。两者都要求属性键不小于 80，原版 0..73 保持原样。`name` 与 `value` 各传 `null` 表示保留原版名称或数值。`ItemProto.GetPropName` 和 `ItemProto.GetPropValue` 执行后，DSPCore 只在命中已登记的物品对象或物品 ID 与属性键时替换结果，其他物品与原版属性键直接沿用原版输出。

同一物品同一属性键被另一个模组占用时保留先注册者并记录 `item.propertyDisplay.conflict` 诊断，按 ID 入口的调用返回 `false`；对象入口与按 ID 入口当前指向同一物品同一属性键时按同一占用判定。同一模组重复注册会覆盖自己的提供器。提供器抛出异常时记录错误并回退到原版显示。没有任何模组注册时，这两处补丁不会安装。

## 功能：低层注册

```csharp
mod.RegisterItem(itemProto, CoreDataPhase.Data, "Declare example machine");
```

需要稳定分配编号时，将本地键对应的 `ProtoStableId` 作为 `mod.RegisterItem` 的第二个参数。阶段回调内使用 `data.RegisterItem(proto)`。两者都返回原对象。当前 `Items.Register(...)` 仍是 `ProtoRegistration.RegisterItem(...)` 的薄入口，用于把物品注册从大的 ProtoRegistration 概念中拆出来。已有 `ProtoRegistration.RegisterItem(...)` 继续保留。

## 这个模块不负责什么

- 不自动创建 `ItemProto`，物品字段仍由作者按 DSP 语义准备。
- 不负责配方、科技或解锁链路；对应能力分别放在 Recipes、Techs 或业务模组。
- 不替代 BuildBar；建造栏绑定仍使用 `ItemProto.SetBuildBar(...)` 或 `BuildBar.BindQuickBar(...)`。

## 示例

- `Examples/ItemAuthoringChain.md`
- `Examples/ItemAuthoringChainExample.cs`
- `Examples/ItemPropertyDisplay.md`
- `Examples/ItemPropertyDisplayExample.cs`
