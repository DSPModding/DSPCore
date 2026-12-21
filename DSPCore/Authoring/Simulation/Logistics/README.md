# 物流运输船修饰

本能力允许模组在站内运输船 Tick 中逐船调整巡航速度与曲速速度，并在航程能量计算后叠加倍率。

[运输船示例](Examples/LogisticsTuning.md)演示如何在插件载入时注册、卸载时释放。`mod.RegisterLogisticsShipModifier(...)` 和 `mod.RegisterLogisticsTripEnergyModifier(...)` 分别注册速度和能耗修饰器，自动使用当前模组身份。回调可能在模拟线程运行，请避免分配、调用界面或修改注册表。`ShipIndex` 是当前站点 `workShipDatas` 的数组下标，运输船返航后会重新排列。

## 适用时机

需要为运输船提供速度加成、曲速调整、按站点或舰船序号区分效果，或调整单次星际运输的耗电时使用。纯客户端视觉模组不需要调用本能力。

启用条件在注册表锁外求值。求值期间发生的注册、替换和移除由当前刷新合并，完成前模拟线程仍使用上一次完整快照。条件应当能稳定返回，避免每次求值都生成新注册。

## 关键参数

- `id`：同一模组内同 ID 的注册会覆盖旧条目，释放旧句柄不会移除新条目。
- `Priority`：数值越大越先执行，相同优先级按 `ownerModGuid`、`id` 排序。
- `ClampBoundaryOvershoot`：开启后，在位移积分前按剩余边界距离限制单 Tick 位移，避免高速度直接越过目标边界。
- `IsEnabled`：在注册、移除或调用 `mod.RefreshLogistics()` 时求值，返回 false 的修饰器不参与生效顺序。

## 运行时行为

`StationComponent.InternalTickRemote` 的运输船循环入口在存在速度修饰器时逐船调用修饰器，每艘船都从本 Tick 原版速度起算，修改后的巡航速度与曲速速度只在本船的该次循环中使用。没有速度修饰器时补丁在循环入口直接旁路。`StationComponent.CalcTripEnergyCost` 的后缀在存在能量修饰器时把原版消耗乘以组合后的倍率并取整，没有修饰器时保持原版结果。

## 常见误用

- 把 `EnergyMultiplier` 当作固定值直接赋值会覆盖前面优先级的倍率，叠加时应在当前值上乘加。
- 每帧修改 `IsEnabled` 依赖的状态后忘记调用 `mod.RefreshLogistics()`，修饰器不会重新求值。
- 曲速速度低于巡航速度加 1 时原版不会启用曲速，调整 `WarpSpeed` 时需要同时考虑 `SailSpeed`。

## 传送带入口与末端

在模拟逻辑中调用 `path.TryPutAtHead(itemId, stack, inc)` 放入整组货物，入口被占用时返回 `false`。用 `path.TakeAtRear(out var count, out var inc, filter)` 取货，`filter` 为 0 时接受任意物品。返回物品编号，失败时编号、数量与总增产点数均为 0。两者沿用原版缓冲区锁，不负责联机同步。
