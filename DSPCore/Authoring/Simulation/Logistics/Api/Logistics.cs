using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>物流运输船速度与航程能耗的短入口。 Short entry point for logistics ship speed and trip energy tuning.</summary>
public static class Logistics
{
    /// <summary>注册运输船速度修饰器，可调整每艘船的巡航速度、曲速速度和越界限制。 Registers a ship speed modifier that can adjust sail speed, warp speed, and boundary clamping per ship.</summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="modifier">上下文修饰回调。Context modifier callback.</param>
    /// <param name="priority">数值越大越先执行。Higher values run first.</param>
    /// <param name="clampBoundaryOvershoot">是否按剩余边界距离限制单 Tick 位移。Whether to clamp per-tick displacement to the remaining boundary distance.</param>
    /// <param name="isEnabled">可选启用条件，刷新时求值。Optional enabled condition evaluated on refresh.</param>
    /// <returns>释放后移除该修饰器的句柄。Handle that removes the modifier when disposed.</returns>
    public static IDisposable RegisterLogisticsShipModifier(
        this ModContext mod,
        string id,
        LogisticsShipSpeedModifier modifier,
        int priority = 0,
        bool clampBoundaryOvershoot = false,
        Func<bool>? isEnabled = null) =>
        LogisticsRuntime.Registry.RegisterShipModifier(id, mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), modifier, priority, clampBoundaryOvershoot, isEnabled);

    /// <summary>注册航程能量修饰器，按倍率组合原版能量消耗。 Registers a trip energy modifier that composes onto the vanilla energy cost by multiplier.</summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="modifier">上下文修饰回调。Context modifier callback.</param>
    /// <param name="priority">数值越大越先执行。Higher values run first.</param>
    /// <param name="isEnabled">可选启用条件，刷新时求值。Optional enabled condition evaluated on refresh.</param>
    /// <returns>释放后移除该修饰器的句柄。Handle that removes the modifier when disposed.</returns>
    public static IDisposable RegisterLogisticsTripEnergyModifier(
        this ModContext mod,
        string id,
        LogisticsTripEnergyModifier modifier,
        int priority = 0,
        Func<bool>? isEnabled = null) =>
        LogisticsRuntime.Registry.RegisterTripEnergyModifier(id, mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), modifier, priority, isEnabled);

    /// <summary>重新求值启用条件并刷新生效顺序。 Re-evaluates enabled conditions and refreshes effective order.</summary>
    public static void Refresh() => LogisticsRuntime.Registry.Refresh();

    /// <summary>返回按生效顺序排列的修饰器描述行。 Returns modifier description lines in effective order.</summary>
    public static IReadOnlyList<string> Describe() => LogisticsRuntime.Registry.Describe();
}
