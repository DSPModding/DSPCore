using System;

namespace DSPCore;

/// <summary>设置增产曲线的冲突优先级和生效条件。Configures proliferator priority and activation.</summary>
public sealed class ProliferatorModifierOptions
{
    internal ProliferatorModifierOptions() { }
    /// <summary>基础曲线冲突时优先选较大值，默认为零。Higher priorities win base curve conflicts, defaulting to zero.</summary>
    public int Priority { get; set; }
    /// <summary>刷新时判断是否启用，默认启用。Evaluated on refresh and enabled by default.</summary>
    public Func<bool>? IsEnabled { get; set; }
}

/// <summary>注册并刷新各增产点数的产出、速度和耗电修饰器。Registers and refreshes output, speed and power modifiers by proliferator level.</summary>
public static class Proliferators
{
    /// <summary>为单个点数注册增产修饰器。Registers a proliferator modifier for one level.</summary>
    public static void RegisterProliferatorModifier(this ModContext mod, string id, (ProliferatorMetric Metric, int Level) target,
        (ProliferatorModifierKind Kind, double Value) modifier, Action<ProliferatorModifierOptions>? configure = null) =>
        mod.RegisterProliferatorModifier(id, (target.Metric, target.Level, target.Level), modifier, configure);

    /// <summary>为一段点数注册增产修饰器，含两端。Registers a proliferator modifier for an inclusive level range.</summary>
    public static void RegisterProliferatorModifier(this ModContext mod, string id, (ProliferatorMetric Metric, int MinLevel, int MaxLevel) target,
        (ProliferatorModifierKind Kind, double Value) modifier, Action<ProliferatorModifierOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var options = new ProliferatorModifierOptions();
        configure?.Invoke(options);
        DspCore.Proliferators.RegisterRange(id, mod.Guid, target.Metric, modifier.Kind, modifier.Value, target.MinLevel, target.MaxLevel,
            options.Priority, options.IsEnabled);
    }

    /// <summary>从启动时的基准重算并应用七张增产表。Recomputes and applies the seven proliferator tables from their startup baseline.</summary>
    public static void RefreshProliferators(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        Refresh();
    }

    internal static void Refresh() => DspCore.Proliferators.Refresh();
}
