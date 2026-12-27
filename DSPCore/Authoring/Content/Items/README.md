# 物品注册

Items 提供物品注册、货物颜色和动态提示属性。

用 `item.SetCargoColors(face, side)` 设置传送带货物的正面和侧面颜色。方法返回原物品，可在分配编号前调用。创建图集时按最终编号写入，同一物品多次设置以最后一次为准。

在数据阶段调用 `item.AsStorageFighter()`，让战斗机仓位接收这个物品。可以在分配编号前调用，也可以重复调用。DSPCore 只为最终进入物品库的对象设置 `StorageComponent.itemIsFighter`，飞行和战斗行为仍由模组提供。如果仓储表提前初始化，原型加载结束时会同步已注册物品的堆叠、燃料、弹药、炸弹和战斗机标记。

## 这个模块带来什么便利

- 已有 `ItemProto` 时，先配置格位和图标，再调用 `data.RegisterItem` 登记物品。
- 常见原版字段有语义化入口：`SetIconTag(...)`、`UnlockAlways()`、`UnlockByEnemyDrop()`、`UnlockLike(...)`、`UnlockByRecipe()`、`SetPreTechOverride(...)` 和 `SetProductive(...)`。
- 在 `mod.Resources` 挂载 PNG 目录、嵌入资源或 AssetBundle，给 `IconPath` 填挂载路径。见[资源](../../Foundation/Resources/README.md)。

## 功能：对象链式注册

沿用已绑定的 `mod` 和已取得的 `tab`。传入已准备名称键、类型、正堆叠和有效模型的新建筑物品，在资源根放好 `icons/example-machine.png`。从头创建请用[物品或建筑构建器](../Builders/README.md)。

```csharp
mod.Resources.FromDirectory(".").Mount("icons", "Assets/ExampleItems/");
mod.CreateProtos(data =>
{
    itemProto.IconPath = "Assets/ExampleItems/example-machine";
    itemProto.SetIconTag("exmach")
        .UnlockAlways()
        .SetProductive()
        .SetGridIndex(tab, row: 1, index: 5);
    data.RegisterItem("machine", itemProto);
    mod.RegisterBuildBarItem(4, itemProto);
});
```

`SetIconTag` 限 1–6 位 ASCII 字母或数字，匹配时忽略大小写。格位与建造栏槽位彼此独立。新物品在 `mod.CreateProtos` 登记。修改已有物品请在 `ModifyProtos` 或 `FinalizeProtos` 中查找并原地调整。

`SetIconTag(...)` 写入新版 DSP 常用的 `ItemProto.IconTag`。`UnlockAlways()` 等解锁入口写入原版 `UnlockKey`，其中 `-1` 表示直接解锁、`-2` 表示黑雾掉落、正数表示跟随另一个物品解锁；也可以用 `SetUnlockKey(...)` 直接写原始值。`SetGridIndex(...)` 写入原版 `ItemProto.GridIndex`，行号须为 1..9、格子编号须为 1..99，越界会抛出 `ArgumentOutOfRangeException`，不会进位覆盖相邻行或相邻分类；`tab.GridIndex(row, index)` 使用同一范围校验。`RegisterItem(...)` 会把当前物品登记到 DSPCore 的 ProtoPipeline。

## 自定义物品属性显示

`mod.SetPropertyDisplay(item, descField, name, value)` 绑定当前 `ItemProto` 对象，在解析提示时读取该对象当前的 `item.ID`，因此可在 ID 分配前调用，也会跟随稳定 ID 分配或读档重映射后的编号；`mod.SetPropertyDisplay(itemId, descField, name, value)` 只按调用时给出的运行时物品 ID 登记，适合调用方只有编号的场景。两者都要求属性键不小于 80，原版 0..73 保持原样。至少提供一个回调。省略 `name` 或 `value` 会保留该项已有的提供器，没有提供器时沿用原版。`ItemProto.GetPropName` 和 `ItemProto.GetPropValue` 执行后，DSPCore 只在命中已登记的物品对象或物品 ID 与属性键时替换结果，其他物品与原版属性键直接沿用原版输出。

同一物品同一属性键被另一个模组占用时保留先注册者并记录 `item.propertyDisplay.conflict` 诊断，按 ID 入口的调用返回 `false`；对象入口与按 ID 入口当前指向同一物品同一属性键时按同一占用判定。同一模组重复注册会覆盖自己的提供器。提供器抛出异常时记录错误并回退到原版显示。没有任何模组注册时，这两处补丁不会安装。

## 稳定编号与固定编号

用 `data.RegisterItem("key", proto)` 分配稳定编号，或用 `data.RegisterItem(proto)` 保留原有编号。两者都返回原对象。

## 这个模块不负责什么

- 不自动创建 `ItemProto`，物品字段仍由作者按 DSP 语义准备。
- 不负责配方、科技或解锁链路；对应能力分别放在 Recipes、Techs 或业务模组。
- 在加载期间调用 `mod.RegisterBuildBarItem(category, item)`，让建造栏按模组分组排布。

## 示例

- `Examples/ItemAuthoringChain.md`
- `Examples/ItemAuthoringChainExample.cs`
- `Examples/ItemPropertyDisplay.md`
- `Examples/ItemPropertyDisplayExample.cs`
