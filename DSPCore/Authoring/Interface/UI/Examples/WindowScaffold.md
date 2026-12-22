# UI 窗口框架示例

这个示例展示如何用 DSPCore UI 框架创建一个最小自定义窗口壳，并用声明式网格放置页头、内容卡片、按钮和勾选框。

## 适用场景

- 模组需要自己的设置窗口、信息窗口或工具窗口。
- 需要复用 DSPCore 的窗口生命周期、基础控件和网格布局。
- 不需要把页面注册到游戏原版物品、配方或制造器分页中；那些入口属于 `Tabs` 功能块。

## 关键点

- 游戏 UI 就绪后调用 `CreateWindow(mod)`。`mod.CreateWindow<T>(name, title)` 用绑定的模组身份登记窗口，随后用 `Open()` 显示。窗口归属、输入优先级和建筑检查器见[建筑窗口示例](BuildingWindow.md)。
- 先用 `mod.OptionsSection("General").BindBool("Enable", true, "Enable feature")` 创建句柄，再传给示例构造函数。子节点用 `.At(row, col)` 定位，`.OnBuilt(...)` 在控件生成后收到实际控件。
- 窗口内容通常在 `_OnCreate` 或模组自己的初始化流程中创建。
- `GridDsl.BuildLayout(...)` 只负责把布局节点投射成 Unity `RectTransform`。
- 用 `GridDsl.ContentCard(...)` 和 `StatusFooter(...)` 组织页面。在 `GridDsl.Node((_, row) => ...)` 里调用 `Ui.CheckBox(row, 0, 20, config)`，父节点会提供窗口归属。
- 具体按钮行为、配置保存、解锁逻辑和业务页面仍由模组自己处理。

## 常见误用

- 不要把 `UiSidebarWindow` 和游戏原版 `Tabs` 功能块混用。前者是自定义窗口内部页签，后者是物品/配方/制造器分页。
- 不要在 UI 功能块里注册具体业务页面；UI 只提供框架和控件。
- 不要假设 `CreateWindow` 会打开窗口；需要调用窗口实例的 `Open()`。

## Creating a standalone window

Pass an `OptionEntry<bool>` to `WindowScaffoldExample`, then call `CreateWindow(mod)` once the game UI is ready. Call `OpenWindow()` from your button or hotkey. The example reuses the window until the UI is destroyed. See [Building windows](BuildingWindow.md) for ownership, input priority and inspector lifetimes.
