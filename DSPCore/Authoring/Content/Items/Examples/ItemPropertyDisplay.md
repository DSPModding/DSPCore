# ItemPropertyDisplay

本场景用于给物品的自定义 `DescFields` 属性键补上物品提示里的名称和数值显示。

## 适用时机

- 物品 `DescFields` 使用了原版不认识的属性键，且不小于 80。
- 属性名称或数值需要跟随存档状态、语言或配置变化，例如带加成的伤害数值。

## 关键参数

- `itemId` / `item`：目标物品，只影响这个物品的提示显示。
- `descField`：写入 `DescFields` 的属性键，最小为 80。
- `ownerModGuid`：所属模组 GUID，用于冲突判定和诊断归属。
- `name`：`GetPropName` 的名称提供器，传 `null` 保留原版名称。
- `value`：`GetPropValue` 的数值提供器，传 `null` 保留原版数值。

## 运行时前提

`Items.SetPropertyDisplay(...)` 按物品 ID 登记，`item.SetPropertyDisplay(...)` 用当前 `item.ID` 登记，因此需要在 ID 确定后调用，例如 `DataFinalFixes`。物品提示调用 `ItemProto.GetPropName` 和 `ItemProto.GetPropValue` 后，DSPCore 只在命中已登记的物品与属性键时替换结果，其他物品和原版属性键保持原样。所有模组都未注册时，两处补丁不会安装。

## 冲突与误用

- 同一物品同一属性键被另一个模组注册时，保留先注册者，后注册调用返回 `false` 并记录 `item.propertyDisplay.conflict` 诊断；同一模组重复注册会覆盖自己的提供器。
- 提供器只应返回纯文本，颜色标签由作者自己拼接；抛出异常时记录错误并回退到原版显示。
- 属性键小于 80 或物品 ID 无效时参数校验会抛出异常。

代码示例见 `ItemPropertyDisplayExample.cs`。
