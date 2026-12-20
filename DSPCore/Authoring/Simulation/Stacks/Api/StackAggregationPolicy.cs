namespace DSPCore;

/// <summary>控制同时生效的堆叠修饰器如何聚合。 Controls how active stack modifiers combine.</summary>
internal enum StackAggregationPolicy
{
    /// <summary>平加和比例增量各自求和，再应用乘数。 Sums flat amounts and ratio bonuses before applying multipliers.</summary>
    Additive,
    /// <summary>每类修饰只采用最大声明值。 Uses the largest declaration of each modifier kind.</summary>
    MaxOnly,
    /// <summary>比例增量按各自的倍率叠乘。 Combines ratio bonuses as a product of their individual factors.</summary>
    Multiplicative
}
