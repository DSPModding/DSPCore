# UI 通用框架

[建筑专属窗口和原版检查器](Examples/BuildingWindow.md) · [槽位、输入框、滚动区和弹窗](Examples/StandardControls.md)

游戏界面就绪后，用 `mod.CreateWindow<T>(name, title)` 创建窗口。用 `Ui` 创建控件，第一个参数传父节点。例如 `Ui.Button(root, 8, 24, "应用", Apply)` 创建带本地化标签的按钮。窗口打开时机与点击行为由模组决定。

## 这个模块带来什么便利

- 统一窗口创建、初始化、更新、关闭和销毁流程，减少每个模组重复 patch `UIRoot`。
- 复用常见控件封装，例如勾选框、下拉框、滑条、扁平按钮和图片按钮。
- 用 `GridDsl`、`LayoutGrid`、`LayoutTrack` 和 `Margin` / `Padding` 描述固定尺寸 UI 布局，避免每个页面手写坐标计算。
- 用 `GridDsl.ContentCard`、`ScrollableContentCard` 和 `StatusFooter` 组织工具页。
- 用 `button.Clone(parent, id, titleKey, onClick, tooltipKey)` 创建独立的原版按钮副本。

用 `mod.BindBuildingWindow<T>(itemId, bind)` 绑定原版建筑，或传本地键、`"other.mod:key"` 绑定模组建筑。窗口归调用方管理，释放句柄即解除绑定。详见[建筑窗口](Examples/BuildingWindow.md)。

手动关闭专属窗口后，下一帧会回收旧实例。再次检查同一实体时只补开已关闭的绑定，包括关闭后同帧重新检查。其他模组仍在使用的窗口和检查器面板保持原样。

## 共享模组悬浮球

在插件初始化时保存 `var entry = mod.AddHudEntry("settings", "FactoryTools.OpenSettings", Options.OpenWindow);` 返回的句柄。DSPCore 把各模组的操作按 `Order`、模组 GUID、本地 ID 升序放到同一个 **MOD** 球里，作者无需各自占用屏幕位置或接管输入。游戏 UI 就绪后才创建悬浮球。玩家可拖动它、单击展开或收起列表，在 DSPCore 设置页关闭或恢复「显示模组悬浮球」。默认显示，没人登记时没有悬浮球或点击区域。

- `localId` 和 `titleKey` 必填。可在回调后加 `o => { o.IconPath = "icons/settings.png"; o.Order = 10; o.VisibleWhen = () => enabled; }`。默认只显示标题，排序值为 0。显隐条件每帧求值，应避免分配。条件抛错只隐藏对应入口，全部隐藏时移除悬浮球。不同模组可用相同的本地 ID。同一模组重复登记同一 ID 会抛出 `InvalidOperationException`。调用 `entry.Dispose()` 后可重新登记，重复释放安全。增删入口会收起列表。
- 标题跟随游戏语言。图标支持虚拟路径、原版资源路径和相对模组资源根的 PNG，缺图仍可点标题。列表超过八项时可以滚动。
- 拖动不会触发点击，文本输入时忽略操作。原版未处理 Esc 且没有优先窗口时，先收起列表。选择入口会先收起列表，再执行 `onClick`。回调可以注销和重新登记，通过 `Errors.BuildDiagnosticText()` 查看异常和所属模组。
- 游戏界面销毁后，DSPCore 保留登记并在下次进入时重建控件。隐藏悬浮球或释放入口不影响 `mod.BindKey`。参见[用悬浮球和快捷键打开设置](Examples/HudEntry.md)。

## 可视化布局与业务绑定

