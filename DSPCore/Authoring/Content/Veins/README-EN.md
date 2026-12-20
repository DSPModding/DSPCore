# Custom veins

DSPCore allocates vein IDs from the bound mod and local key, expands `LDB.veins` and planet modeling caches, and handles generation loops, planet and star details, miner colors and sandbox brushes. Declare the vein and set its distribution in the target themes. DSPCore handles the vanilla limits and patches.

## Declaration and distribution

Register once the product ID is known in `Awake` or a data phase, by the end of `DataFinalFixes`. The sample uses the aluminum ore item ID as `oreItemId`. See the [complete example](Examples/AluminumVein.md).

```csharp
var mod = DspCore.Bind(this, ModKind.Standard);
int veinId = mod.CreateVein("aluminum", "vein.aluminum.name", oreItemId, new Color32(140, 155, 170, 255))
    .Description("vein.aluminum.desc")
    .Icon("Assets/mymod/icons/vein-aluminum")
    .MiningTime(60)
    .Model(modelIndex: 1, modelCount: 1)
    .ShowInSandbox(true)
    .Register();

mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(veinId, spotCount: 2, veinCount: 1f, opacity: 1f));
```

- `CreateVein` starts a draft. Supply a nonempty local key without a colon, a name key, a product item ID from 1 to 11999 and a color. `Register()` publishes a snapshot and returns the ID. Registering the same key for the same mod replaces the declaration and retains the ID. Draft edits leave earlier snapshots intact. Use the returned ID for both ordinary and rare vein distribution.
- `Description` and `Icon(path, tag)` default to empty text, path and tag. Virtual icon paths are supported. `MiningTime` takes positive ticks and defaults to 60. `MiningEffect` and `MiningAudio` default to 1 and 122. `Model` takes a contiguous range within 1 through 2047 and defaults to one model starting at 1. `MinerModels` defaults to base 58 and circle 59. `CircleRadius` defaults to 1. `ShowInSandbox(false)` disables automatic placement in open sandbox slots.
- The last call for each setting wins. `Configure(v => ...)` runs on each projection before proto preload. If the callback throws, changes the ID or supplies an invalid product, duration or model range, DSPCore logs an error and restores the ID and these mining and model fields. Cache rebuilds refresh production masks after vein and theme changes.
- Rock models 1 and 2 use packed colors. Crystal models keep their vanilla type state. The Advanced Mining Machine and miner circle use the generated `_VeinColorTex`. The preloader also supplies missing `PlanetData.birthResourcePoint2..4` fields.

## Queries and saves

Use `mod.TryGetVeinId("aluminum", out var id)` locally and `Veins.TryGetVeinId("other.mod:aluminum", out var id)` across mods. Global lookup of an ambiguous short key returns `false` and ID zero. `Veins.GetAll()` returns a snapshot sorted by ID. `Veins.GetVeinTypeCount()` reads the enumeration bound without locking. It defaults to 15 and follows the highest registered ID plus one until the first custom projection, then follows the active bound. IDs can have gaps.

The profile configuration file `DSPCore/StableProtoIds.tsv` reserves historical assignments so changing registration order reuses existing IDs. Vanilla uses 1 through 14. Registration fails once all 49 custom slots from 15 through 63 are taken. Keep local keys stable and copy the file when moving profiles. Saves record projected veins. DSPCore reports missing or moved identities and blocks unsafe loads. Adding a new vein alone preserves existing identities. Older saves without vein identities use raw IDs, so keep the original mods and registration order on the first upgrade.

## Recolor a vanilla vein

Call `mod.SetVeinColor(EVeinType.Fractal, new Color32(110, 190, 235, 255))` during the same registration window. This only changes the tint for a vanilla ID from 1 to 14, preserving products and distribution. Kimberlite and fractal silicon can have separate colors even though they share a model. Repeated calls by one mod use the last tint. Competing owners of a vanilla vein trigger a warning naming both mods and block starting, continuing or loading a game.
