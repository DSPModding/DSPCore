# Planet Themes And Vein Distributions

The PlanetThemes module lets mods modify vanilla or custom planet themes (`ThemeProto`) in deterministic priority order—adjusting regular vein distributions, rare veins, gas giant yields, and planetary attributes—with automatic array resizing for custom veins.

## What This Module Provides

- **Ordered execution after custom veins**: Runs automatically after `VeinRuntime.Apply()` in `(Priority, registration order)` so custom vein IDs are already assigned.
- **Automatic array resizing**: `theme.SetVeinDistribution(veinTypeId, spotCount, veinCount, opacity)` resizes `VeinSpot`, `VeinCount`, and `VeinOpacity` safely for custom vein IDs (>= 15).
- **Synchronized rare vein tables**: `theme.SetRareVein(...)` and `theme.RemoveRareVein(...)` keep `RareVeins` and 4-stride `RareSettings` aligned.
- **Gas giant helper**: `theme.SetGasGiantResources(itemIds, speeds)` validates lengths and writes defensive copies. Item IDs must be in 1..11999. Normal and rare vein counts, factors and gas rates must be finite and nonnegative. Validation failures leave the original arrays intact.

## Quick Start

Register modifiers at startup or in a writable data callback by the end of `DataFinalFixes`. Within a modifier, use the supplied theme. Late registrations and helper writes on retained themes throw `InvalidOperationException`. See the [rare vein example](Examples/RareVein.md).

```csharp
var mod = DspCore.Bind(this);

mod.ModifyPlanetTheme(1, theme =>
{
    theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f);
    theme.SetRareVein(radioactiveVeinId,
        spawnChance: 0.25f,    // Starting system
        minSpots: 0.5f,        // Other systems
        maxSpots: 0.2f,        // Chance per extra group
        countMultiplier: 1f);  // Count and richness
});
```

`SetRareVein` retains its original parameter names. The game uses `spawnChance` for the starting star system and `minSpots` for other systems. `maxSpots` gives the chance of adding another vein group, up to 12 groups. `countMultiplier` affects both vein count and richness. Use values between 0 and 1 for all four parameters.

Use the ID returned by `mod.CreateVein(...).Register()` for custom veins. Repeated `SetRareVein` calls keep the first position and use the latest four values. `RemoveRareVein` removes all occurrences. When modifiers write duplicate IDs directly, final projection keeps the first tuple and zero-fills missing values.

## Planet Birth Resource Point Accessors

`PlanetData` extension methods read and write birth resource point slots, covering vanilla slots 0..1 and the `birthResourcePoint2..4` fields injected by `DSPCore.Preloader`:

- `planet.GetBirthResourcePoint(slot)` / `planet.SetBirthResourcePoint(slot, position)` read or write the position directly; unavailable slots throw `NotSupportedException` and slots outside 0..4 throw `ArgumentOutOfRangeException`.
- `planet.TryGetBirthResourcePoint(slot, out point)` / `planet.TrySetBirthResourcePoint(slot, position)` return `false` for unavailable slots without throwing.
- `PlanetBirthResourcePoints.AvailableSlotCount`, `SupportsSlot(slot)`, and `HasInjectedSlots` report the contiguous slots available in the current process; without the preloader injection only slots 0..1 are supported.

```csharp
if (PlanetBirthResourcePoints.SupportsSlot(2))
{
    planet.SetBirthResourcePoint(2, normalizedDirection);
}
```

DSPCore copies available slots 2–4 with scanned planet data. Nonzero coordinates are stored by planet ID and slot in the matching `.dspcore` sidecar. Keep it with the save. With no block, those slots start at zero on load. Vanilla slots 0 and 1 keep their original behavior.

## Boundaries

- Theme modifiers affect newly generated galaxies or planets whose veins have not yet been generated; they do not retroactively rewrite existing saved veins.
- Multiple modifiers targeting the same theme execute in ascending `Priority` order with exception isolation.
- Final projection expands `VeinSpot`, `VeinCount`, and `VeinOpacity` to cover the active custom vein bound and rare vein references. Rare entries that point to an unregistered, unprojected vein are removed together with their four `RareSettings` values and reported as a diagnostic warning; missing `RareSettings` tuples are zero-padded so vanilla fixed-length array indexing cannot overflow.
- After theme modifiers and vein projection finish, the production mask is recomputed from the final themes: new water items receive bit `4`, new gas giant items receive bit `128`, replaced water/gas items leave no stale bit, and unrelated third-party mask bits are preserved.
- Birth resource point accessors only read and write the fields and never normalize vectors; slots 2..4 depend on the fields injected by `DSPCore.Preloader.dll`, so capability detection reports them unavailable and `Try*` returns `false` when the injection is missing.
