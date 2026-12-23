# TabRegistration

本场景用于声明作者可见的自定义页面，并取得可用于 `GridIndex` 的 `TabSlot`。

## 适用时机

- 模组需要新增一个页面，再把物品或配方放到该页面的格子里。
- 模组只需要声明页面；DSPCore 负责为它分配稳定 `TabSlot` 并投射到已支持界面。

## 关键参数

- `Id`：分页稳定 ID。
- `mod`：已绑定的模组上下文，自动提供分页归属。
- `Title`：分页标题。
- `iconIdOrAssetPath` 可直接传科技的 `IconPath`。示例使用 `Templates/Vanilla/zh-CN/Vanilla.cs` 中的 `Vanilla.Tech.重氢分馏`，在 `mod.Data` 中读取，避免手写资源路径。
- `Order`：按钮显示排序权重。
- `TabSlot`：`mod.RegisterTab(...)` 返回的页面槽位。
- `GridIndex`：`ItemProto` / `RecipeProto` 自己的格子字段，可用 `TabSlot.GridIndex(tabSlot, row, index)` 生成。

## 运行时前提

在启动阶段注册一次。使用 `mod.RegisterTab(id, titleKey, iconIdOrAssetPath, order)` 注册，用 `TabSlot.TryGet` 查询指定分页。当前投射覆盖原版物品选择器、配方选择器、制造器页面、信号选择器和标签图标选择器。蓝图图标、描述图标、智能输入框图标等复用原版 signal/tag picker 的界面会受益。DSPCore 不按第三方插件 GUID 跳过原版 signal/tag picker 注入；真正自建且不复用原版 picker 的第三方界面需要专门适配。

Use the returned `TabSlot` with `TabSlot.GridIndex(...)` when assigning native cells. Repeating a local ID updates this mod’s tab and retains its slot.

## 常见误用

- 不要把 `TabSlot` 和 `GridIndex` 混成同一个概念：`TabSlot` 是页面槽位，`GridIndex` 是物品/配方格子。
- 不要把分页内容和复杂 UI 状态塞进 descriptor。
- 不要假设所有 DSP UI 表面都已支持自定义分页。

代码示例见 `TabRegistrationExample.cs`。
