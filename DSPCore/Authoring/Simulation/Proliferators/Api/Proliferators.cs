using System;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>为单个点数注册增产修饰器。Registers a proliferator modifier for one level.</summary>
    public static void RegisterProliferatorModifier(this ModContext mod, string id, (ProliferatorMetric Metric, int Level) target,
        (ProliferatorModifierKind Kind, double Value) modifier, Action<ModifierOptions>? configure = null) =>
        mod.RegisterProliferatorModifier(id, (target.Metric, target.Level, target.Level), modifier, configure);

    /// <summary>为一段点数注册增产修饰器，含两端。Registers a proliferator modifier for an inclusive level range.</summary>
    public static void RegisterProliferatorModifier(this ModContext mod, string id, (ProliferatorMetric Metric, int MinLevel, int MaxLevel) target,
        (ProliferatorModifierKind Kind, double Value) modifier, Action<ModifierOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var options = new ModifierOptions();
        configure?.Invoke(options);
        DspCore.Proliferators.RegisterRange(id, mod.Guid, target.Metric, modifier.Kind, modifier.Value, target.MinLevel, target.MaxLevel,
            options.Priority, options.IsEnabled);
    }

    /// <summary>从启动时的基准重算并应用七张增产表。Recomputes and applies the seven proliferator tables from their startup baseline.</summary>
    public static void RefreshProliferators(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        Proliferators.Refresh();
    }
}

internal static class Proliferators
{
    internal static void Refresh() => DspCore.Proliferators.Refresh();
}
