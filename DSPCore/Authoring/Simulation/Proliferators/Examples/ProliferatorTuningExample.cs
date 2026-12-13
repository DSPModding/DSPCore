using System;

namespace DSPCore;

internal static class ProliferatorTuningExample
{
    internal static void Register(ModContext mod, Func<bool> hasResearch)
    {
        mod.ProliferatorModifier("five-point-output", ProliferatorMetric.ExtraProduct,
            ProliferatorModifierKind.SetLevelBase, 0.30, level: 5, priority: 10);
        mod.ProliferatorModifierRange("spray-research-power", ProliferatorMetric.PowerUsage,
            ProliferatorModifierKind.AddBonus, 0.10, minLevel: 1, maxLevel: 10, isEnabled: hasResearch);
    }

    internal static void ApplyAfterResearch() => Proliferators.Refresh();
}
