using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>标出生产过程支持的计算条件。 Identifies the settings a production process supports.</summary>
[Flags]
public enum ProductionMechanisms
{
    /// <summary>无需特殊条件。 No special settings are required.</summary>
    None = 0,
    /// <summary>支持喷涂加速。 Supports proliferator acceleration.</summary>
    ProliferatorSpeed = 1,
    /// <summary>支持喷涂增产。 Supports extra products.</summary>
    ProliferatorExtra = 2,
    /// <summary>使用当前 Cargo 表。 Uses the active Cargo tables.</summary>
    UsesStandardProliferator = 4,
    /// <summary>使用传送带通量。 Uses belt throughput.</summary>
    BeltThroughput = 8,
    /// <summary>使用采矿速度倍率。 Uses the mining speed multiplier.</summary>
    MiningSpeed = 16,
    /// <summary>存在内部回流。 Recirculates material internally.</summary>
    SelfLooping = 32
}

/// <summary>指定本次求值的喷涂模式。 Selects the spray mode for this evaluation.</summary>
public enum ProliferatorMode
{
    /// <summary>不喷涂。 Uses unsprayed inputs.</summary>
    None = 0,
    /// <summary>加速生产。 Accelerates production.</summary>
    Accelerate = 1,
    /// <summary>优先获得额外产出。 Requests extra products when supported.</summary>
    ExtraProducts = 2
}

/// <summary>描述一台机器的稳态计算条件。 Describes steady-state conditions for one machine.</summary>
/// <param name="ProliferatorLevel">原料有效点数。Effective spray points on the inputs.</param>
/// <param name="ProliferatorMode">喷涂模式。Spray mode.</param>
public readonly record struct ProductionEvalContext(int ProliferatorLevel, ProliferatorMode ProliferatorMode)
{
    /// <summary>按满速单层三级带和基础采矿速度初始化。Defaults to a full single-stack Mk.III belt and base mining speed.</summary>
    public ProductionEvalContext() : this(0, ProliferatorMode.None) { }

    /// <summary>含堆叠与回流的每分钟件数。Items per minute including stacks and recirculation.</summary>
    public double BeltItemsPerMinute { get; init; } = 1800;
    /// <summary>采矿速度倍率。Mining speed multiplier.</summary>
    public double MiningSpeedMultiplier { get; init; } = 1;
    /// <summary>相对建筑基础速度的倍率。Multiplier relative to the machine's base speed.</summary>
    public double? FactorySpeedMultiplier { get; init; }
    /// <summary>可选存档进度。Optional save progress.</summary>
    public GameHistoryData? History { get; init; }
    /// <summary>当前过程的假设值。Scenario overrides for this process.</summary>
    public IReadOnlyDictionary<string, int>? Parameters { get; init; }

    /// <summary>读取原始覆盖值，缺失时返回指定值。 Reads a raw override or the supplied fallback.</summary>
    public int GetParam(string key, int fallback) => !string.IsNullOrWhiteSpace(key) && Parameters != null && Parameters.TryGetValue(key, out var value) ? value : fallback;
}

/// <summary>表示每分钟净消耗或净产出的件数。 Gives net consumption or production in items per minute.</summary>
public readonly record struct ItemRate(int ItemId, double PerMinute);

/// <summary>返回单机的稳态净流量和功率。 Reports steady-state net flows and power for one machine.</summary>
/// <param name="Inputs">净消耗，取正值。Positive net input rates.</param>
/// <param name="Outputs">净产出，取正值。Positive net output rates.</param>
/// <param name="WorkEnergyWatts">工作功率，单位为瓦。Working power in watts.</param>
/// <param name="IdleEnergyWatts">待机功率，单位为瓦。Idle power in watts.</param>
public sealed record ProductionRateResult(IReadOnlyList<ItemRate> Inputs, IReadOnlyList<ItemRate> Outputs,
    double WorkEnergyWatts, double IdleEnergyWatts)
{
    /// <summary>当前条件下能否使用。Whether this scenario is available.</summary>
    public bool IsAvailable { get; init; } = true;
    /// <summary>可选的每分钟处理上限，含回流。Optional gross throughput limit per minute including recirculation.</summary>
    public double? MaxThroughputPerMinute { get; init; }

    /// <summary>表示当前条件下不可用的空结果。 Represents an unavailable process with no flows.</summary>
    public static ProductionRateResult Unavailable { get; } = new(Array.Empty<ItemRate>(), Array.Empty<ItemRate>(), 0, 0) { IsAvailable = false };
}
