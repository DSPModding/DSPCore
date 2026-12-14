# Builders (Fluent Proto Builders & String Stable-ID Linking)

`Builders` adds a Factorio-inspired, **string-ID-first** fluent authoring layer on `ProtoPhaseContext` so mods can create items, clone buildings (together with independent `ModelProto` and `PrefabDesc`), define recipes, and wire techs with minimal boilerplate.

`data.CreateItem("chip").CargoColors(face, side).StackSize(100)` configures cargo colors for a stable-ID item. `CargoColors` returns the same builder and shares the setting with `ItemProto.SetCargoColors`.

## What It Solves

- **Ends hardcoded integer ID collisions**: Declare items, recipes, and techs with string keys (`"key"` locally, `"modGuid:key"` across mods). DSPCore automatically assigns safe runtime IDs strictly below DSP's `12000` vanilla array cap and records active mappings inside `.dspcore` saves.
- **One-call building cloning**: `data.CloneBuilding(...)` clones the source `ItemProto`, allocates a free `ModelIndex`, deep-clones `ModelProto` and `PrefabDesc` arrays, and exposes `.ConfigurePrefab(...)` and `.ConfigureModel(...)` directly on the chain.
- **Forward & cross-mod symbolic references**: `RecipeProtoBuilder` (`.Input(...)`, `.Output(...)`, `.UnlockByTech(...)`) and `TechProtoBuilder` (`.PreTech(...)`, `.Matrix(...)`, `.UnlockRecipe(...)`) accept string keys and defer resolution until all phases finish before cache rebuild.
- **Safe defaults & vanilla `Preload`**: Populates non-null arrays/strings, sets `TechProto.Published = true`, registers bilingual zhCN/enUS names, and runs vanilla `Preload`/`Preload2` automatically.

## Public APIs

Inside `mod.Data(data => ...)`, `mod.DataUpdates(data => ...)`, or `ProtoRegistration.Data(...)`:

- `data.CreateItem(stableKey, zh, en, preferredId)` -> `ItemProtoBuilder`
- `data.CloneItem(stableKey, sourceItemId, zh, en, preferredId)` -> `ItemProtoBuilder`
- `data.CloneBuilding(stableKey, sourceItemId, zh, en, preferredId, modelIndex)` -> `ItemProtoBuilder`
- `data.CreateRecipe(stableKey, type, timeSpend, zh, en, preferredId)` -> `RecipeProtoBuilder`
- `data.CreateTech(stableKey, zh, en, hashNeeded, preferredId)` -> `TechProtoBuilder`

## Defaults, Conflicts, and Boundaries

- **Local vs cross-mod keys**: Keys without `:` resolve under the current mod GUID; keys with `:` resolve as `modGuid:key`.
- `CreateBuilding(key, prefabPath)` creates a building. `CloneBuilding(key, sourceItemKey)` clones every model variant from a visible source. `CreateSignal(key, iconPath, gridIndex)` and `CreateTutorial(key, layoutFileName, determinatorName)` return native protos. See [stable identities](../ProtoRegistration/README-EN.md) for allocation ranges.
- **Missing optional targets**: Unresolved symbolic references log a warning rather than crashing startup.
- **Escape hatch**: Every builder exposes `.Proto`, `.Configure(...)`, and implicit conversion to the vanilla proto type.

## Examples

- [FluentBuilders.md](Examples/FluentBuilders.md)
- [FluentBuildersExample.cs](Examples/FluentBuildersExample.cs)
