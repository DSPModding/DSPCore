namespace DSPCore;

/// <summary>接收站内单个运输船的航行速度上下文。 Receives the flight speed context of one logistics ship in a station tick.</summary>
public struct LogisticsShipSpeedContext
{
    /// <summary>创建指定运输船的速度上下文。 Creates the speed context for the specified ship.</summary>
    /// <param name="station">当前站点，测试中可为空。Current station, may be null in tests.</param>
    /// <param name="shipIndex">本次 Tick 的运输船序号。Ship ordinal in this tick.</param>
    /// <param name="baseSailSpeed">本 Tick 原版巡航速度。Vanilla sail speed for this tick.</param>
    /// <param name="baseWarpSpeed">本 Tick 原版曲速速度。Vanilla warp speed for this tick.</param>
    internal LogisticsShipSpeedContext(StationComponent? station, int shipIndex, float baseSailSpeed, float baseWarpSpeed)
    {
        Station = station;
        ShipIndex = shipIndex;
        BaseSailSpeed = baseSailSpeed;
        BaseWarpSpeed = baseWarpSpeed;
        SailSpeed = baseSailSpeed;
        WarpSpeed = baseWarpSpeed;
        ClampBoundaryOvershoot = false;
    }

    /// <summary>当前站点组件。Current station component.</summary>
    public StationComponent? Station { get; }

    /// <summary>本次 Tick 的运输船序号。Ship ordinal in this tick.</summary>
    public int ShipIndex { get; }

    /// <summary>本 Tick 原版巡航速度。Vanilla sail speed for this tick.</summary>
    public float BaseSailSpeed { get; }

    /// <summary>本 Tick 原版曲速速度。Vanilla warp speed for this tick.</summary>
    public float BaseWarpSpeed { get; }

    /// <summary>当前生效的巡航速度，可被修饰器读写。Effective sail speed, readable and writable by modifiers.</summary>
    public float SailSpeed { get; set; }

    /// <summary>当前生效的曲速速度，可被修饰器读写。Effective warp speed, readable and writable by modifiers.</summary>
    public float WarpSpeed { get; set; }

    /// <summary>启用后按剩余边界距离限制单 Tick 位移以避免越界。When enabled, limits per-tick displacement to the remaining boundary distance to avoid overshoot.</summary>
    public bool ClampBoundaryOvershoot { get; set; }
}
