# TabRegistration

本场景用于声明作者可见的自定义页面，并取得可用于 `GridIndex` 的 `TabSlot`。

## 适用时机

- 模组需要新增一个页面，再把物品或配方放到该页面的格子里。
- 模组只需要声明页面；DSPCore 负责为它分配本次运行的 `TabSlot` 并投射到已支持界面。

## 注册和排布

在 `mod.CreateProtos` 中用 `mod.RegisterTab(id, titleKey, iconPath)` 注册。`id` 是不含冒号的本地标识，`titleKey` 是标题翻译键。可省略图标，示例用 `data.GetTech(Vanilla.Tech.重氢分馏).IconPath` 复用科技图标，需要 `Templates/Vanilla/zh-CN/Vanilla.cs` 模板。

传入准备好的新物品和配方。示例只设置格位，调用方仍须在同一 `CreateProtos` 阶段登记这两个原型。用返回的 `machinesTab.GridIndex(1, 5)` 设置物品或配方的原生格位。原版页使用 `TabSlot.Vanilla(1)` 或 `TabSlot.Vanilla(2)`。按钮按首次注册顺序显示，重复声明同一分页只更新标题和图标。跨模组引用用 `TabSlot.TryGet("other.mod:machines", out var tab)`，短 ID 重名时查询失败。

## Registration and layout

Register during `mod.CreateProtos` with a stable local ID without a colon, followed by a title key and an optional icon path. The example uses the Chinese Vanilla template to read a technology icon. The example sets the cells of two prepared protos. Register both separately in the same `CreateProtos` phase. Recompute the slot each run. Use the returned slot’s `GridIndex(1, 5)` for native item or recipe cells. For a vanilla page, use `TabSlot.Vanilla(1)` or `TabSlot.Vanilla(2)`. First registration determines button order. Repeating a local ID updates the title and icon in place. Use a qualified ID for another mod’s tab because ambiguous short IDs fail to resolve.

[TabRegistrationExample.cs](TabRegistrationExample.cs)
