namespace DSPCore;

/// <summary>组合运输船速度修饰器。 Composes a logistics ship speed modifier.</summary>
/// <param name="context">当前运输船的速度上下文。Speed context of the current ship.</param>
public delegate void LogisticsShipSpeedModifier(ref LogisticsShipSpeedContext context);

/// <summary>组合航程能量修饰器。 Composes a trip energy modifier.</summary>
/// <param name="context">当前航程的能量上下文。Energy context of the current trip.</param>
public delegate void LogisticsTripEnergyModifier(ref LogisticsTripEnergyContext context);
