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

Use `Vanilla.Item.铁块`, `Vanilla.Recipe.铁块` and `Vanilla.Tech.电磁学` in code. Identifiers use language-independent game keys. Repeated technology names have an ID suffix.

For file mode call `mod.ImportContent(File.ReadAllText(mod.Resources.ResolvePath("content.json")))` once after binding in `Awake`. Open the [sample](Examples/content.json) in the [layout editor](../../../../tools/DSPCore.LayoutEditor/README-EN.md), move cells or edit connections, export “模组内容 JSON” and replace the file before the next launch. Avoid duplicate declarations in code.

- Use `format: "dspcore-content"` and `schemaVersion: 1`. IDs from 1 to 11999 must be unique within each table. A local `key` creates a prototype in Data. References use the file ID and resolve through the stable key. Use `target` for existing stable keys. With neither field the ID addresses an existing prototype directly, typically a vanilla one.
- Give each custom tab a file slot of at least 3. Supply a title to register a local ID, or only the slot and qualified ID to use another mod's page. Grid indices encode file slot, row and column. Zero hides the entry. Pages 1 and 2 are vanilla.
- Supply item type, stack size, icon, tag and cell. Buildings use `prefabPath` instead of type. Recipes pair input and output arrays with quantity arrays and use ticks for `timeSpend`. Technologies use points per hash in `itemPoints` and total hashes in `hashNeeded`.
- DataUpdates edits existing item cells and build indices, recipe cells and technology names, positions, pages, visibility, prerequisites, unlocks and hash totals. Invalid declarations fail before registration. Check logs for missing phase targets. Supply translations and assets separately.
