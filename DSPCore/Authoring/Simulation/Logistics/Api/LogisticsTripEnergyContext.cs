namespace DSPCore;

/// <summary>接收单次星际运输的能量消耗上下文。 Receives the energy cost context of one interstellar trip.</summary>
public struct LogisticsTripEnergyContext
{
    /// <summary>创建指定航程的能量上下文并默认倍率为 1。 Creates the trip energy context with a neutral multiplier of 1.</summary>
    /// <param name="station">发起运输的站点。Station that dispatches the trip.</param>
    /// <param name="tripDistance">航程距离。Trip distance.</param>
    /// <param name="maxSpeed">本 Tick 巡航速度。Sail speed for this tick.</param>
    /// <param name="canWarp">是否允许曲速。Whether warp is allowed.</param>
    /// <param name="baseEnergyCost">原版计算出的能量消耗。Vanilla computed energy cost.</param>
    internal LogisticsTripEnergyContext(StationComponent? station, double tripDistance, float maxSpeed, bool canWarp, long baseEnergyCost)
    {
        Station = station;
        TripDistance = tripDistance;
        MaxSpeed = maxSpeed;
        CanWarp = canWarp;
        BaseEnergyCost = baseEnergyCost;
        EnergyMultiplier = 1.0;
    }

    /// <summary>发起运输的站点，测试中可为空。Station that dispatches the trip, may be null in tests.</summary>
    public StationComponent? Station { get; }

    /// <summary>航程距离。Trip distance.</summary>
    public double TripDistance { get; }

    /// <summary>本 Tick 巡航速度。Sail speed for this tick.</summary>
    public float MaxSpeed { get; }

    /// <summary>是否允许曲速。Whether warp is allowed.</summary>
    public bool CanWarp { get; }

    /// <summary>原版计算出的能量消耗。Vanilla computed energy cost.</summary>
    public long BaseEnergyCost { get; }

    /// <summary>叠加到原版消耗上的倍率，初始为 1。Multiplier composed onto the vanilla cost, initially 1.</summary>
    public double EnergyMultiplier { get; set; }
}
