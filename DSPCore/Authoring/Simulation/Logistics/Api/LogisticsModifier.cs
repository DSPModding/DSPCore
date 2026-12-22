namespace DSPCore;

/// <summary>按引用调整运输船速度或航程能耗。Adjusts ship speed or trip energy in place.</summary>
public delegate void LogisticsModifier<TContext>(ref TContext context) where TContext : struct;
