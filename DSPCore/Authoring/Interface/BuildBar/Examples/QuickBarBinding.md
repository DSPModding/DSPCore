# QuickBarBinding

本场景用于把已有物品绑定到快捷建造栏槽位。

## 适用时机

- 你的功能已经创建或拿到了 `ItemProto`，且需要按原版分类自动排布。
- 仅需选择原版分类时，在加载结束前调用 `mod.RegisterBuildBarItem(category: 3, item: itemProto)`。同分类同模组每 10 件拆组，余数连续，加载完成后不因解锁重排。
- 需要固定位置时，用 `mod.BindBuildBar(new BuildBarSlot(category, row, index), itemId, conflictPolicy)` 指定分类、行和列。

创建新物品时直接在构建器调用 `.BuildBar(3)` 按分类排布，或用 `.BuildBar(category, row, index, conflictPolicy)` 指定固定槽位。已有物品用 `mod.RegisterBuildBarItem(3, item)` 或 `mod.BindBuildBar(...)`。

## 关键参数

- `category`：建造栏分类，从 1 开始。
- `row`：建造栏行，从 1 开始；`row = 1` 是原版行，`row > 1` 是 DSPCore 扩展行。
- `index`：按钮位置，从 1 开始。
- `itemId` 或 `ItemProto`：要绑定的物品。
- `conflictPolicy`：遇到已有作者默认绑定时的策略；默认保留已有绑定，只有传 `BuildBarConflictPolicy.ReplaceExisting` 才覆盖。

`mod.BindBuildBar` 返回 `true` 表示写入空槽位、相同物品重复绑定或显式替换成功；返回 `false` 表示参数非法或槽位已有其他作者默认绑定且本次未覆盖。失败时 DSPCore 记录 `buildbar.bind.failed` 诊断，包含槽位、状态、请求物品编号和已有物品编号。

玩家覆盖和绑定查询保留为 DSPCore 内部能力。原版建造栏的重绑交互会写入覆盖层；玩家功能全部保留在底层，但不作为作者公开接口。

## 运行时前提

物品 Proto 应先由 Proto 功能块注册。BuildBar 只负责槽位绑定，不创建物品、图标、配方或本地化。

玩家覆盖层是 DSPCore 自有 `.dspcore` 存档数据。当前存档没有 DSPCore BuildBar 数据时，DSPCore 会从 RebindBuildBar 的 `RebindBuildBar/CustomBarBind.cfg` 导入原版第 1 行配置；不会接管 RebindBuildBar 自己的重绑 UI、快捷键或后续配置写回。

## 常见误用

- 不要把 Proto 创建逻辑放进 BuildBar。
- 已有物品需要固定位置时，使用 `mod.BindBuildBar(...)`；新物品编号尚未分配时，使用构建器的 `.BuildBar(category, row, index, conflictPolicy)`，不要传入非正数 `itemId`。
- 需要覆盖已有作者默认绑定时，显式传 `BuildBarConflictPolicy.ReplaceExisting`；默认策略保留已有绑定并记录诊断。
- 不要把玩家覆盖或绑定查询当作作者公开 API；它们仅由 DSPCore 运行时、热键交互和存档逻辑使用。

代码示例见 `QuickBarBindingExample.cs`。
