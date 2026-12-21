# 运输船速度与能耗示例

演示在 `Awake` 中注册一个按优先级执行的速度修饰器和一个耗电倍率修饰器，并在卸载时释放句柄。

## 关键点

- `mod.RegisterLogisticsShipModifier` 返回的句柄用 `using` 或字段保存后释放。
- 在 `SailSpeed` 与 `WarpSpeed` 上叠加倍率，保留先执行的修饰器效果。每艘船从本步的原版基准速度开始计算。
- `options => options.ClampBoundaryOvershoot = true` 会在高速时限制单 Tick 位移，防止越过目标边界。
- 动态开关变化后调用 `mod.RefreshLogistics()`。

参见[示例代码](LogisticsTuningExample.cs)。
