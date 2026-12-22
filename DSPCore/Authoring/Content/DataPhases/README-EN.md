# Data phases

Register callbacks on the bound mod before their phases start. DSPCore supplies a `ProtoPhaseContext` that carries the owner and phase. Use `o => o.After("other.mod").Before("last.mod")` as the second argument to order callbacks, with `o.Priority` and `o.Purpose` for priority and purpose. Lower priorities run first among available callbacks, with registration order breaking ties.

- `mod.Data(...)` declares initial content with [fluent builders](../Builders/README-EN.md).
- `mod.DataUpdates(...)` can inspect and edit earlier declarations through `data.GetItem(...)`, `data.GetRecipe(...)` or `data.GetTech(...)`.
- `mod.DataFinalFixes(...)` handles final adjustments. After in-place vanilla edits, `data.RefreshVanillaProtos()` reruns preload for vanilla protos outside DSPCore registration.
- `mod.DataPostLoad(...)` runs after model loading and derived LDB cache rebuilds. Read final prefab data here. Finish model registration by the end of final fixes.

For existing objects use `data.RegisterItem`, `data.RegisterRecipe`, `data.RegisterTech` or `data.RegisterTutorial`. Each accepts its specific proto and returns it. Late callbacks or declarations for closed phases throw `InvalidOperationException`.

Use `data.Items`, `data.Recipes` and `data.Techs` inside a callback to enumerate visible protos. Each read returns a fresh [collection snapshot](../ProtoAccess/README-EN.md). Make cross-mod changes in `DataUpdates` or `DataFinalFixes`.

## Migrating existing saves

Use a stable local key and a `preferredId` when creating an item, recipe or tech. An occupied ID may be reassigned. Declare the historical number with `data.RegisterLegacyId` for the identified source format. Use `data.RegisterLegacyBuildingModel` for a model ID specific to a building. See [stable identities](../ProtoRegistration/README-EN.md) and the [building example](Examples/BuildingMigrationExample.cs).

`data.AddBuildingModel("model-key", item, prefabPath)` inherits `item.DescFields` and `item.BuildIndex`. An absent field list becomes empty. For a new building use `data.CreateBuilding`.

## Code and file modes

Copy one [localized Vanilla.cs template](../../../../Templates/Vanilla/) into your mod project. The English template provides `Vanilla.Item.IronIngot`, `Vanilla.Recipe.IronIngot` and `Vanilla.Tech.Electromagnetism`. A suffix such as `_1` in `Vanilla.Tech.MechaCore_1` denotes the starting level. Changing the game language does not affect compiled mods.

After binding in `Awake`, choose one [import source](Examples/ContentImportExample.cs) and import each declaration once.

- `mod.ImportContentFile("content.json")` reads from the mod resource root and respects `.Assets(...)`.
- `mod.ImportEmbeddedContent("Example.Assets.content.json")` uses the assembly selected by `mod.UseResourceAssembly`, defaulting to the plugin assembly. Pass `assembly:` to override it for a single import.
- `mod.ImportContent(json)` accepts JSON text directly.

All three validate up to 16 × 1024 × 1024 characters before registering tabs and callbacks. Read failures throw. Open the [sample](Examples/content.json) in the [layout editor](../../../../tools/DSPCore.LayoutEditor/README-EN.md), move cells or edit connections, export “模组内容 JSON” and replace the file before the next launch. Avoid duplicate declarations in code.

- Use `format: "dspcore-content"` and `schemaVersion: 1`. IDs from 1 to 11999 must be unique within each table. A local `key` creates a prototype in Data. References use the file ID and resolve through the stable key. Use `target` for existing stable keys. With neither field the ID addresses an existing prototype directly, typically a vanilla one.
- Give each custom tab a file slot of at least 3. Supply a title to register a local ID, or only the slot and qualified ID to use another mod's page. Grid indices encode file slot, row and column. Zero hides the entry. Pages 1 and 2 are vanilla.
- Supply item type, stack size, icon, tag and cell. Buildings use `prefabPath` instead of type. An explicit `gridIndex` of 0 on a non-building item selects `CreateHiddenItem`. You may omit or leave empty either `iconPath` or `iconTag`. Nonempty values follow the regular item rules. Recipes pair input and output arrays with quantity arrays and use ticks for `timeSpend`. Technologies use points per hash in `itemPoints` and total hashes in `hashNeeded`.
- DataUpdates edits existing item cells and build indices, recipe cells and technology names, positions, pages, visibility, prerequisites, unlocks and hash totals. Invalid declarations fail before registration. Check logs for missing phase targets. Supply translations and assets separately.