`mod.CreateWindow` 创建的窗口可直接[导出到设计器](../../../../tools/DSPCore.LayoutEditor/README.md#ui-设计器)。DSPCore 用已绑定的模组和窗口名识别面板。控件按父级路径、名称和同名序号匹配。动态列表或重名控件建议在导出和应用前调用 `rect.WithLayoutId("rate")` 固定编号，窗口内须唯一，避开 `$` 和 `/`。

- 已有窗口：创建完控件后调用 `window.ApplyLayout(json)`。只应用改动过的属性组，保留现有事件和输入值。缺少目标、父级变化或编号冲突时先检查当前窗口和快照是否匹配。
- 声明窗口：用 `var id = mod.RegisterPanel(json)` 登记单面板设计。JSON 可以省略 `owner`，登记时沿用绑定身份，直接应用时沿用窗口归属。显式填写的 `owner` 必须与绑定身份一致。用返回值作为窗口名即可调用 `window.ApplyPanel()`，窗口名不同时用 `window.ApplyPanel(id)`。重复登记会在下次应用时替换设计。导出优先取已创建的窗口，尚未创建时取声明。
- 两种应用方式都返回以控件 ID 为键的 `RectTransform` 表。同编号新控件重复应用时复用实例，业务事件只绑定一次。删除设计中的控件后，正式加载时重新创建窗口。示例见[生产面板](Examples/PanelDesign.md)。

双导航窗口的 `$` 指向可见面板。修改标题、锚点或尺寸会作用于面板，外层容器保持不变。重新预览时，DSPCore 会撤销上次预览并移除临时控件；新设计应用失败时尝试恢复上次预览。预览控件可能重建，业务代码应在正式应用后绑定事件。

标题本地化刷新只更新可见面板的标题文本，不改变 `LayoutTitle`、`HasLayoutSize` 和 `$` 指向可见面板的布局约定。

同一程序集有多个插件时，DSPCore 从创建窗口的调用栈识别插件，无法识别时使用程序集名称。用 `ApplyPanel` 显式指定模组和面板编号可避免歧义。

## 功能：窗口生命周期

`UiWindow` 默认居中，和原版储液罐窗口同层，随游戏界面隐藏。创建时会自动准备模板。小窗只需在 `_OnCreate()` 中设置一次尺寸，例如 `GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 190f);`。重新打开时保留尺寸和拖动后的位置。调用 `ApplyFixedWindowSize()` 可恢复默认尺寸并居中。

窗口标题会按 DSPCore 本地化键解析并在语言或本地化修订变化时刷新；`LayoutTitle` 始终保留调用方传入的原始标题，双导航窗口仍以可见面板作为标题查找根。

`mod.CreateWindow<T>(name, title)` 会创建并登记窗口。DSPCore 在运行时通过 `UiWindowRuntimePatches` 接入 `UIRoot`：

- `UIRoot._OnOpen` 后初始化已登记窗口。
- `UIRoot._OnUpdate` 后转发窗口更新，暂停和主菜单中也能刷新已打开的窗口。
- 原版消息框和文本输入优先处理 Esc。若按键尚未被消费，先关闭最上层模组弹窗，后台的主菜单、设置页和读档窗口保持原状。游戏中若无原版功能窗口、暂停菜单或全屏界面占用 Esc，再依次尝试收起悬浮球列表和关闭顶层功能窗口。
- `UIGame.ShutAllFunctionWindow` 后关闭功能窗口。
- `UIRoot._OnDestroy` 后释放并销毁窗口。

初始化、更新、功能关闭、Esc 顶层关闭和释放都逐窗口隔离异常；单个窗口抛错会记录日志，不再阻断同批其他窗口。`UiSidebarWindow.JumpToPage` 与 `UiDualNavWindow.JumpToPage` 先完整匹配分组和子页，找不到时不切换页面或展开分组。`UiDialogWindow` 在右上角关闭、Esc 或再次弹窗替换当前弹窗时只触发一次取消回调；确认不触发取消，确认后再次关闭也不重复回调。

模组仍需要自己决定什么时候创建窗口、打开窗口，以及窗口内部显示什么内容。

## 功能：多风格面板模板（`UiWindow` / `UiSidebarWindow` / `UiDualNavWindow` / `UiOptionPanelWindow` / `UiDialogWindow`）

DSPCore 提供五套可直接继承或开箱呼出的窗口风格：

- `UiWindow`：通用单页窗口壳。
- `UiSidebarWindow`：左侧可折叠分组导航的多页窗口壳（`AddGroup` / `AddPage` / `JumpToPage` / `TryGetCurrentPageRoute`）。
- `UiDualNavWindow`：原版统计面板（P 面板）风格的双轴导航窗口壳（`UiDualNavCategory` / `UiDualNavPage`），内置顶部一级分类栏（支持拖拽防误触）、左侧二级子页栏、原生点击音效与高亮状态机、懒加载页面构建与每帧刷新，以及 `JumpToPage` / `JumpToCategory` / `TryGetCurrentPageRoute` 路由接口。
- `UiOptionPanelWindow` 可用 `window.BindMod(filter)` 显示当前 `ModContext` 的配置，或用 `window.BindSection(section)` 限定一个分区。重复绑定会替换来源。面板排除按键项，遵守可见性、只读和启用条件，也会显示未调用 `ShowInSettings()` 的选项。
- `UiDialogs.Message`、`UiDialogs.Confirm` 和 `UiDialogs.Input` 返回 Unity 创建的共享 `UiDialogWindow`，可通过返回的实例关闭弹窗。默认按钮文案使用 `DSPCore.UI.Confirm` 与 `DSPCore.UI.Cancel`，空态提示使用 `DSPCore.UI.Empty`，列表操作使用 `DSPCore.UI.Open`。

它们只处理窗口内的通用导航交互，不等同于游戏物品/配方/制造器分页（后者归属 `Tabs` 功能块）。

## 功能：研究结果图文弹窗（`Ui`）

`Ui` 直接复用游戏原版研究结果窗口实例展示模组图文提示，模组不需要自己补丁 `UIResearchResultWindow.SetTechId`，也不占用负数科技 ID 或维护弹窗字典。

- `Ui.ShowResearchResult(heading, conclusion, items, windowTitle)`：正文标题、结论和可选物品图标行；`windowTitle` 为空时恢复打开前的原版标题。
- `Ui.ShowResearchSprite(windowTitle, sprite, conclusion)`：窗口标题、图标区中央的单张大图和可选结论。

运行时行为：

- 直接驱动原版窗口实例：写入图标、物品提示、正文和窗口高度后调用窗口自己的 `_Open()`，沿用原版展开延迟和淡入。
- 窗口标题由调用方给出；弹窗关闭后自动恢复为打开前的原版标题，之后原版科技解锁提示仍显示原版标题。
- 标题、正文标题和结论在语言切换、本地化修订变化或窗口重新激活时刷新；空标题或原版科技 ID 恢复原版标题文本。
- 每次显示都会整体重写图标和物品提示；原版窗口下次展示科技时按原版逻辑重新填充，不残留上一次的图标。
- 文本参数先按 DSPCore 已注册的本地化查找，找不到时按原样显示，因此既可以直接传本地化键，也可以传已经翻译好的文本。
- 游戏界面未就绪（`UIRoot`、`UIGame` 或窗口尚未初始化）时返回 `false` 且不抛异常，调用方自行决定延后或忽略。
- 多个模组共用同一个原版窗口实例，后一次调用会收起当前结果再重新展示；没有负 ID 和静态字典，不会随调用次数累积内存。
- 弹窗关闭沿用原版行为（回车、关闭按钮或原版淡出），DSPCore 不接管窗口输入。

## 基础控件与响应式配置绑定

框架从父节点向上查找窗口，支持嵌套面板，也可直接在原版检查器中放置控件。文字、按钮、勾选框、下拉框和滑条的 `(x, y)` 指定控件左侧中点相对父节点左上角的位置，窗口会为 `window.AutoFitWindowSize()` 记录尺寸。永久释放窗口用 `window.DestroyWindow()`。

| 任务 | 调用 | 行为 |
| --- | --- | --- |
| 标签与提示 | `Ui.Text(root, 8, 20, title)`、`Ui.TipsButton(root, 200, 20, title, body)` | 标签按翻译后的文字计算尺寸。 |
| 操作按钮 | `Ui.Button(root, 8, 56, title, Apply)`、`Ui.FlatButton(root, 8, 56, title, Apply)` | 传入本地化标题和点击回调。 |
| 等宽分栏 | `Ui.ColumnButton(root, 0, 2, 56, title, Apply)` | 栏位从零开始，在 1082 像素设计宽度内分配。 |
| 原型按钮 | `Ui.ImageButton(root, 8, 96, item)` | 设置 `Selected`、调用 `SetCount` 或订阅 `OnClick`。 |
| 布尔选项 | `Ui.CheckBox(root, 8, 140, enabled)`、`Ui.CheckButton(root, 8, 140, enabled)` | 可传布尔初值或响应式选项。绑定的勾选框默认使用选项显示名。 |
| 下拉框 | `Ui.ComboBox(root, 8, 180, corner: true).WithItems("A", "B").BindOption(mode)` | 省略 `corner` 使用最多显示八行的标准样式。`Items` 返回已翻译的条目，`Index` 返回从零开始的当前下标。 |
| 滑条 | `Ui.Slider(root, 8, 220, multiplier, new[] { 1, 2, 5 }, sideLabelWidth: 48)` | 省略侧边宽度时数值显示在滑块上。正宽度右对齐，零或负宽度左对齐。 |
| 进度条 | `Ui.ProgressBar(root, 8, 250, 200, 10)` | 按左上角定位。`Progress` 只接受有限值，范围限制到 0 至 1。 |

无绑定滑条直接传 `value, minValue, maxValue`。绑定滑条传非空离散数组（框架排序副本）或 `UiWindow.ValueMapper<T>`，例如 `new UiWindow.RangeValueMapper<int>(1, 10)`。绑定重载要求选项非空。滑条会应用选项的格式、步长与可编辑条件。下拉框可绑定整数下标、枚举或字符串选项。字符串选项自带本地化标签，写回原始值。`WithItems` 复制键列表，切换语言时保留选择。只有用户选择才触发 `OnSelChanged`。

勾选框、开关按钮与下拉框可用 `BindOption` 换绑或 `Unbind()` 解绑。窗口释放或控件销毁时会退订。创建时订阅一次即可。`OnChecked` 返回布尔值，`OnValueChanged` 返回浮点值，`OnSelChanged` 返回从零开始的下标。支持 `WithLabelText` 或 `WithTip` 的控件可直接传入本地化键。

### 控件边界

- `UiSlider`：`WithMinMaxValue` 拒绝 NaN、Infinity 和 `min > max`，非法调用不改变原范围或标签；设置新范围后按新范围钳制当前值，不触发 `OnValueChanged`。`Value` 拒绝非有限数并把有限值钳到当前范围；程序写入使用静默更新，不触发 `OnValueChanged`，只有用户拖动才回调。回调可重入设置值。Unity 控件操作请留在主线程。`WithLabelFormat` 先验证格式；空值或 null 归一为 `G`，非法格式保留原格式和标签。
- `UiCheckBox` / `UiCheckButton`：`Unbind()` 解除旧绑定。绑定后，外部选项变化同步 `Checked` 和勾选图像（`UiCheckButton` 同时刷新颜色）；点击或代码设置 `Checked` 会写回已绑定来源，但只有点击触发 `OnChecked`。同步写回不会递归触发自身，销毁时自动退订；重新绑定前会先解除旧委托，旧来源不再影响控件。
- 侧边样式要求标签宽度有限、滑轨宽度非负且有限。`combo.WithIndex(i)` 静默更新 `combo.Index`。`WithItems(...)` 缩短列表后，越界下标退回最后一项，清空时回到零。以上操作均不触发 `OnSelChanged`。
- `UiFlatButton` / `UiCheckButton`：缺少 `LabelText` 时宽高计算和 `UpdateSize` 不再抛空引用；`UiCheckButton` 仍按 `RectTrans` 尺寸计算。
- 通过 `button.Selected`、`toggle.Checked`、`slider.Value` 和 `bar.Progress` 设置状态。尺寸和格式用 `WithSize`、`WithLabelFormat` 调整。设置滑条值会刷新格式化标签，`SetLabelText` 可临时覆盖到下一次刷新。

## 物品槽、图标槽和点击

在游戏 UI 初始化后用 `Ui.ItemSlot(parent, left, top, item, count, inc)` 创建 `UiIconSlot`。坐标从父节点左上角起算，默认边长 40。`SetStack` 同步更新物品图标、右下角数量、左上角 `+增产总点数` 和原版物品提示。数量可省略以隐藏角标，传 `0` 显示零。增产点数必须非负，正值要求物品数量大于零。槽位只负责显示，物品转移和存档由调用方处理。

`Ui.IconSlot` 返回 `UiIconSlot`。`Bind(proto, count)` 可在正编号的 `ItemProto`、`RecipeProto` 和独立 `SignalProto` 之间切换。配方使用原版配方提示，独立信号用原版文本提示显示名称。编码信号请先解析为对应原型。`Bind(null)` 清空图标、提示和角标。两种槽位的 `OnClick` 和 `OnRightClick` 分别报告左右键，回调参数是布尔元组，用 `keys.Shift`、`keys.Control`、`keys.Alt` 读取点击瞬间按下的组合键。重绑保留事件，请在创建时订阅一次。

## 输入、滚动和确认

- `Ui.InputField` 和 `Ui.NumberField` 都返回 `UiInputField`。`Field.text` 是正在编辑的文本，`Number` 是最近提交的数值。数值接受小数点和科学计数法，范围包含上下界。取消编辑、无法解析、非有限或越界时恢复上次值。只有有效提交才触发 `OnEndEdit`，程序调用 `SetText` 或 `SetNumber` 不触发提交。
- 回车提交，Esc 取消当前编辑。两者都会释放该输入框的选择，关窗也只释放本窗口中的输入框。切换到另一个窗口或原版输入框后，旧窗口的清理不会取消新选择。
- 用 `mod.OptionsSection("Preview").BindString("name", "")` 取得 `OptionEntry<string>`，传给 `Ui.InputField(parent, left, top, width, nameOption, onChanged)`。输入框高 30 像素。迁移原先默认宽度的窗口输入框时，传入 `width: 210`，行中线为 `y` 时传 `top: y - 15`。所属窗口自动记录输入框范围。可用 `input.Root.gameObject.name` 和 `input.Field.textComponent.fontSize` 调整节点名与字号。逐字编辑监听 `input.Field.onValueChanged`，有效提交监听 `input.OnEndEdit`。选项值变化时调用 `onChanged`，包括外部写入。取消编辑不会改动选项。
- `Ui.ScrollView` 返回带裁剪和自动隐藏滚动条的 `UiScrollView`。把子控件放在 `Content`，排版后调用 `SetContentHeight` 传入实际总高度。高度必须有限且非负，短内容铺满可视区，缩短时保留能显示的原滚动位置。`ScrollToTop()` 停止惯性并回顶。
- `UiDialogs.Confirm(title, message, onConfirm, onCancel)` 复用共享弹窗。关闭或替换只取消一次，确认后关闭不再取消。`UiTips.Popup(message)` 按调用时语言显示一次原版提示。传入本地化键后，切换语言会刷新信号提示、输入占位符、打开的弹窗和分页内容，保留当前输入与回调。

见[场景说明](Examples/StandardControls.md)和[示例代码](Examples/StandardControlsExample.cs)。

## 功能：声明式网格布局

每个子节点都要用 `.At(row, col)` 指定从零开始的位置。`.Span(rowSpan, colSpan)` 默认占一个格子。`.Margin(...)` 设置外边距，`.Padding(...)` 设置内边距，均可传单值、水平与垂直两值，或按左上右下传四值。重复设置取最后一次。`.Name(...)` 指定构建时使用的名称。`.OnBuilt(...)` 可多次订阅，网格在子节点构建前传入容器，控件节点创建后传入对应类型的控件。

```csharp
var root = GridDsl.Grid(
    rows: [GridDsl.Px(72f), GridDsl.Fr(1f)],
    cols: [GridDsl.Fr(1f)],
    rowGap: 16f,
    children:
    [
        GridDsl.TextNode("Title", fontSize: 20).At(0, 0),
        GridDsl.ContentCard().At(1, 0).Span(1, 1).Margin(4f).Padding(8f).Name("body")
    ]);
```

用 `window.Content` 放置普通窗口的控件和网格。内容区留出顶部 48 像素标题栏及左右和底部各 24 像素。`GridDsl.BuildLayout(window, parent, root)` 收到窗口本体时自动使用这个内容区，传入嵌套面板时按面板实际尺寸排布。`Ui.ColumnButton` 使用父容器宽度。

表单可直接用 `GridDsl.CheckBoxNode(option, label)`、`SliderNode(option, values)`、`LabeledSliderNode(option, label, mapper)` 和 `LabeledComboBoxNode(option, label, items)`。`InputFieldNode(option)` 在提交时写回字符串，`NumberFieldNode(value, min, max)` 可在 `OnBuilt` 里订阅输入框的 `OnEndEdit`。输入框高 30 像素，建议为表单预留至少 30 像素行高。按钮和下拉框使用分配的格高。

用 `GridDsl.Px` 和 `GridDsl.Fr` 定义轨道。轨道数值和边距必须为非负有限值，无效行列间隙按零处理。缺少位置、越界单元格、非正或越界跨度会在索引前被拒绝。单个文字和按钮用 `TextNode`、`ButtonNode`。其他控件可用 `GridDsl.Node((_, row) => Ui.CheckBox(row, 0, 20, enabled)).At(0, 0)` 放入网格。详见[窗口示例](Examples/WindowScaffoldExample.cs)。

## 克隆原版按钮

模板必须同时带有 `UIButton` 和 `UnityEngine.UI.Button`。

```csharp
var button = template.Clone(parent, "example.copy", "example.title", Copy, "example.tooltip");
button.SetText("example.copy.label");
```

`Clone` 清理副本中继承的点击监听、事件接收器、数据和 `Localizer`，保留模板状态。`titleKey`、`tooltipKey` 仅用于提示，标签保留模板原文。`SetText(textKey)` 翻译标签并更新已有的 `Localizer`，找不到翻译时回退到原文。副本不再自动刷新标签，调用方负责重新设值、定位和销毁。

用 `button.BindTooltip(refresh, richTitle: true)` 在绑定和鼠标移入时更新该按钮的 `tips.tipTitle` 与 `tips.tipText`。首次刷新成功后才替换回调；刷新抛错时保留旧绑定。富文本标题在测量前生效，复用普通提示时恢复原设置。按钮销毁时一同释放。


## 分页列表和卡片浏览器

列表和浏览器都自带本地化分页按钮。通过 `list.PageIndex`、`list.PageCount` 或 `browser.List` 读取分页位置。用 `PageFormat` 调整页码文本，详见[分页指南](Paging/README.md)。

末尾可选的 `configure` 回调可设置 `ObjectName`、`PageSize` 和 `EmptyText`。卡片浏览器还可设置 `ListWidth`、`HeaderHeight` 和 `FooterHeight`，页眉和页脚高度默认均为零。

- `Ui.PagedList<T>(parent, left, top, width, height, keySelector, bind, configure)`：创建固定数量的槽位，只渲染当前页。`bind(index, item, slot)` 把条目写入 `UiPagedSlot`（`Title`、`Subtitle`、`Status`、`Icon`、`Progress`）。`Refresh(items)` 渲染快照，之后可读取 `SelectedKey`、`SelectedIndex` 和 `IsEmpty`。
- `Ui.CardBrowser<T>(parent, left, top, width, height, keySelector, bindList, bindDetail, configure)`：左侧分页列表加右侧滚动详情，`bindDetail(item, detail)` 写入 `detail.Title` 与 `detail.Body`，选中键变化时自动重排高度并把详情滚回顶部。

运行时行为：

- 稳定键选中：选中态记录条目 `keySelector` 返回的键。刷新后条目重排仍跟随原条目；选中键消失或越界时回到第一页首项；空列表清空选中并显示空态。
- 控件回调与校验：`UiPagedList<T>.Refresh` 自动改选（空到非空、选中项消失、变为空）以及跨页 `Select` / `SelectIndex` / `SelectSlot` 都会在渲染后触发 `SelectionChanged`；创建列表时 `width`、`height` 必须为有限正数，`RefreshInterval` 拒绝 `NaN` / `Infinity`，零或负间隔仅停止自动拉取，不影响手动刷新。
- 条目减少时，控件将越界页码收回到最后一页并隐藏多余槽位。
- 槽位复用：槽位节点只在创建时建立一次，翻页只改绑可见槽位；隐藏槽位重新出现时按完整下标重绑。
- 可选增量刷新：设置 `Source` 与 `RefreshInterval`（秒）后，控件按间隔拉取快照；提供 `VersionSelector` 时，键和版本都未变化的槽位与详情跳过绑定。未提供版本选择器时每次刷新保守重绑，文本写入仍按字符串比较去重。
- 滚轮事件只交给指针命中的前景区域。遮罩须能接收射线，嵌套的 `ScrollRect` 优先滚动。输入框编辑期间暂停滚轮翻页。列表可用 `WheelPaging` 关闭。
- 详情回顶：`UiCardBrowser<T>` 在选中键变化时调用 `ScrollToTop`；同一选中项的版本更新只重排高度，不复位阅读位置。
- 卡片边界：`Ui.CardBrowser<T>` 要求 `left`、`top`、`width`、`height`、`listWidth` 为有限数且尺寸为正，并要求 `listWidth + 16 < width`；详情卡片从 `listWidth + 16` 开始，宽度为 `width - listWidth - 16`。`Invalidate` 或替换 `VersionSelector` 会强制重绑详情，但同一选中键保持滚动位置；同键版本更新也只重排高度。`bindDetail` 抛错时不提交本次详情状态，下一次刷新会在同一版本重试；`bindDetail` 内重入切换选中项时以较新的选中为准，外层绑定不会覆盖新状态或重复回顶。空态下修改 `EmptyText` 会立即重新测量空态正文高度。内建详情由列表渲染后的 `AfterRender` 钩子驱动，与外部 `SelectionChanged` 回调分开核对。
- 热路径：每帧检查只读 `Time.unscaledTime`、`Input.mouseScrollDelta` 与布尔状态，不产生字符串拼接、LINQ 或新集合；页码文本、按钮状态、文本内容和描边都在值变化时才写入。

用 `browser.SelectionChanged += key => ...` 监听选中变化。完整示例见 [分页卡片浏览](Examples/PagedCardBrowser.md)。

## 这个模块不负责什么

- 不注册具体页面。
- 不决定页面出现在游戏哪个入口。
- 不负责物品、配方、图标或选择器内容。
- 不保存窗口业务状态。
- 不处理模组自己的解锁条件、分类、任务、市场或其他业务导航。
- 不替代 `Tabs`、`PickerSurfaces`、`ErrorWindow` 等已经有明确归属的能力或系统。
