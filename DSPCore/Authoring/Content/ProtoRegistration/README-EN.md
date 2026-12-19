# Proto Registration

The ProtoRegistration block lets a mod register DSP protos such as `ItemProto`, `RecipeProto`, `TechProto`, and `TutorialProto` into DSPCore data phases. DSPCore then writes them to LDB at a shared runtime point and rebuilds derived caches.

## What This Block Gives You

- You do not need every mod to find its own LDB insertion timing, mutate `ProtoSet` manually, or remember every cache rebuild.
- You can express ordering through `Data`, `DataUpdates`, and `DataFinalFixes` callbacks: declare first, adjust across mods, then apply final fixes. This is close to Factorio's data.lua / data-updates.lua / data-final-fixes.lua flow.
- After applying protos, DSPCore rebuilds key item, model, recipe, signal, icon, and index caches, reducing cases where data exists but UI or derived indices are stale.
- New content can declare a stable identity with `ProtoStableId`. Authors provide a stable key and an optional preferred int; DSPCore resolves it to the actual runtime int ID and persists that mapping, reducing cross-mod ID conflicts and future rename migration breaks.
- Legacy LDBTool `PreAddProto` / `PostAddProto` calls bridge to ProtoRegistration for migration.
- `Protos` remains as a compatibility/short alias; new documentation and examples prefer `ProtoRegistration`.

## Capability: Register Data Phase Callbacks

The recommended pattern is to register data phase callbacks during startup. DSPCore passes a `ProtoPhaseContext` when the phase runs, and you register items, recipes, techs, or final fixes inside that callback.

```csharp
ProtoRegistration.Data("com.example.my-mod", data =>
{
    data.RegisterItem(itemProto, "Declare base item");
});

ProtoRegistration.DataUpdates("com.example.my-mod", data =>
{
    data.RegisterRecipe(recipeProto, "Attach recipe after item declarations");
});

ProtoRegistration.DataFinalFixes("com.example.my-mod", data =>
{
    data.RegisterTutorial(tutorialProto, "Final tutorial chain fix");
});
```

Use `priority` to adjust order inside the same phase. Lower values run earlier; equal priorities keep registration order.

Register callbacks before their phase starts. During a callback you can still declare protos for the current phase and register callbacks or protos for a phase that has not started. Adding a callback once its phase starts, or a proto once that phase's callbacks finish, throws `InvalidOperationException` without changing the object's ID or the mapping file.

## Capability: Directly Register New Proto Objects

Typed direct entries remain available for compatibility and simple declarations. New code that needs data lifecycle semantics should prefer the callback pattern above.

```csharp
ProtoRegistration.RegisterItem(itemProto, "com.example.my-mod");
ProtoRegistration.RegisterRecipe(recipeProto, "com.example.my-mod", CoreDataPhase.DataUpdates);
ProtoRegistration.RegisterTech(techProto, "com.example.my-mod");
ProtoRegistration.RegisterTutorial(tutorialProto, "com.example.my-mod");
```

Use the generic direct entry when you need to specify the type or record a purpose:

```csharp
ProtoRegistration.Register(typeof(ItemProto), itemProto, "com.example.my-mod", CoreDataPhase.Data, ProtoKind.Item, "new building item");
```

## Capability: Use Stable Proto Identity

Keys are scoped to the mod and proto kind. Registration returns an ID immediately. DSPCore checks `DSPCore/StableProtoIds.tsv`, aliases and the preferred ID in that order. New keys use FNV-1a and circular linear probing. Registration order breaks ties. Fixed registrations keep their IDs. Exhaustion and collisions with assigned IDs produce errors.

The owner GUID must be nonempty and contain no control characters. GUIDs, stable keys and model `PrefabPath` values are each limited to 1024 UTF-8 bytes. An immediate mapping write failure throws without claiming IDs or publishing aliases. Phase batches have already returned IDs to callers, so a failed batch write throws but keeps the assignments for the next flush to retry. Shrinking a model range releases the old tail. Unchanged mappings do not trigger a rewrite.

Items, techs and tutorials use `9000..11999`. Recipes prefer `9000..9999` because vanilla crafting counters above this range can overlap collection counters. The fallback is `10000..11999`. Standalone signals use free, unreserved slots in `1..999`. Encoded icons reach `59999` and use `ProtoIdRemapTable.MapEncodedSignal`. Models prefer `1000..1499` and can extend through `2047`.

