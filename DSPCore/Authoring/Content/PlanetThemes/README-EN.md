# Planet Themes And Vein Distributions

The PlanetThemes module lets mods modify vanilla or custom planet themes (`ThemeProto`) in deterministic priority order—adjusting regular vein distributions, rare veins, gas giant yields, and planetary attributes—with automatic array resizing for custom veins.

## What This Module Provides

- **Ordered execution after custom veins**: Runs automatically after `VeinRuntime.Apply()` in `(Priority, registration order)` so custom vein IDs are already assigned.
- **Automatic array resizing**: `theme.SetVeinDistribution(veinTypeId, spotCount, veinCount, opacity)` resizes `VeinSpot`, `VeinCount`, and `VeinOpacity` safely for custom vein IDs (>= 15).
- **Synchronized rare vein tables**: `theme.SetRareVein(...)` and `theme.RemoveRareVein(...)` keep `RareVeins` and 4-stride `RareSettings` aligned.
- **Gas giant helper**: `theme.SetGasGiantResources(itemIds, speeds)` validates lengths and writes defensive copies.

## Quick Start

```csharp
var mod = DspCore.Bind(this);

mod.ModifyPlanetTheme(1, theme =>
{
    theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f);
    theme.SetRareVein(radioactiveVeinId, spawnChance: 0.25f, minSpots: 1f, maxSpots: 2f, countMultiplier: 1.0f);
});
```

## Boundaries

- Theme modifiers affect newly generated galaxies or planets whose veins have not yet been generated; they do not retroactively rewrite existing saved veins.
- Multiple modifiers targeting the same theme execute in ascending `Priority` order with exception isolation.
