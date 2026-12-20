using System;

namespace DSPCore;

/// <summary>为当前模组扩展星图。Extends the starmap for the bound mod.</summary>
public static class StarmapExtensions
{
    /// <summary>为当前模组登记共享星图开关。Registers a shared starmap toggle for this mod.</summary>
    public static void RegisterStarmapToggle(this ModContext mod, string id, string labelKey, Action<bool> change) =>
        MegaStructures.RegisterStarmapToggle(ModContext.QualifySimulationKey(mod.Guid, id),
            ModContext.RequireText(labelKey, nameof(labelKey)), change ?? throw new ArgumentNullException(nameof(change)));

    /// <summary>为当前模组登记共享星图悬停信息。Registers shared starmap cursor info for this mod.</summary>
    public static void RegisterStarmapCursorInfo(this ModContext mod, string id, Func<StarData, string> format) =>
        MegaStructures.RegisterStarmapCursorInfo(ModContext.QualifySimulationKey(mod.Guid, id),
            format ?? throw new ArgumentNullException(nameof(format)));
}
