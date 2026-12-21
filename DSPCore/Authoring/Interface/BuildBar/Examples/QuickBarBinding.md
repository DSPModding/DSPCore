# QuickBarBinding

本场景用于把已有物品绑定到快捷建造栏槽位。

## 适用时机

- 你的功能已经创建或拿到了 `ItemProto`。
- 仅需选择原版分类时，在加载结束前调用 `mod.RegisterBuildBarItem(category: 3, item: itemProto)`。同分类同模组每 10 件拆组，余数连续，加载完成后不因解锁重排。
- 需要固定位置时，另选 `ItemProto.BindBuildBar(...)` 指定分类、行和列。

创建新物品时直接在构建器调用 `.BuildBar(3)`。已有物品用 `mod.RegisterBuildBarItem(3, item)`。

Use `.BuildBar(3)` during item construction or `mod.RegisterBuildBarItem(3, item)` for an existing proto. Reserve explicit slots for a fixed layout.

## 关键参数

- `category`：建造栏分类，从 1 开始。
- `row`：建造栏行，从 1 开始；`row = 1` 是原版行，`row > 1` 是 DSPCore 扩展行。
- `index`：按钮位置，从 1 开始。
- `itemId` 或 `ItemProto`：要绑定的物品。
- `conflictPolicy`：遇到已有作者默认绑定时的策略；默认保留已有绑定，只有传 `BuildBarConflictPolicy.ReplaceExisting` 才覆盖。

玩家覆盖接口使用同一套 `category`、`row`、`index` 槽位模型。原版建造栏的重绑交互会写入这层覆盖；`itemId = 0` 表示玩家显式清空该槽位；`ClearPlayerOverride(...)` 才会删除覆盖，让槽位回到作者默认绑定。

## 运行时前提

物品 Proto 应先由 Proto 功能块注册。BuildBar 只负责槽位绑定，不创建物品、图标、配方或本地化。

玩家覆盖层是 DSPCore 自有 `.dspcore` 存档数据。当前存档没有 DSPCore BuildBar 数据时，DSPCore 会从 RebindBuildBar 的 `RebindBuildBar/CustomBarBind.cfg` 导入原版第 1 行配置；不会接管 RebindBuildBar 自己的重绑 UI、快捷键或后续配置写回。

## 常见误用

- 不要把 Proto 创建逻辑放进 BuildBar。
- 指定固定位置且调用方已经持有 `ItemProto` 时，优先使用 `ItemProto.BindBuildBar(...)`。
- 等待物品编号时用 `item.BindBuildBarWhenReady(slot)`。需要知道占用情况时用已分配编号的 `item.BindBuildBar(slot)`。
- 不要把 `SetPlayerOverride(...)` 当作作者默认布局；它用于玩家从原版建造栏或其他 UI 重绑槽位后的覆盖数据。

代码示例见 `QuickBarBindingExample.cs`。
