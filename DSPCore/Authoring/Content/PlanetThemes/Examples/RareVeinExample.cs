using DSPCore;

internal static class RareVeinExample
{
    internal static void Register(ModContext mod)
    {
        mod.ModifyPlanetTheme(1, theme => theme.SetRareVein((int)EVeinType.Fractal,
            spawnChance: 0.1f,      // 出生星系基础概率 / Starting system base probability
            minSpots: 0.4f,         // 其他星系基础概率 / Other systems' base probability
            maxSpots: 0.2f,         // 每次追加一组的概率 / Chance of each extra group
            countMultiplier: 0.8f)); // 每组矿点数量与丰度 / Deposits per group and richness
    }
}
