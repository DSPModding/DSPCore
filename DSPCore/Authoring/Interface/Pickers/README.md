# 选择器请求

需要立即定位窗口时，在主线程用 `mod.OpenItemPicker(position, onReturn, showLocked: showLocked)` 或 `mod.OpenRecipePicker(position, onReturn, filter)`。配方过滤在解锁判断之后执行，原始回调可用于识别自己的窗口。窗口已打开时新请求收到空结果。

Pickers 模块让模组从自己的 UI 或流程中请求打开原版物品、配方或信号选择器，并通过回调拿到玩家选择结果。

它不负责物品/配方的注册位置模型。作者注册物品或配方时仍应使用 `GridIndex`；需要新页面时先通过 Tabs 取得 `TabSlot`。

## 这个模块带来什么便利

- 你不需要自己处理 `UIItemPicker`、`UIRecipePicker`、`UISignalPicker` 的弹窗调用差异。
- 选择请求进入 DSPCore 队列，在 UI update 时统一消费，减少在错误 UI 时机直接打开窗口的风险。
- 结果过滤、异常捕获和失败时回调 `null` 由 DSPCore 统一处理。
- 同一套 `PickerRequest` 能表达物品、配方和信号三类选择。
- 物品、配方和信号 picker 的实时网格会应用请求过滤，并对重复 `GridIndex` 自动寻找后续空格，避免后注册内容覆盖前一个入口。
- 选择器行列数会从最终 `GridIndex` 汇总结果中推导；DSPCore 会同步扩展数组、材质、鼠标命中和可见内容尺寸。

## 功能：打开一次选择器

```csharp
mod.QueuePicker(
    kind: PickerKind.Item,
    filter: value => value is ItemProto item && item.ID > 0,
    showLocked: false,
    showAll: false,
    onReturn: value => { /* handle item, recipe, signal id, or null */ });
```

`Kind` 决定打开物品、配方或信号选择器。`OnReturn` 可能收到 `ItemProto`、`RecipeProto`、信号 ID，或者 `null`。

## 调用后 DSPCore 会怎么处理

- `Pickers.Open(...)` 会把请求加入队列，而不是立即打开 UI；传入 null 请求会抛出 `ArgumentNullException`。
- `Pickers.OpenRecipe(...)` 传入 `filter: null` 时按无过滤打开配方选择器。
- 运行时 update 会消费当前队列并逐个打开选择器。
- 物品选择器会根据 `ShowAll` 或 `ShowLocked` 设置 `UIItemPicker.showAll`。
- 物品、配方和信号选择器刷新网格时会应用 `Filter`；返回值如果仍不满足 `Filter`，DSPCore 会调用 `OnReturn(null)`。
- 原版 `UIItemPicker`、`UIRecipePicker`、`UISignalPicker` 和 `UISignalTagPicker` 会获得重复 `GridIndex` 兜底和动态行列扩容；蓝图图标、描述图标和智能输入框图标等复用原版 signal/tag picker 的界面会受益。
- 打开或回调过程中发生异常时，DSPCore 会记录到 Errors，并调用 `OnReturn(null)`。

## 这个模块不负责什么

- 不分配 `TabSlot`；页面注册属于 Tabs。
- 不设置 `GridIndex`；物品/配方格子属于 ProtoRegistration 和对应 Proto 对象。
- 不保证 `OnReturn` 一定非空；取消、过滤失败或异常都会返回 null。
- 不提供自定义选择器 UI；当前使用原版 picker 弹窗。
- 不按 GenesisBook、OrbitalRing、FE 等插件 GUID 做 signal/tag picker 跳过注入；DSPCore 统一覆盖原版 picker surface。
- 不直接适配接管 UI 后自建且不复用原版 picker 的界面；这些第三方自建界面需要单独 runtime adapter。
- 不接受模组显式声明 picker 行数或列数；行列数由运行时扫描已注册 `GridIndex` 后自动计算。

## 示例

- `Examples/PickerRequest.md`
- `Examples/PickerRequestExample.cs`

## 战利品过滤器与制造器窗口

