using System;

namespace DSPCore;

/// <summary>注册并刷新各增产点数的产出、速度和耗电修饰器。 Registers and refreshes output, speed, and power modifiers by proliferator level.</summary>
public static class Proliferators
{
    /// <summary>为单个点数注册增产修饰器。 Registers a proliferator modifier for one level.</summary>
    public static void ProliferatorModifier(this ModContext mod, string id, ProliferatorMetric metric, ProliferatorModifierKind kind,
        double value, int level, int priority = 0, Func<bool>? isEnabled = null) =>
        DspCore.Proliferators.Register(id, mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), metric, kind, value, level, priority, isEnabled);

    /// <summary>为一段点数注册增产修饰器。 Registers a proliferator modifier for an inclusive level range.</summary>
    public static void ProliferatorModifierRange(this ModContext mod, string id, ProliferatorMetric metric, ProliferatorModifierKind kind,
        double value, int minLevel, int maxLevel, int priority = 0, Func<bool>? isEnabled = null) =>
        DspCore.Proliferators.RegisterRange(id, mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), metric, kind, value, minLevel, maxLevel, priority, isEnabled);

    /// <summary>从启动时的基准重算并应用七张增产表。 Recomputes and applies the seven proliferator tables from their startup baseline.</summary>
    public static void Refresh() => DspCore.Proliferators.Refresh();
}
