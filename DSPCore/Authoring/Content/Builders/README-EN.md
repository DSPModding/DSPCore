# Builders (Fluent Proto Builders & String Stable-ID Linking)

`Builders` adds a Factorio-inspired, **string-ID-first** fluent authoring layer on `ProtoPhaseContext` so mods can create items, clone buildings (together with independent `ModelProto` and `PrefabDesc`), define recipes, and wire techs with minimal boilerplate.

`data.CreateItem("chip").CargoColors(face, side).StackSize(100)` configures cargo colors for a stable-ID item; `.CargoIconDesc(material)` accepts full `IconToolNew.IconDesc` material parameters. Both return the same builder and share their settings with `ItemProto.SetCargoColors` and `ItemProto.SetCargoIconDesc` respectively.

## What It Solves

- **Ends hardcoded integer ID collisions**: Declare items, recipes, and techs with string keys (`"key"` locally, `"modGuid:key"` across mods). DSPCore automatically assigns safe runtime IDs strictly below DSP's `12000` vanilla array cap and records active mappings inside `.dspcore` saves.
- **One-call building cloning**: `data.CloneBuilding(...)` clones the source `ItemProto`, allocates a free `ModelIndex`, deep-clones `ModelProto` and `PrefabDesc` arrays, and exposes `.ConfigurePrefab(...)` and `.ConfigureModel(...)` directly on the chain.
- **Forward & cross-mod symbolic references**: `RecipeProtoBuilder` (`.Input(...)`, `.Output(...)`, `.UnlockByTech(...)`) and `TechProtoBuilder` (`.PreTech(...)`, `.Matrix(...)`, `.UnlockRecipe(...)`) accept string keys and defer resolution until all phases finish before cache rebuild.
- **Safe defaults & vanilla `Preload`**: Populates non-null arrays/strings, sets `TechProto.Published = true`, registers bilingual zhCN/enUS names, and runs vanilla `Preload`/`Preload2` automatically.

## Public APIs

Inside `mod.Data(data => ...)`, `mod.DataUpdates(data => ...)`, or `mod.DataFinalFixes(data => ...)`:

- `data.CreateItem(stableKey, zh, en, preferredId)` -> `ItemProtoBuilder`
- `data.CloneItem(stableKey, sourceItemId, zh, en, preferredId)` -> `ItemProtoBuilder`
- `data.CloneBuilding(stableKey, sourceItemId, zh, en, preferredId, modelIndex)` -> `ItemProtoBuilder`
- `data.CreateRecipe(stableKey, type, timeSpend, zh, en, preferredId)` -> `RecipeProtoBuilder`
- `data.CreateTech(stableKey, zh, en, hashNeeded, preferredId)` -> `TechProtoBuilder`

## Tech pages, costs and prerequisites

`data.CreateTech("quantum-tech")` automatically allocates an ID in `9000..11999` and defaults to the technology page. A `preferredId >= 2000` selects upgrades even if a conflict changes the assigned ID. Override the default with `.AsTechnology()`, `.AsUpgrade()` or `.Page(TechPage.Upgrade)`. The last choice wins.

| Method | Game behavior |
| --- | --- |
| `.LabTech()`, `.ItemUnlock()` | The default `IsLabTech = true` allows lab research. `.ItemUnlock()` is equivalent to `.LabTech(false)` for item unlocks. |
| `.CostItem(item, itemPoints)`, `.Matrix(item, points)` | Append to `Items` and `ItemPoints` in order without changing the mode. Base quantity is `HashNeeded * ItemPoints / 3600`. For example, 7200 hashes at 10 points cost 20 items. |
| `.PreTech(tech)`, `.PreTechImplicit(tech)` | Append explicit or implicit prerequisites. Only explicit ones draw lines. `.RequirePreTechsMax()` sets `PreTechsMax` to require the maximum prerequisite level. |
| `.Hidden().PreItem(item)` | Vanilla shows a hidden node once every listed item or the tech itself is unlocked. With no items it checks explicit prerequisites. |
| `.Published(false)` | Marks a published tech as under development. `.Published()` restores the default. |
| `.VisibleWhen(predicate)` | Controls visibility using the current save. See [dynamic visibility](../Techs/README-EN.md#dynamic-visibility). |

Item and tech references accept integer IDs, local keys and `modGuid:key`. DSPCore retries unresolved keys after the data phases and logs a warning for missing targets. Skipping a missing cost item also skips its points.

## Defaults, Conflicts, and Boundaries

- **Local vs cross-mod keys**: Keys without `:` resolve under the current mod GUID; keys with `:` resolve as `modGuid:key`.
- `CreateBuilding(key, prefabPath)` creates a building. `CloneBuilding(key, sourceItemKey)` clones every model variant from a visible source. `CreateSignal(key, iconPath, gridIndex)` and `CreateTutorial(key, layoutFileName, determinatorName)` return native protos. See [stable identities](../ProtoRegistration/README-EN.md) for allocation ranges.
- **Missing optional targets**: Unresolved symbolic references log a warning rather than crashing startup.
- **Declaration validation**: `.StackSize(...)` must be positive; integer IDs, counts, and points passed to `.Input(...)`, `.Output(...)`, `.CostItem(...)`, and `.Matrix(...)` must be positive, and string keys cannot be blank; `.UnlockLike(sourceItemId)` requires a positive source item ID. Invalid arguments throw `ArgumentException` or `ArgumentOutOfRangeException` immediately instead of entering deferred resolution.
- **Virtual icon order**: Calling `.Icon(...)` with a virtual path before that virtual icon is mounted queues the pending `IconPath`; mounting the matching virtual icon writes the path back to `Proto.IconPath`, so mount order does not lose the final path.
- **Escape hatch**: Every builder exposes `.Proto`, `.Configure(...)`, and implicit conversion to the vanilla proto type; implicitly converting a `null` builder returns `null` instead of throwing a null reference exception.

## Examples

- [FluentBuilders.md](Examples/FluentBuilders.md)
- [FluentBuildersExample.cs](Examples/FluentBuildersExample.cs)
