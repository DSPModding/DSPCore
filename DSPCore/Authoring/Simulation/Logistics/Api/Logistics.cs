using System;
using System.Collections.Generic;

namespace DSPCore;

public static partial class GameExtensions
{
    /// <summary>向传送带入口放入一组物品和总增产点数，失败时不修改传送带。Places one stack and its total spray points at the belt head, leaving it unchanged on failure.</summary>
    public static bool TryPutAtHead(this CargoPath path, int itemId, byte stack, byte inc = 0)
    {
        if (itemId <= 0 || itemId >= 12000 || stack == 0 || path?.buffer == null || path.cargoContainer == null) return false;
        lock (path.buffer)
            return path.pathLength >= 10 && path.pathLength <= path.buffer.Length && path.TryInsertItemAtHead(itemId, stack, inc);
    }

    /// <summary>从传送带末端取出匹配的一组货物，未取到时物品编号、数量和增产点数均为零。Takes one matching stack from the belt end, returning zero for item ID, count and spray points on failure.</summary>
    public static int TakeAtRear(this CargoPath path, out byte stack, out byte inc, int filter = 0)
    {
        stack = inc = 0;
        if (filter < 0 || filter >= 12000 || path?.buffer == null || path.cargoContainer?.cargoPool == null) return 0;
        lock (path.buffer)
        {
            int center = path.pathLength - 6;
            int index = RecipeSlotRuntime.CargoIndex(path.buffer, path.pathLength, center, path.cargoContainer.cargoPool.Length);
            if (index < 0) return 0;
            int item = path.cargoContainer.cargoPool[index].item;
            if (item <= 0 || (filter != 0 && item != filter)) return 0;
            return path.TryPickItem(center, 1, filter, out stack, out inc);
        }
    }

}

public static partial class ModExtensions
{
    /// <summary>注册运输船速度修饰器，可调整每艘船的巡航速度、曲速速度和越界限制。 Registers a ship speed modifier that can adjust sail speed, warp speed, and boundary clamping per ship.</summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="modifier">上下文修饰回调。Context modifier callback.</param>
    /// <param name="configure">配置优先级、生效条件和位移限制。Configures priority, activation and boundary clamping.</param>
    /// <returns>释放后移除该修饰器的句柄。Handle that removes the modifier when disposed.</returns>
    public static IDisposable RegisterLogisticsShipModifier(
        this ModContext mod,
        string id,
        LogisticsModifier<LogisticsShipSpeedContext> modifier,
        Action<LogisticsShipOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var options = new LogisticsShipOptions();
        configure?.Invoke(options);
        return LogisticsRuntime.Registry.RegisterShipModifier(id, mod.Guid, modifier, options.Priority, options.ClampBoundaryOvershoot, options.IsEnabled);
    }

    /// <summary>注册航程能量修饰器，按倍率组合原版能量消耗。 Registers a trip energy modifier that composes onto the vanilla energy cost by multiplier.</summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="modifier">上下文修饰回调。Context modifier callback.</param>
    /// <param name="configure">配置优先级和生效条件。Configures priority and activation.</param>
    /// <returns>释放后移除该修饰器的句柄。Handle that removes the modifier when disposed.</returns>
    public static IDisposable RegisterLogisticsTripEnergyModifier(
        this ModContext mod,
        string id,
        LogisticsModifier<LogisticsTripEnergyContext> modifier,
        Action<ModifierOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var options = new ModifierOptions();
        configure?.Invoke(options);
        return LogisticsRuntime.Registry.RegisterTripEnergyModifier(id, mod.Guid, modifier, options.Priority, options.IsEnabled);
    }

    /// <summary>重新求值启用条件并刷新生效顺序。 Re-evaluates enabled conditions and refreshes effective order.</summary>
    public static void RefreshLogistics(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        LogisticsRuntime.Registry.Refresh();
    }
}

internal static class Logistics
{
    /// <summary>返回按生效顺序排列的修饰器描述行。 Returns modifier description lines in effective order.</summary>
    internal static IReadOnlyList<string> Describe() => LogisticsRuntime.Registry.Describe();
}

/// <summary>配置物流或增产修饰器的优先级和生效条件。Configures priority and activation for logistics or proliferator modifiers.</summary>
public class ModifierOptions
{
    internal ModifierOptions() { }
    /// <summary>数值越大越先执行，默认为零。Higher priorities run first, defaulting to zero.</summary>
    public int Priority { get; set; }
    /// <summary>刷新时判断是否启用，默认启用。Evaluated on refresh and enabled by default.</summary>
    public Func<bool>? IsEnabled { get; set; }
}

/// <summary>设置运输船速度修饰器。Configures ship speed modifiers.</summary>
public sealed class LogisticsShipOptions : ModifierOptions
{
    internal LogisticsShipOptions() { }
    /// <summary>按剩余边界距离限制每步位移，默认关闭。Limits each step to the remaining boundary distance, disabled by default.</summary>
    public bool ClampBoundaryOvershoot { get; set; }
}