- `UILootFilter` 的自定义页面使用负数分类类型（`-TabSlot.Value`）附加在原有 0/1/2 按钮之后，避免和原版拾取/掉落分支冲突；负数分类沿用 8 行拾取布局和提示框分支。
- 自定义战利品页面按 `GridIndex` 所在页面扫描物品，沿用解锁与 `UILootFilter.showAll` 过滤，并同步扩容 `indexArray`、`stateArray`、`protoArray`、对应 `ComputeBuffer`、图标尺寸、`_Grid`/`_Rect` 材质参数和鼠标命中格。
- `UIReplicatorWindow` 的自定义配方页面使用正数 `TabSlot.Value` 作为 `currentType`，刷新时按 `GridIndex` 扫描已解锁配方（沙盒直取模式忽略解锁），并同步扩容配方索引/状态数组、`ComputeBuffer`、材质参数、选区定位、鼠标命中和选中配方定位。
- 制造器配方区和拾取筛选器会根据物品和配方的 `GridIndex` 扩展到 15 至 17 列。制造队列保留原来的 14 格。物品、配方、信号和信号标签选择器按各自内容计算列数。
- `mod.OpenItemPicker(position, onReturn, filter, showLocked)` 支持传入自定义物品过滤谓词 `Func<ItemProto, bool>`，会在 `UIItemPicker.RefreshIcons` 中自动过滤并在选择器关闭时清理，无需再为筛选物品单独挂接 `UIItemPicker` 补丁。

## 模组上下文选择器

在 `ModContext` 上使用 `PickItem()` 或 `PickRecipe()` 可以链式配置一次选择器调用，不再手写位置、过滤和回调包装。

```csharp
var handle = context.PickItem()
    .Anchor(triggerButton)
    .ShowAll()
    .Draggable()
    .InitialTab("items")
    .Filter(item => item.ID >= 9000)
    .OnSelected(item => { /* 取消或失败时收到 null */ })
    .OpenCancelable();
```

### 调用后 DSPCore 会怎么处理

- `Anchor(Component)` 提供弹窗位置，归属窗口的判定见下文。
- `InitialTab(string)` 通过已注册分页 ID 解析 `TabSlot.Value` 作为 picker 初始分页；未注册的 ID 按默认分页打开，不报错。
- `Filter(Func<T, bool>)` 与旧入口一样在网格刷新时过滤，并在结果返回时再兜底检查一次。
- `OnSelected(Action<T?>)` 在选择完成、关闭、取消、归属失效或异常时都会收到一次回调，取消类情况收到 `null`。
- `InitialTab(1)` 和 `InitialTab(2)` 指向原版页，其他数字抛出异常。多次设置以最后一次为准。字符串 ID 优先匹配本模组，再按全局唯一 ID 查找。
- `ShowAll()` 在当前页包含未解锁项，仍检查格子有效性、作者筛选和机器限制。`Draggable()` 允许左键拖动本次弹窗。两项默认关闭，可传 `false` 关闭。
- `Open()` 立即打开，`OpenCancelable()` 还返回本次调用的句柄。UI 线程调用 `handle.Cancel()` 会收到一次空结果。已结束或过期的句柄无效。在关闭回调中请求重开会延迟至下一次更新，在此之前也可取消。
- 选择器未初始化或已被占用时，新调用收到空结果，原会话保持不变。

### 归属与生命周期

- 锚点最近的 `UiWindow` 是归属窗口；没有时使用画布下的顶层节点。归属窗口被销毁或失活时销毁会话并关闭 picker，同时清掉 DSPCore 的过滤请求。
- 归属窗口切换分页（锚定控件失活而归属窗口仍存活）时取消会话并关闭 picker。
- 归属检查只在存在活跃会话时每帧执行，稳态路径不分配。
- 不传 `Anchor` 时只按 picker 自身关闭流程结束会话。

### 不负责什么

- 不分配分页或格子；`InitialTab(string)` 只读取 `Tabs` 已注册的槽位。
- 不接管原版 picker 的 Esc、点击外部关闭等既有交互；这些情况按普通关闭处理，回调收到 `null`。
- 旧入口 `Pickers.OpenItem`、`Pickers.OpenRecipe`、`Pickers.Open(PickerRequest)` 与 `Pickers.GetAll()` 保持原有行为。

## 下拉浮层与提示框置顶

- 在滚动区域内，DSPCore 创建的 `UiComboBox` 会将下拉列表临时移至最近的 `ScrollRect` 外层，输入控件留在原位。没有滚动容器时，列表提升到最近画布的顶层。
- 关闭时立即恢复，禁用时延至下次更新恢复。已重开的列表保持展开，控件销毁后释放列表。恢复内容包括原父节点、兄弟序号、锚点、轴心、位置、尺寸、偏移和缩放。
- `UIButtonTip` 和 `UIItemTip` 每次 `SetTip` 后，把提示框所在的画布子层移到同级末尾，避免被后创建的自定义窗口遮挡。
- 浮层节点按宿主复用；浮层只在展开和关闭时创建或查找，不在每帧路径上分配。

示例见 `Examples/PickerSelection.md`。
