using System;

namespace DSPCore;

internal static class ProliferatorTuningExample
{
    internal static void Register(ModContext mod, Func<bool> hasResearch)
    {
        mod.RegisterProliferatorModifier("five-point-output", (ProliferatorMetric.ExtraProduct, 5),
            (ProliferatorModifierKind.SetLevelBase, 0.30), options => options.Priority = 10);
        mod.RegisterProliferatorModifier("spray-research-power", (ProliferatorMetric.PowerUsage, 1, 10),
            (ProliferatorModifierKind.AddBonus, 0.10), options => options.IsEnabled = hasResearch);
    }

    internal static void ApplyAfterResearch(ModContext mod) => mod.RefreshProliferators();
}
