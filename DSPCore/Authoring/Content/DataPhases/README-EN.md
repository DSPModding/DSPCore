# Data phases

In `Awake`, register only the phases you use. A small mod can pass a lambda. For larger mods, group named callbacks by task, as in [the complete example](../Builders/Examples/PrecisionAssemblyExample.cs). Register new protos inside `CreateProtos`. Query final values in `OnProtosLoaded`, or use `ProtoIds` for ID lookups outside callbacks. Recompile mods after migrating to the four names below.

Each call immediately registers one callback. Chain settings only when needed, for example `mod.ModifyProtos(ModifyRecipes).After("other.mod").Before("last.mod").Priority(10).Purpose("Balance recipes")`. The GUIDs identify other mods in this phase. Repeated dependencies accumulate without duplicates. Among ready callbacks, lower priorities run first (default 0), then registration order. The last priority and purpose win. Changing this registration after its phase starts throws.

- `mod.CreateProtos(...)` declares initial content with [fluent builders](../Builders/README-EN.md).
- `mod.ModifyProtos(...)` can inspect and edit earlier declarations through `data.GetItem(...)`, `data.GetRecipe(...)` or `data.GetTech(...)`.
- `mod.FinalizeProtos(...)` handles final adjustments. Call `data.RefreshVanillaProtos()` only if subsequent callbacks need refreshed relationships across vanilla and mod content immediately. The normal refresh runs at the end of this phase.
- `mod.OnProtosLoaded(...)` runs after model loading and derived LDB cache rebuilds. Read final prefab data here. Register new content during CreateProtos and configure builders within their original callback. Leave native fields untouched during read-only phases.

For existing objects use `data.RegisterItem`, `data.RegisterRecipe`, `data.RegisterTech` or `data.RegisterTutorial`. Each accepts its specific proto and returns it. Late callbacks or declarations for closed phases throw `InvalidOperationException`.

Use `data.Items`, `data.Recipes` and `data.Techs` inside a callback to enumerate visible protos. Each read returns a fresh [collection snapshot](../ProtoAccess/README-EN.md). Make cross-mod changes in `ModifyProtos` or `FinalizeProtos`.

## Migrating existing saves

Use a stable local key and a `preferredId` when creating an item, recipe or tech. An occupied ID may be reassigned. Declare the historical number with `data.RegisterLegacyId` for the identified source format. Use `data.RegisterLegacyBuildingModel` for a model ID specific to a building. See [stable identities](../ProtoRegistration/README-EN.md) and the [building example](Examples/BuildingMigrationExample.cs).

`data.AddBuildingModel("model-key", item, prefabPath)` inherits `item.DescFields` and `item.BuildIndex`. An absent field list becomes empty. For a new building use `data.CreateBuilding`.

## Code and file modes

Copy one [localized Vanilla.cs template](../../../../Templates/Vanilla/) into your mod project. The English template provides `Vanilla.Item.IronIngot`, `Vanilla.Recipe.IronIngot` and `Vanilla.Tech.Electromagnetism`. A suffix such as `_1` in `Vanilla.Tech.MechaCore_1` denotes the starting level. Changing the game language does not affect compiled mods.

After binding in `Awake`, choose one [import source](Examples/ContentImportExample.cs) and import each declaration once.

- `mod.ImportContentFile("content.json")` reads from the plugin directory. `mod.ImportEmbeddedContent("Example.Assets.content.json")` uses the full manifest name in the plugin or an explicit `assembly:`.
- `mod.ImportContent(source, "content.json")` reads from a DLL, directory or bundle TextAsset. For fixed icon paths in JSON, call `source.Mount("icons", "Assets/Example/")` first.
- `mod.ImportContent(json)` accepts JSON text directly.

All three validate up to 16 × 1024 × 1024 characters before registering tabs and callbacks. Read failures throw. Open the [sample](Examples/content.json) in the [layout editor](../../../../tools/DSPCore.LayoutEditor/README-EN.md), move cells or edit connections, export “模组内容 JSON” and replace the file before the next launch. Avoid duplicate declarations in code.

- Use `format: "dspcore-content"` and `schemaVersion: 1`. IDs from 1 to 11999 must be unique within each table. A local `key` creates a prototype in CreateProtos. References use the file ID and resolve through the stable key. Use `target` for existing stable keys. With neither field the ID addresses an existing prototype directly, typically a vanilla one.
- Give each custom tab a file slot of at least 3. Supply a title to register a local ID, or only the slot and qualified ID to use another mod's page. Grid indices encode file slot, row and column. Zero hides the entry. Pages 1 and 2 are vanilla.
- Supply item type, stack size, icon, tag and grid cell. Buildings use `prefabPath` and default to Production if `type` is omitted. An explicit `gridIndex` of 0 permits hidden items to omit the icon and tag. Buildings still require both. Import rejects unknown field names. Use `assemblerRecipeTypes` with native names such as `Assemble` and registered category keys to configure an assembler.
- A legacy numeric slot requires a unique registered type before import. Shared markers 20 (recipe) and 100 (item) cannot identify a category. Use a registered recipe key for new content.
- New recipes require native numeric `type` or a registered `recipeType` key, and either positive finite `seconds` or an integer `timeSpend` of 1–21474 ticks. Pair inputs and outputs with counts. `handcraft` and `productive` default to true. The first product supplies the cell and tag unless overridden. An explicit `iconTag` uses 1–6 ASCII letters or digits. Research costs use points per hash in `itemPoints` and total hashes in `hashNeeded`.
- A tab reference without a title resolves within this mod unless qualified. If creation fails or a declaration is rejected, this file skips its updates.
- ModifyProtos edits existing item cells and build indices, recipe cells and technology names, positions, pages, visibility, prerequisites, unlocks and hash totals. Invalid declarations fail before registration. Check logs for missing phase targets. Supply translations and assets separately.
