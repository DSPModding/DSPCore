# Recipe Registration

Recipes is the recipe proto registration entry point. It only represents the author-facing capability of registering `RecipeProto`; phase timing is owned by DataPhases, and LDB insertion/cache rebuilds are handled by `Systems/Content/ProtoPipeline/`.

Sorters can retrieve ammunition for the seventh and later recipe ingredients from ejectors and silos. Vanilla filters, spray-point splitting and stock thresholds still apply: more than five units in an ejector or more than one in a silo.

## What This Block Gives You

- When you already have a `RecipeProto`, configure `GridIndex`, bind an icon, and register it directly on the object; normal paths, embedded PNGs, and AssetBundle icons all have object-centric entries.
- Common recipe fields have chainable entries: `SetIconTag(...)` and `SetNonProductive(...)`.
- If the recipe depends on item ids, use `CoreDataPhase.DataUpdates` to express "declare items first, attach recipes later".
- `Recipes.Register(...)` remains available as the lower-level entry.

## Capability: Object-Centric Registration

```csharp
var mod = DspCore.Bind(this, ModKind.Standard, "assets/icons");
var pack = mod.Resources;

recipeProto
    .SetIconTag("example-recipe")
    .SetNonProductive()
    .SetGridIndex(tab, row: 1, index: 6)
    .BindIcon(pack, "example-recipe", "example-recipe.png");
mod.RegisterRecipe(recipeProto, CoreDataPhase.DataUpdates, "Attach example recipe");
```

`SetIconTag(...)` writes the newer DSP `RecipeProto.IconTag` field, and `SetNonProductive(...)` writes vanilla `RecipeProto.NonProductive`. `SetGridIndex(...)` writes the native `RecipeProto.GridIndex`. `BindIcon(...)`, `BindEmbeddedIcon(...)`, and `BindAssetBundleIcon(...)` only register icon descriptors; the Icons runtime still applies them during cache rebuilds. `RegisterRecipe(...)` sends the current recipe to DSPCore's ProtoPipeline.

## Capability: Recipe Power Factor and Product Overflow

```csharp
recipeProto
    .SetPowerFactor(2)
    .SetOverflowMask(RecipeOverflowMasks.FirstProduct | RecipeOverflowMasks.ThirdProduct);
```

- `SetPowerFactor(int)` / `GetPowerFactor()`: extra power factor, default 1. When the factor is at least 2, the assembler adds `(speedOverride * factor / 2) * (1000 + extraPowerRatio) / 1000` to the vanilla `workEnergyPerTick * (1000 + extraPowerRatio) / 1000` required energy, shows `[+extra power ]` in the assembler window state text, and shows additional power at 1× speed without proliferation in the tooltip. For example, factor 3 adds 900 kW at that speed.
- `SetOverflowMask(int)` / `GetOverflowMask()`: product overflow mask, default 0. Bits 0 through 4 select products 1 through 5, and bit 5 (`RecipeOverflowMasks.All`) enables every product, matching the ProjectGenesis data bit layout.
- With overflow disabled the runtime keeps the vanilla multi-product stop logic. With overflow enabled, if a full batch of an allowed product will not fit, that batch is skipped without topping up inventory or recording production. Existing stock above the vanilla limit is capped. Other products keep producing; production stops when any disallowed product is full or every product is full.
- Product caps always follow the recipe's vanilla type before custom recipe type projection, so a custom smelting type derived from a vanilla smelting recipe keeps the 100 cap; calling `Rebuild()` again after custom type projection or a recipe ID remap preserves that base type.
- Proliferator extra-output cycles obey the same overflow rule: an allowed product that is already full is skipped in the extra cycle, adding neither stock nor production statistics, so the next normal cycle cannot delete stock after inflating statistics.
- Simplified Chinese and English tooltips append overflow and power hints. Other languages keep the original description. `recipe.SetRecipeHints(false)` hides the hints for this recipe immediately; pass `true` to restore them. This leaves simulation and assembler power display unchanged.
- Declarations stay inside DSPCore and do not inject fields into `RecipeProto`. `Systems/Content/RecipeProjection/RecipeProjectionRuntime.Rebuild()` rebuilds read-only `int[]` lookup tables by final recipe ID inside `ProtoRegistrationRuntime.RebuildDerivedCaches()`; hot paths perform one array read by recipe ID with zero allocations. Declare in `Data` / `DataUpdates` / `DataFinalFixes`; if declarations or recipe IDs change later, call `Recipes.Rebuild()` once on the main thread after the batch.

## Capability: Automatic >6 Ingredient, Multi-Product, and >6 Tech-Cost Slot Expansion

Authors can populate `RecipeProto.Items` with more than 6 ingredients, `RecipeProto.Results` with more than 2 products, or `TechProto.Items` with more than 6 cost items directly—no extra registration call or external slot-expansion mod is required:

- **Simulation & logistics hot paths (`Systems/Simulation/RecipeSlots/`)**: Automatically expands `AssemblerComponent.needs` and `LabComponent.needs` on `SetRecipe`/`SetFunction`/`Import` when `requires.Length > 6`, and wires `UpdateNeeds`/`UpdateNeedsAssemble`, `InserterComponent` need checks (slots 5+, also benefiting >6 research matrices), `CargoPath`, `StorageComponent`, `StationComponent`, and `PlanetFactory.PickFrom`/`InsertInto`. Recipes with 6 or fewer ingredients stay on the vanilla zero-allocation fast path.
- **UI surfaces**: `UIAssemblerWindow` widens automatically for extra inputs/products while keeping vanilla `servingBox` interaction intact, `UILabWindow` expands assemble-mode ingredient slots on demand, `UIRecipeEntry`/`UIReplicatorWindow` render extra inputs/products dynamically, and `UITechNode`/`UITechTip` expand cost slots beyond 6 items.

## Capability: Low-Level Registration

```csharp
mod.RegisterRecipe(recipeProto, CoreDataPhase.DataUpdates, "Attach example recipe");
```

Pass a local `ProtoStableId` as the second argument to `mod.RegisterRecipe` for stable allocation. Inside a data callback use `data.RegisterRecipe(proto)`. Both return the original object. `Recipes.Register(...)` remains a thin entry over `ProtoRegistration.RegisterRecipe(...)`. Recipe type or machine-use restrictions are not owned here; they belong to GameEnums.

## What This Block Does Not Own

- It does not create `RecipeProto` automatically; authors still prepare recipe fields according to DSP semantics.
- It does not own custom recipe types or machine-use restrictions; those belong to GameEnums.
- It does not own tech unlocks, tutorial chains, or player convenience pages.

## Examples

- `Examples/RecipeAuthoringChain.md`
- `Examples/RecipeAuthoringChainExample.cs`
- `Examples/RecipeProjection.md`
- `Examples/RecipeProjectionExample.cs`
