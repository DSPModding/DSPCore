# Custom veins

DSPCore allocates vein IDs from the bound mod and local key, expands `LDB.veins` and planet modeling caches, and handles generation loops, planet and star details, miner colors and sandbox brushes. Declare the vein and set its distribution in the target themes. DSPCore handles the vanilla limits and patches.

## Declaration and distribution

Register once the product ID is known in `Awake` or a data phase, by the end of `DataFinalFixes`. The sample uses the aluminum ore item ID as `oreItemId`. See the [complete example](Examples/AluminumVein.md).

```csharp
var mod = DspCore.Bind(this);
int veinId = mod.CreateVein("aluminum", oreItemId, VeinCategory.Normal, new Color32(140, 155, 170, 255))
    .Name("vein.aluminum.name")
    .Description("vein.aluminum.desc")
    .Icon("Assets/mymod/icons/vein-aluminum")
    .Register();

mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(veinId, spotCount: 2, veinCount: 1f, opacity: 1f));
```

- `CreateVein` starts a draft. Supply a nonempty local key without a colon, a product item ID from 1 to 11999, a detail category and a color. Specify either `VeinCategory.Normal` or `VeinCategory.Rare`. Passing `default` or any other value throws `ArgumentOutOfRangeException`. The name defaults to the key. Use `.Name(nameKey)` to override it. `Register()` publishes a snapshot and returns the ID. Registering the same key for the same mod replaces the declaration and retains the ID. Draft edits leave earlier snapshots intact. Use the returned ID for both ordinary and rare vein distribution.
- `Description` and `Icon(path, tag)` default to empty text, path and tag. Virtual icon paths are supported. `MiningTime` takes positive ticks and defaults to 60. `MiningEffect` and `MiningAudio` default to 1 and 122. `Model` takes a contiguous range within 1 through 2047 and defaults to one model starting at 1. `MinerModels` defaults to base 58 and circle 59. `CircleRadius` defaults to 1. `ShowInSandbox(false)` disables automatic placement in open sandbox slots.
- The last call for each setting wins. `Configure(v => ...)` runs on each projection before proto preload. If the callback throws, changes the ID or supplies an invalid product, duration or model range, DSPCore logs an error and restores the ID and these mining and model fields. Cache rebuilds refresh production masks after vein and theme changes.
- On Direct3D 11, stone and metal shaders look up colors by vein ID, preserving animation state and highlights. Other backends or unsupported shader variants retain vanilla shading and log a warning. The Advanced Mining Machine and miner circle use the generated `_VeinColorTex`. The preloader also supplies missing `PlanetData.birthResourcePoint2..4` fields.

## Sandbox brushes

The first two visible additions occupy the free slots on the first page. Click category 1 again or press `1` to advance through groups of eight. Repeating on the last page closes the category. Switching categories restores the first page. Late registrations, replacements and color changes after the writable phases throw `InvalidOperationException`.

## Planet and star details

`VeinCategory.Normal` places a vein after coal. `VeinCategory.Rare` places it after the vanilla rare veins. Each section lists custom veins by ascending ID, skipping gaps. Planet details keep the ocean, terrain, wind and solar rows between the two sections. Oil retains its highlight and per-second rate.

Both panels keep the vanilla observation and filter rules. In planet details, the mining rate filter requires positive output for normal veins. Rare veins require a positive deposit count. Star details require a positive amount after filtering. When existing rows refresh with insufficient observation, normal veins keep their names and rare veins appear as unknown rare signals. Category leaves IDs, tints and planet generation unchanged. Configure theme distribution separately with `SetVeinDistribution` or `SetRareVein`.

## Queries and saves

Use `mod.TryGetVeinId("aluminum", out var id)` locally and `ProtoIds.TryGetVeinId("other.mod:aluminum", out var id)` across mods. Global lookup of an ambiguous short key returns `false` and ID zero. `ProtoIds.GetVeinTypeCount()` reads the enumeration bound without locking. It defaults to 15 and follows the highest registered ID plus one until the first custom projection, then follows the active bound. IDs can have gaps.

The profile configuration file `DSPCore/StableProtoIds.tsv` reserves historical assignments so changing registration order reuses existing IDs. Vanilla uses 1 through 14. Registration fails once all 49 custom slots from 15 through 63 are taken. Keep local keys stable and copy the file when moving profiles. Saves record projected veins. DSPCore reports missing or moved identities and blocks unsafe loads. Adding a new vein alone preserves existing identities. Older saves without vein identities use raw IDs, so keep the original mods and registration order on the first upgrade.

## Recolor a vanilla vein

Call `mod.SetVeinColor(EVeinType.Fractal, new Color32(110, 190, 235, 255))` during the same registration window. This only changes the tint for a vanilla ID from 1 to 14, preserving products and distribution. Kimberlite and fractal silicon can have separate colors even though they share a model. Repeated calls by one mod use the last tint. Competing owners of a vanilla vein trigger a warning naming both mods and block starting, continuing or loading a game.
