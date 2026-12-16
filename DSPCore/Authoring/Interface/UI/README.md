# UI 通用框架

UI 功能块提供 DSPCore 级别的通用 Unity UI 架子：窗口生命周期、标签页窗口、基础控件、声明式网格布局、主题卡片和少量描述对象。

它不提供具体业务页面。模组自己的页面、导航、解锁条件、存档状态和业务按钮仍由模组或对应功能块负责。

## 这个模块带来什么便利

- 统一窗口创建、初始化、更新、关闭和销毁流程，减少每个模组重复 patch `UIRoot`。
- 复用常见控件封装，例如勾选框、下拉框、滑条、扁平按钮、图片按钮和图片按钮组。
- 用 `GridDsl`、`LayoutGrid`、`LayoutTrack` 和 `LayoutInsets` 描述固定尺寸 UI 布局，避免每个页面手写坐标计算。
- 用 `GridDsl.FormCard(...)`、`ListCard(...)`、`DetailCard(...)` 和 `StatusFooter(...)` 快速搭出常见工具页骨架。
- 用 `UiPageLayout` 和 `UiRoundedSpriteFactory` 创建一致的圆角卡片、页头、页脚、滚动卡片和状态边框。
- 继续保留轻量描述对象，例如 `UiButtonDescriptor` 和 `UiNodeFactory`，供跨功能块共享 UI 元数据。

## 功能：窗口生命周期

`UiWindow` 是通用窗口基类，负责复用原版窗口模板、标题、固定窗口尺寸和常见控件创建方法。

`UiWindowManager.CreateWindow<T>(name, title)` 会创建并登记窗口。DSPCore 在运行时通过 `UiWindowRuntimePatches` 接入 `UIRoot`：

- `UIRoot._OnOpen` 后初始化已登记窗口。
- `UIRoot._OnUpdate` 后转发窗口更新。
- `UIGame.ShutAllFunctionWindow` 后关闭功能窗口。
- `UIRoot._OnDestroy` 后释放并销毁窗口。

模组仍需要自己决定什么时候创建窗口、打开窗口，以及窗口内部显示什么内容。

## 功能：多风格面板模板（`UiWindow` / `UiSidebarWindow` / `UiDualNavWindow` / `UiOptionPanelWindow` / `UiDialogWindow`）

DSPCore 提供五套可直接继承或开箱呼出的窗口风格：

- `UiWindow`：通用单页窗口壳。
- `UiSidebarWindow`：左侧可折叠分组导航的多页窗口壳（`AddGroup` / `AddPage` / `JumpToPage` / `TryGetCurrentPageRoute`）。
- `UiDualNavWindow`：原版统计面板（P 面板）风格的双轴导航窗口壳（`UiDualNavCategory` / `UiDualNavPage`），内置顶部一级分类栏（支持拖拽防误触）、左侧二级子页栏、原生点击音效与高亮状态机、懒加载页面构建与每帧刷新，以及 `JumpToPage` / `JumpToCategory` / `TryGetCurrentPageRoute` 路由接口。
- `UiOptionPanelWindow`：开箱即用的独立模组配置弹窗，直接绑定 `OptionSection` 或模组 GUID 即可自动渲染全部配置项（包括未放入原版设置页的配置项），零手写布局代码。
- `UiDialogWindow`：开箱即用的紧凑型提示、确认与文本输入弹窗（`ShowMessage` / `ShowConfirm` / `ShowInput`）。

它们只处理窗口内的通用导航交互，不等同于游戏物品/配方/制造器分页（后者归属 `Tabs` 功能块）。

## 功能：基础控件与响应式配置绑定

当前控件封装包括：

- `UiCheckButton`
- `UiCheckBox`（支持 `ConfigEntry<bool>` 与 `OptionEntry<bool>` 双向绑定）
- `UiComboBox`（支持 `ConfigEntry<int>`、`OptionEntry<int>` 与 `OptionEntry<TEnum>` 双向绑定）
- `UiCornerComboBox`
- `UiFlatButton`
- `UiImageButton`
- `UiImageButtonGroup`
- `UiProgressBar`（圆角横向进度条，配合 `GridDsl.ProgressBarNode` / `UiPageLayout.CreateProgressBar`）
- `UiSideSlider`
- `UiSlider`

`UiWindow` 与 `GridDsl` 提供直接绑定 `OptionEntry<T>` 的控件入口（`CheckBoxNode`、`SliderNode`、`LabeledSliderNode`、`LabeledComboBoxNode`、`AddInputField`），窗口释放时自动退订；`UiTextStyle` 提供语义色板（`UiTextTone`）与无倍增/原版 5x HDR 材质模式（`UiTextMaterialMode`）避免文本过曝；`UiPageLayout.CreateScrollableArea` / `GridDsl.ScrollableArea` 提供带自动隐藏滚动条的无边框滚动区；`UiRoundedSpriteFactory` 已公开供模组复用圆角九宫格 Sprite。

## 功能：声明式网格布局

`GridDsl` 提供短工厂方法：

```csharp
var root = GridDsl.Grid(
    rows: [GridDsl.Px(72f), GridDsl.Fr(1f)],
    cols: [GridDsl.Fr(1f)],
    rowGap: 16f,
    children:
    [
        GridDsl.Header("Title", "Summary", row: 0, col: 0),
        GridDsl.ContentCard(row: 1, col: 0)
    ]);
```

`GridLayoutRuntime.BuildRoot(window, parent, root)` 会把布局节点构造成 `RectTransform` 层级。

## 功能：表单、列表和详情脚手架

常见工具页可以直接使用标准卡片 helper：

```csharp
GridDsl.FormCard("Status", rows, row: 1, col: 0);
GridDsl.ListCard("Items", items, item => SelectItem(item), row: 1, col: 0);
GridDsl.DetailCard(detail, row: 1, col: 1);
GridDsl.StatusFooter("Ready", "Close", Close, row: 2, col: 0);
```

这些 helper 只生成布局节点：表单行使用 `UiFormRowDescriptor`，列表项使用 `UiListItemDescriptor`，详情区使用 `UiDetailDescriptor`。选择项回调和具体业务状态仍由调用方持有。

## 功能：主题卡片

`UiPageLayout` 负责常见页面骨架：

- 页头。
- 内容卡片。
- 强调卡片。
- 页脚。
- 滚动内容卡片。
- 空态提示。
- 卡片选中/悬停/普通状态边框。

`UiRoundedSpriteFactory` 负责生成圆角填充和描边 sprite，避免每个页面重复生成贴图。

## 功能：描述对象

`UiNodeFactory` 仍可创建轻量描述对象：

```csharp
var button = new UiNodeFactory().Button(
    id: "example.copy",
    title: "Copy",
    tooltip: "Copy error text");
```

返回值是 `UiButtonDescriptor`，只包含 `Id`、`Title` 和 `Tooltip`。它适合做跨功能块元数据，不会自动挂到游戏窗口。

## 这个模块不负责什么

- 不注册具体页面。
- 不决定页面出现在游戏哪个入口。
- 不负责物品、配方、图标或选择器内容。
- 不保存窗口业务状态。
- 不处理模组自己的解锁条件、分类、任务、市场或其他业务导航。
- 不替代 `Tabs`、`PickerSurfaces`、`ErrorWindow` 等已经有明确归属的能力或系统。
