using DSPCore;
using UnityEngine;

internal static class AluminumVeinExample
{
    internal static int Register(ModContext mod, int oreItemId)
    {
        int veinId = mod.CreateVein("aluminum", "vein.aluminum.name", oreItemId, new Color32(140, 155, 170, 255))
            .Description("vein.aluminum.desc")
            .Icon("Assets/mymod/icons/vein-aluminum")
            .MiningTime(60)
            .Model(modelIndex: 1, modelCount: 1)
            .ShowInSandbox(true)
            .Register();

        mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(veinId, spotCount: 2, veinCount: 1f, opacity: 1f));
        return veinId;
    }
}
