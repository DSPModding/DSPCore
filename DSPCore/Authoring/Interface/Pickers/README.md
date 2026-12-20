# 物品、配方和信号选择器

在主线程的 UI 回调里使用已绑定的模组上下文。DSPCore 负责打开原版弹窗、过滤网格和处理取消，无需各模组分别给选择器打补丁。

| 入口 | 回调结果 |
| --- | --- |
| `mod.PickItem()` | `ItemProto?` |
| `mod.PickRecipe()` | `RecipeProto?` |
| `mod.PickSignal()` | 原版编码信号 ID（`int?`），包括物品、配方等图标。原版返回的 0 转为 `null`。 |

```csharp
var handle = mod.PickItem()
    .Anchor(button)
    .Position(new Vector2(50f, 350f))
    .InitialTab("machines")
    .ShowLocked()
    .Draggable()
    .Filter(item => item.ID >= 9000)
    .OnSelected(item => { if (item != null) selectedItemId = item.ID; })
    .OpenCancelable();
```

## 配置与打开

- `Position(Vector2)` 接受相对于弹窗父节点的有限坐标。无论调用顺序如何，显式坐标优先于 `Anchor(Component)`。省略坐标时用锚点位置，均省略时用原点。
- `InitialTab(1)` 和 `InitialTab(2)` 选择原版分页，信号选择器会切到对应的物品图标页。其他数字抛异常。字符串优先匹配本模组分页，再按唯一 ID 查找，找不到时保留默认页。多次设置以最后一次为准。
- `ShowLocked()` 包含未解锁的物品和配方，仍应用机器限制和过滤条件。信号图标沿用原版的可见性，不受解锁状态限制。`Draggable()` 允许左键拖动。两项默认关闭，可传入 false 关闭。
- `Filter(...)` 在网格刷新和返回结果时各做检查。异常按调用方模组记录。结果被过滤、取消、界面未就绪或已占用时，`OnSelected(...)` 收到一次 `null`。已占用时原会话不受影响。
- `Open()` 立即打开，`OpenCancelable()` 还会返回 `PickerHandle`。在 UI 线程调用 `handle.Cancel()` 只结束本次调用。关闭回调内重开同类选择器时会等到下一次更新，等待期间也能取消。
- 锚点最近的 `UiWindow` 或画布顶层子节点是归属窗口。窗口关闭或锚点失活时自动关闭弹窗并释放过滤器。无锚点时可用原版交互或句柄关闭。界面销毁时会释放待处理的句柄。

## 原版界面

用 `mod.AddTab(...)` 注册分页，用 `GridIndexes.From(...)` 写入原生 `GridIndex`。DSPCore 从网格数据计算尺寸，同步扩容数组、缓冲区、材质、鼠标命中和可见区域，重复格子顺延到空位。原版物品、配方、信号和标签图标选择器及复用这些界面的窗口均受益，独立的第三方选择器仍需专门适配。

## 战利品过滤器与制造器窗口

- `UILootFilter` 的自定义页面使用负数分类类型（`-TabSlot.Value`）附加在原有 0/1/2 按钮之后，避免和原版拾取/掉落分支冲突；负数分类沿用 8 行拾取布局和提示框分支。
- 自定义战利品页面按 `GridIndex` 所在页面扫描物品，沿用解锁与 `UILootFilter.showAll` 过滤，并同步扩容 `indexArray`、`stateArray`、`protoArray`、对应 `ComputeBuffer`、图标尺寸、`_Grid`/`_Rect` 材质参数和鼠标命中格。
- `UIReplicatorWindow` 的自定义配方页面使用正数 `TabSlot.Value` 作为 `currentType`，刷新时按 `GridIndex` 扫描已解锁配方（沙盒直取模式忽略解锁），并同步扩容配方索引/状态数组、`ComputeBuffer`、材质参数、选区定位、鼠标命中和选中配方定位。
- 制造器配方区和拾取筛选器会根据物品和配方的 `GridIndex` 扩展到 15 至 17 列。制造队列保留原来的 14 格。物品、配方、信号和信号标签选择器按各自内容计算列数。

## 下拉浮层与提示框置顶

- 在滚动区域内，DSPCore 创建的 `UiComboBox` 会将下拉列表临时移至最近的 `ScrollRect` 外层，输入控件留在原位。没有滚动容器时，列表提升到最近画布的顶层。
- 关闭时立即恢复，禁用时延至下次更新恢复。已重开的列表保持展开，控件销毁后释放列表。恢复内容包括原父节点、兄弟序号、锚点、轴心、位置、尺寸、偏移和缩放。
- `UIButtonTip` 和 `UIItemTip` 每次 `SetTip` 后，把提示框所在的画布子层移到同级末尾，避免被后创建的自定义窗口遮挡。
- 浮层节点按宿主复用；浮层只在展开和关闭时创建或查找，不在每帧路径上分配。

示例见 `Examples/PickerSelection.md`。
