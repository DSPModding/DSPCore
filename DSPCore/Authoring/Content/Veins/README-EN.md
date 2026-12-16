# Custom Veins

The Veins module lets mod authors register custom vein types (`VeinProto`) declaratively without shipping a custom Preloader or hand-patching planet vein generation loops, Advanced Mining Machine color textures, or the sandbox menu.

## What This Module Provides

- **No manual vein-limit Transpilers**: DSPCore patches the hardcoded `15` vein-type loop limit across `PlanetAlgorithm` and its subclasses; vanilla `15` behavior is preserved whenever no custom veins are registered.
- **Automatic `LDB.veins` expansion & contiguous IDs**: Allocates contiguous vein IDs in `15..63` (with optional `PreferredVeinId`) compatible with byte `EVeinType` and `ThemeProto` array indexing.
- **Automatic rock & miner coloring**: Packs each vein's `Color32` into `AnimData.state` and builds `_VeinColorTex` automatically for the Advanced Mining Machine (model `256`) and miner circle (model `59`).
- **Safe sandbox menu integration**: Clamps vanilla `UISandboxMenu.StaticLoad` to avoid array overflow and automatically fills open `UISandboxMenu.veinProtos` slots for veins with `ShowInSandbox = true`.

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
```

## Boundaries

- Custom vein IDs use slots `15..63` (vanilla `1..14` remain intact).
- Re-registering the same `(OwnerModGuid, Id)` replaces the previous descriptor.
- `DSPCore.Preloader` idempotently ensures `PlanetData.birthResourcePoint2..4` exist for overhaul mods customizing starting-planet resource points.
