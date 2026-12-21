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
