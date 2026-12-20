# Custom Veins

The Veins module lets mod authors register custom vein types (`VeinProto`) declaratively without shipping a custom Preloader or hand-patching planet vein generation loops, Advanced Mining Machine color textures, or the sandbox menu.

## What This Module Provides

- **No manual vein-limit Transpilers**: DSPCore patches the hardcoded `15` vein-type loop limit across `PlanetAlgorithm` and its subclasses; vanilla `15` behavior is preserved whenever no custom veins are registered.
- **Planet and star detail vein lists follow custom veins**: DSPCore replaces the hardcoded `15` inside `UIPlanetDetail.OnPlanetDataSet` and `UIStarDetail.OnStarDataSet` with the lock-free runtime limit, so custom veins appear in the detail panel resource lists.
- **Automatic `LDB.veins` expansion & contiguous IDs**: Allocates contiguous vein IDs in `15..63` (with optional `PreferredVeinId` for a preferred slot and `FixedVeinId` for a mandatory slot) compatible with byte `EVeinType` and `ThemeProto` array indexing.
- **Automatic rock & miner coloring**: Packs each vein's `Color32` into `AnimData.state` and builds `_VeinColorTex` automatically for the Advanced Mining Machine (model `256`) and miner circle (model `59`).
- **Safe sandbox menu integration**: Clamps vanilla `UISandboxMenu.StaticLoad` to avoid array overflow and automatically fills open `UISandboxMenu.veinProtos` slots for veins with `ShowInSandbox = true`.

Register a local key or your own `modGuid:key`. Empty keys and foreign prefixes are rejected. Unqualified lookup returns `false` for ambiguous names. Returned IDs may already be stored in themes, so a fixed claim also fails on a previously allocated dynamic slot. Use `PreferredVeinId` if fallback is acceptable.

## Recolor a vanilla vein

Call `Veins.SetColor(EVeinType.Fractal, new Color32(110, 190, 235, 255));` in `Awake()` or a data phase through `DataFinalFixes`. DSPCore updates the miner texture and the corresponding vanilla material color slot when rebuilding caches. Kimberlite and fractal silicon can have different colors even though they share a model.

Vanilla IDs 1–14 are valid. The last call per type wins. A color override leaves products, distribution and IDs intact and works without registering any new veins. For new veins, pass `color` to `AddVein`.

## Quick Start

```csharp
var mod = DspCore.Bind(this);

int aluminumVeinId = mod.AddVein(
    id: "aluminum",
    name: "Aluminum Vein",
    description: "Surface aluminum vein",
    miningItemId: aluminumOreItemId,
    color: new Color32(140, 155, 170, 255),
    iconPath: "Assets/mymod/icons/vein-aluminum");

mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f));

// Append fixedVeinId to claim an exact slot; a clash with another fixed claim throws and names both owners:
int fixedSlotId = mod.AddVein("sulfur", "Sulfur Vein", "", 1102, new Color32(240, 220, 60, 255), fixedVeinId: 20);
```

## Boundaries

Call `Veins.ReserveFixed("mod.b", "salt", 15)` in `Awake` and register veins in `Data`. Dynamic allocations then skip 15 even when another mod registers first. Identical reservations are idempotent and conflicts throw. Reservations occupy a slot until registration makes the vein visible. Published IDs stay stable so existing theme references keep their meaning.

- Custom vein IDs use slots `15..63` (vanilla `1..14` remain intact).
- Re-registering the same `(OwnerModGuid, Id)` replaces the descriptor but keeps the original ID. Later `PreferredVeinId` values are ignored, and a different `FixedVeinId` throws `InvalidOperationException`. If `Configure` changes the ID, DSPCore restores the allocated ID and reports the error.
- `FixedVeinId` (or `AddVein(..., fixedVeinId: ...)`) is mandatory: a clash with any allocated vein throws `InvalidOperationException` immediately, naming both `ownerModGuid:id` owners; DSPCore never reassigns either side.
- `PreferredVeinId` keeps its fallback: when the preferred slot is held by a fixed or earlier preferred declaration, the vein drops to the next free contiguous slot without error; when both are set on one vein, the fixed ID wins.
- `Veins.GetActiveVeinTypeCount()` reads the active vein type limit without locking (vanilla `15` when no custom vein is registered), safe for per-frame and UI hot paths; `Veins.GetVeinTypeCount()` matches the registry snapshot.
- Registration and lookup trim owner and key fragments; blank keys, missing local keys, and foreign owner prefixes are rejected, and qualified lookups never resolve across owners. Unqualified short keys return `false` when multiple mods share the local key.
- Dynamic slots skip only occupied fixed or dynamic slots. A fixed ID registered first reserves its slot; if a dynamic ID was already returned and may already be written into theme arrays, a later fixed claim cannot move it and throws `InvalidOperationException` naming both owners. That ordering conflict is explicitly unresolvable without breaking already returned references.
- Custom veins never rewrite vanilla ore `AnimData.state`: unmodified vanilla veins keep their type state, and only custom veins or explicitly recolored types via `Veins.SetColor` pack a color. The planet/star detail enum-bound rewrite also replaces `MiningItem` reads with a null-safe accessor so sparse fixed slots do not throw.
- Derived cache rebuilds recompute the production mask after vein and theme modifiers run, so new vein products receive the mining production bit.
- `DSPCore.Preloader` idempotently ensures `PlanetData.birthResourcePoint2..4` exist for overhaul mods customizing starting-planet resource points.
