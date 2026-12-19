# Data Phases

For existing saves, call `data.AddItem`, `AddRecipe` and `AddTech` in `Data` with original IDs from 1 to 11999 and localization keys. The two colors set the cargo face and side. Leave the recipe icon empty to inherit the first product icon. Batch insertion reports ID collisions.

DataPhases owns the author-facing four-phase lifecycle: `Data`, `DataUpdates`, `DataFinalFixes`, and `PostLoad`.

- `Data`: initial declarations, usually for a mod's own item, recipe, tech, tutorial, and other protos.
- `DataUpdates`: cross-mod adjustments, where authors can inspect and modify data registered by earlier phases through `ProtoPhaseContext.FindItem(...)` / `FindRecipe(...)` or `data.Access`.
- `DataFinalFixes`: final fixes before system insertion and cache rebuilds. Mods that mutate vanilla protos in place can call `data.RefreshVanillaProtos()` (or `Protos.RefreshVanillaProtos()`) to re-preload non-DSPCore vanilla protos safely.
- `PostLoad` (registered via `mod.DataPostLoad(...)` / `Protos.DataPostLoad(...)`, with full `after`/`before` and `priority` ordering): runs after DSPCore finishes mounting AssetBundle models and rebuilding all derived LDB caches, removing the need for manual `VFPreload.InvokeOnLoadWorkEnded` `HarmonyAfter` patches.

`ProtoPhaseContext.RegisterItem(ItemProto)`, `RegisterRecipe(RecipeProto)`, `RegisterTech(TechProto)`, and `RegisterTutorial(TutorialProto)` return the original object, so phase callbacks can keep chaining icon, build-bar, or other author metadata calls. The `object` overloads remain as low-level compatibility entries.

Fixed-ID declarations validate arguments before registration and do not register a proto or allocate a stable model ID on failure: `data` must not be `null`; `AddItem` requires a positive `stackSize`; `AddBuildingModel` requires a non-null `item`, non-blank `prefabPath`, and non-null `descFields` before allocating the model; `AddRecipe` requires non-null, non-empty arrays of matching lengths, positive `ticks` and item IDs/counts, and copies the input arrays; `AddTech` requires non-null arrays, non-empty matching `items`/`points`, non-negative `hashes`, positive points and referenced IDs, and copies the input arrays.

`StableContent.AddBuildingModel(item, stableKey, prefabPath, descFields, buildIndex)` likewise requires a non-null `item`, non-blank `prefabPath`, and non-null `descFields`.

For specific proto type registration, prefer Items, Recipes, Techs, and Tutorials. For cross-mod inspection/modification, use ProtoAccess. The low-level compatibility and aggregate entries remain under ProtoRegistration.
