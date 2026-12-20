namespace DSPCore;

/// <summary>控制多个模组的增产修饰器如何聚合。 Controls how proliferator modifiers from multiple mods combine.</summary>
internal enum ProliferatorAggregationPolicy
{
    /// <summary>按百分点累加增量，再应用乘数。 Adds percentage-point bonuses before applying multipliers.</summary>
    Additive,
    /// <summary>对增量和乘数分别采用最大声明值。 Uses the largest declared bonus and multiplier for each level and metric.</summary>
    MaxOnly,
    /// <summary>把每条增量声明作为单独的倍率连乘。 Compounds each bonus as an individual factor.</summary>
    Multiplicative
}
