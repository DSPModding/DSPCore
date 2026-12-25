# 独立窗口与建筑检查器 / Windows and building inspectors

[独立窗口示例](WindowScaffoldExample.cs) · [建筑窗口示例](BuildingWindowExample.cs)

## 窗口归属和输入

游戏 UI 就绪后，用 `mod.CreateWindow<ExampleWindow>("status", "Status")` 创建窗口，再调用 `Open()`。每次创建都会产生新实例。重复显示时复用实例，`Close()` 保留它，`window.DestroyWindow()` 负责释放。游戏界面销毁后应重新创建。布局设计器按绑定的模组和窗口名识别窗口，同一模组的不同面板应使用不同名称。加载其他模组的布局会被拒绝。用 `Errors.BuildDiagnosticText()` 查看框架捕获的创建、关闭和绑定错误及所属模组和窗口。原版 `ManualBehaviour` 内部捕获的异常仍由游戏记录。

输入框编辑时，DSPCore 不接管 E 和 Esc。原版消息框先处理 Esc，随后由最上层模组确认框处理，再交给后台设置页或其他窗口。原版准备通过 E 切换背包且没有优先目标时，DSPCore 只尝试关闭最上层激活的功能窗口，该次 E 不打开背包。没有可关闭窗口时保留原版行为。`IsWindowFunctional()` 返回 `false` 的窗口不参与此流程。

## 建筑绑定

在插件初始化时创建 `new BuildingWindowExample(mod)`，保留实例并在插件卸载时调用 `Dispose()`。示例假设本模组已用本地稳定物品键 `refinery` 声明建筑，登记绑定可早于物品编号分配。两项绑定可单独使用。

- `mod.BindBuildingWindow<T>("refinery", bind)` 在检查建筑时解析本模组的稳定键，匹配后创建窗口，传入窗口、当前工厂和实体编号，回调结束后自动打开。原版窗口仍由游戏管理。无匹配键时跳过。窗口的外部订阅可通过 `window.OnFree` 清理。
- `mod.BindBuildingInspector<UIAssemblerWindow>(mount)` 适用于所有使用原版制造台检查器的建筑。回调收到检查器、专属子面板、工厂和实体编号。只向子面板添加控件。返回一个取消外部订阅的 `Action`，无需清理时返回 `null`。DSPCore 销毁子面板，保留原版检查器。自行重建的第三方检查器没有此挂载点。

更换目标时，在示例构造函数中用下列任一行替换 `refinery` 的赋值。`2303` 是原版制造台的物品编号。直接传入的编号须在 1 到 11999 之间。其他模组的动态编号可能随环境变化，建议用 `otherMod:refinery` 引用对方的稳定键。目标模组缺失时跳过该窗口，窗口归属和错误报告仍使用登记方的身份。

```csharp
refinery = mod.BindBuildingWindow<RefineryWindow>(2303, BindRefinery);
refinery = mod.BindBuildingWindow<RefineryWindow>("otherMod:refinery", BindRefinery);
```

每次登记都返回独立的 `IDisposable`，重复登记会分别触发。重复收到同一实体的检查通知不会重复挂载。切换实体、拆除、关闭或销毁原版检查器、退出游戏界面时，当前实例和面板会被释放，登记仍可用于下次检查。释放登记句柄会移除该登记的当前内容并停止后续回调。

## Window ownership and input

Once the game UI is ready, call `mod.CreateWindow<ExampleWindow>("status", "Status")`, then `Open()`. Each call creates a new instance. Reuse it after `Close()` and release it with `window.DestroyWindow()`. Recreate it after UI teardown. The layout designer uses the bound mod and the window name, so give different panels distinct names within a mod. A scoped window rejects layouts from another owner. `Errors.BuildDiagnosticText()` identifies the mod and window for creation, close and binding errors caught by DSPCore. Exceptions caught inside vanilla `ManualBehaviour` stay in the game log.

Vanilla message boxes and text entry have first priority for Esc, followed by the top mod dialog and then the underlying window. For E, vanilla function windows, an open inventory, menus and fullscreen UI have priority. When E would otherwise toggle the backpack, DSPCore asks the top active functional window to close and consumes that press. With no eligible window the game handles E normally. Return `false` from `IsWindowFunctional()` to opt out. DSPCore also leaves Esc alone during text entry.

## Binding a building

Keep `new BuildingWindowExample(mod)` from plugin startup until `Dispose()` at shutdown. The example assumes your mod declares a building item with the local stable key `refinery`. Registration may precede item ID allocation. Use either binding independently.

- `mod.BindBuildingWindow<T>("refinery", bind)` resolves the local item key when a building is inspected. A match creates a window, passes it to the callback with the factory and entity ID, then opens it alongside the vanilla UI. An unresolved key is skipped. Release external subscriptions through `window.OnFree`.
- `mod.BindBuildingInspector<UIAssemblerWindow>(mount)` runs for any building using the vanilla assembler inspector. The callback receives the inspector, a dedicated child panel, the factory and entity ID. Add controls to that panel and return an `Action` to unsubscribe external handlers, or `null` if no cleanup is needed. DSPCore removes its panel and preserves the vanilla inspector. Third-party replacements have no automatic mount point.

To change the target, replace the `refinery` assignment in the constructor with **one** of the lines above. `2303` is the vanilla assembling machine item ID. Numeric IDs must be in the range 1 through 11999. For another mod's dynamically allocated item, use `"otherMod:refinery"` so the binding follows its current ID. If the target mod is absent the window is skipped. Your mod still owns the window and its diagnostics.

Each registration returns an independent `IDisposable`. Registering twice installs two callbacks. Repeated notifications for the same entity leave the mount in place. Switching entities, dismantling, closing or destroying the host inspector and leaving the game UI release the current content. Registrations survive for the next inspection. Disposing a handle removes its current content and stops further callbacks.
