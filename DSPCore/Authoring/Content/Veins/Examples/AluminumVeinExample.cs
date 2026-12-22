using DSPCore;
using UnityEngine;

internal static class AluminumVeinExample
{
    internal static int Register(ModContext mod, int oreItemId)
    {
        int veinId = mod.CreateVein("aluminum", oreItemId, VeinCategory.Normal, new Color32(140, 155, 170, 255))
            .Name("vein.aluminum.name")
            .Description("vein.aluminum.desc")
            .Icon("Assets/mymod/icons/vein-aluminum")
            .Register();

        mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(veinId, spotCount: 2, veinCount: 1f, opacity: 1f));
        return veinId;
    }
}