`ProtoIds.GetSnapshot()` contains applied canonical identities and new fixed IDs. `ProtoIds.Compare(remote)` compares assignments. `ProtoIds.Resolve(saved)` builds a single-step mapping. `TryMap` returns false for missing identities. `data.RegisterLegacyId(kind, key, savedId, migration)` and `RegisterLegacyBuildingModel(itemKey, modelKey, savedModelIndex, migration)` declare rules for identified legacy formats. After identifying the format, call [`Saves.ActivateLegacyProtoIds`](../../Simulation/Saves/README-EN.md#translating-ids-in-private-data) for this load. If an old model number now belongs to a vehicle, use a building-specific rule. Pass both original IDs to `TryMapBuildingModel`. Only the matching item and model pair uses that rule.
`ProtoIds.GetLegacyIds()` returns an immutable snapshot taken at call time. `savedId` must be within the valid ID range for its proto kind; declaring a different `savedId` for the same mod, migration and identity, or mapping one source ID to another stable key, throws without adding a rule. Public snapshot and remap entries reject `null` inputs, and snapshot construction also rejects sequences containing `null` elements.

Building rules recover the saved item ID through its primary key or a declared alias. `savedModelIndex` starts the old range. Each variant maps by offset over the length of the current model range. A matching building rule takes precedence over global model mappings even when the model ID stays the same. Activated rules that map a pair to the same target apply once. Conflicting targets or an old range outside 1–2047 block the load.

```csharp
ProtoRegistration.Data("com.example.my-mod", data =>
{
    data.RegisterItem(
            itemProto,
            ProtoStableId.Of("example-machine", preferredId: 9501),
            "Declare stable machine item")
        .SetBuildBar(category: 3, row: 1, index: 5);
});
```

If a stable key was renamed in a newer version, pass the old key as an alias:

```csharp
ProtoStableId.Of("example-machine-v2", preferredId: 9501, "example-machine");
```

Direct entries also support stable identity:

```csharp
ProtoRegistration.RegisterRecipe(
    recipeProto,
    "com.example.my-mod",
    ProtoStableId.Of("example-machine-recipe", preferredId: 9502));
```

Registrations without a stable identity still use the supplied `Proto.ID`. If they duplicate existing LDB data or another registration in the `Data` phase, DSPCore treats that as a registration error instead of silently replacing existing content. Cross-mod mutation or explicit replacement belongs in `DataUpdates` / `DataFinalFixes`.

For each type and ID in a phase, the first valid declaration wins. An entry that fails validation before insertion is excluded from LDB, later phase lookups and registered-proto preload without blocking valid neighbors. Do not change assigned IDs after registration: DSPCore rejects the altered object but retains the original assignment. Validation cannot undo in-place edits to objects already in LDB.

Multi-variant models are validated as a contiguous range. An invalid ID or path on any variant rejects the whole range without affecting neighboring ranges. This does not roll back the associated item; authors must still ensure items reference valid models.

## Capability: Set Item Or Recipe Cells

`GridIndex` is the native game field on `ItemProto` and `RecipeProto`. It decides the cell where an item or recipe appears inside its page.

If the item or recipe should appear on a DSPCore custom page, register the page through Tabs first, then generate the `GridIndex` from the returned `TabSlot`:

```csharp
TabSlot machinesTab = Tabs.AddTab(
    id: "example-machines",
    ownerModGuid: "com.example.my-mod",
    title: "ExampleMachines",
    iconId: "example-machines-icon");

itemProto.GridIndex = ProtoRegistration.GetGridIndex(machinesTab, row: 1, index: 5);
recipeProto.GridIndex = ProtoRegistration.GetGridIndex(machinesTab, row: 1, index: 5);
```

If the item or recipe should stay on a vanilla page, use the vanilla tab category value directly:

```csharp
itemProto.GridIndex = ProtoRegistration.GetGridIndex(tab: 1, row: 2, index: 3);
```

`TabSlot` is the page slot. `GridIndex` is the item or recipe cell field. Do not treat them as the same concept.

## Capability: Choose A Data Phase

- `CoreDataPhase.Data` / `ProtoRegistration.Data(...)`: initial declarations, suitable for new protos and base fields.
- `CoreDataPhase.DataUpdates` / `ProtoRegistration.DataUpdates(...)`: cross-mod data updates, suitable for changes that depend on other declarations.
- `CoreDataPhase.DataFinalFixes` / `ProtoRegistration.DataFinalFixes(...)`: final fixes before derived caches are rebuilt.

Do not put everything into `DataFinalFixes`. Use it only for work that truly depends on earlier declarations being complete.

## What DSPCore Does After The Call

- Startup only records data phase callbacks and direct registrations; it does not write LDB immediately.
- When runtime enters a phase, it first executes callbacks for that phase by `priority` and registration order.
- Protos registered through `ProtoPhaseContext` are assigned to the currently executing phase.
- Registrations with `ProtoStableId` resolve the final runtime int ID before insertion: existing mapping first, then aliases, then preferred int, then custom ID allocation.
- Runtime then reads registrations by phase and groups them by concrete Proto type before writing them to the matching LDB `ProtoSet`.
- The `Data` phase no longer allows duplicate int IDs without a stable identity to silently replace existing content; those conflicts are recorded as structured exceptions in Errors and logs.
- If no matching LDB `ProtoSet` is found, that group is skipped and logged.
- Each phase is applied only once, so repeated runtime triggers do not reinsert the same phase.
- After final fixes, DSPCore rebuilds LDB indices, item derived caches, model derived caches, recipe derived caches, custom recipe types, signal indices, and icon caches.

## Capability: Describe Vanilla Data Reads

`DspCore.Vanilla.GetItem(...)`, `GetRecipe(...)`, and `GetTech(...)` return the older read descriptors. New direct phase lookup and mutation should use `ProtoPhaseContext.FindItem(...)` / `FindRecipe(...)` or `data.Access`. See [ProtoAccess](../ProtoAccess/README-EN.md).

## What This Block Does Not Own

- It does not own build bar placement; call BuildBar after creating items.
- It does not own icon resource loading; call Icons when you need icon binding.
- It does not own localization strings; call Resources for text.
- It does not allocate page slots; call Tabs when you need a new page, then use the returned `TabSlot` to generate item or recipe `GridIndex` values.
- It does not own custom recipe type restrictions; call GameEnums when you need machine-use guards.
- It does not expose stable keys to vanilla saves; game runtime, LDB, UI, and arrays still use the final int ID.
- The current proto phase hook is a conservative first bridge, not the final VFPreload mid-stage lifecycle.

## Examples

- `Examples/StableProtoIdentity.md`
- `Examples/StableProtoIdentityExample.cs`
- For the full three-phase data callback pattern, see `../DataPhases/Examples/ProtoPhases.md` and `../DataPhases/Examples/ProtoPhasesExample.cs`.

When loading an optional slot, `remap.MapOrDefault(kind, id, fallback)` substitutes the fallback (default zero) for missing managed identities. Empty slots and unmanaged IDs stay intact. Use `Map` for required references.
