# Custom Veins

The Veins module lets mod authors register custom vein types (`VeinProto`) declaratively without shipping a custom Preloader or hand-patching planet vein generation loops, Advanced Mining Machine color textures, or the sandbox menu.

## What This Module Provides

- **No manual vein-limit Transpilers**: DSPCore patches the hardcoded `15` vein-type loop limit across `PlanetAlgorithm` and its subclasses; vanilla `15` behavior is preserved whenever no custom veins are registered.
- **Planet and star detail vein lists follow custom veins**: DSPCore replaces the hardcoded `15` inside `UIPlanetDetail.OnPlanetDataSet` and `UIStarDetail.OnStarDataSet` with the lock-free runtime limit, so custom veins appear in the detail panel resource lists.
- **Automatic `LDB.veins` expansion**. `mod.AddVein` allocates a free slot in `15..63` using the bound mod and local key. No manual selection or reservation is needed.
- **Automatic rock & miner coloring**: Packs each vein's `Color32` into `AnimData.state` and builds `_VeinColorTex` automatically for the Advanced Mining Machine (model `256`) and miner circle (model `59`).
- **Safe sandbox menu integration**: Clamps vanilla `UISandboxMenu.StaticLoad` to avoid array overflow and automatically fills open `UISandboxMenu.veinProtos` slots for veins with `ShowInSandbox = true`.

Register a local key and look it up with `mod.TryGetVeinId("aluminum", out var id)`. Empty keys and foreign prefixes are rejected. Unqualified lookup returns `false` for ambiguous names. Returned IDs may already be stored in themes, so a fixed claim also fails on a previously allocated dynamic slot. Use `PreferredVeinId` if fallback is acceptable.

## Saves and registration order

DSPCore stores assignments in `DSPCore/StableProtoIds.tsv` under the profile configuration directory. Changing registration order within the same profile reuses existing IDs. Historical rows keep their slots reserved, with room for 49 custom identities. Keep local keys stable and copy this file when moving profiles.

Save snapshots include projected veins. Before loading, DSPCore lists missing identities or changed slots and refuses unsafe loads. Adding a new vein alone leaves existing identities intact. Older saves without vein identities still use raw IDs. Keep the original mods and registration order on the first upgrade.

The main menu reports competing changes to the same vanilla vein with both owners. Starting, continuing or loading a game repeats the warning and blocks entry.

## Recolor a vanilla vein

Call `mod.SetVeinColor(EVeinType.Fractal, new Color32(110, 190, 235, 255));` in `Awake()` or a data phase through `DataFinalFixes`. DSPCore updates the miner texture and the corresponding vanilla material color slot when rebuilding caches. Kimberlite and fractal silicon can have different colors even though they share a model.

Vanilla IDs 1–14 are valid. Repeated calls by one mod use the last tint. Competing owners of a vanilla vein block game entry. A color override leaves products, distribution and IDs intact and works without registering any new veins. For new veins, pass `color` to `AddVein`.

## Quick Start

```csharp
var mod = DspCore.Bind(this, ModKind.Standard);

int aluminumVeinId = mod.AddVein(
    id: "aluminum",
    name: "Aluminum Vein",
    description: "Surface aluminum vein",
    miningItemId: aluminumOreItemId,
    color: new Color32(140, 155, 170, 255),
    iconPath: "Assets/mymod/icons/vein-aluminum");

mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f));

```

## Boundaries

Use the ID returned by `mod.AddVein(...)` for theme configuration and the local key for later lookups.

- Custom vein IDs use slots `15..63` (vanilla `1..14` remain intact).
- Re-registering the same `(OwnerModGuid, Id)` replaces the descriptor but keeps the original ID. Later `PreferredVeinId` values are ignored, and a different `FixedVeinId` throws `InvalidOperationException`. If `Configure` changes the ID, DSPCore restores the allocated ID and reports the error.
- Existing callers can still supply `FixedVeinId` or `PreferredVeinId`. A conflicting fixed claim throws `InvalidOperationException`. Initial allocation uses a fixed ID first, then an available preference, then the first free slot. Saved assignments take precedence over preferences.
- `Veins.GetActiveVeinTypeCount()` reads the active vein type limit without locking (vanilla `15` when no custom vein is registered), safe for per-frame and UI hot paths; `Veins.GetVeinTypeCount()` matches the registry snapshot.
- Registration and lookup trim owner and key fragments; blank keys, missing local keys, and foreign owner prefixes are rejected, and qualified lookups never resolve across owners. Unqualified short keys return `false` when multiple mods share the local key.
- Vanilla veins retain their `AnimData.state` type and highlighting by default. Custom veins with model indices 1 or 2 can use packed colors. Crystal models retain their type state. Planet and star details skip empty slots when reading `MiningItem`.
- Derived cache rebuilds recompute the production mask after vein and theme modifiers run, so new vein products receive the mining production bit.
- `DSPCore.Preloader` idempotently ensures `PlanetData.birthResourcePoint2..4` exist for overhaul mods customizing starting-planet resource points.
