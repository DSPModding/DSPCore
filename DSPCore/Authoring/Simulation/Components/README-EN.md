# Entity Components

`PowerUpdate` runs on worker threads in multithreaded games. Factories may run concurrently. Synchronize shared state and keep Unity UI work on the main thread. `Update` and `PostUpdate` run on the main thread between worker barriers.

Register a local key such as `storage`. DSPCore adds the bound GUID when saving, so two mods may use the same key. Legacy records without an owner are applied only when the key has one owner. Use `mod.TryGetComponent<T>(factory, entityId, key, out var component)` to query your instance.

The Components module lets mods attach custom logic to concrete entities inside a planet factory. Authors can use `mod.RegisterComponent<TComponent>(...)` for components with parameterless constructors, and pass a factory when construction needs full context. DSPCore creates components when matching entities are built, then forwards removal, factory ticks, and save import/export lifecycle calls.

## What This Module Provides

- DSPCore handles `PlanetFactory.CreateEntityLogicComponents`, `UpgradeEntityWithComponents` and `RemoveEntityWithComponents` for all registered components.
- One entity can host multiple DSPCore components identified by stable IDs, and component state is stored in the `.dspcore` sidecar.
- If a planet factory is not loaded during save import, DSPCore keeps pending data and restores it after `GameData.GetOrCreateFactory`.
- DSPCore allocates sparse tables per planet on demand and preserves the vanilla `EntityData` layout. Restore rechecks component predicates. Removing an entity clears pending data so a reused ID starts clean.
- On entity removal, save reload or game teardown, DSPCore detaches the old components before calling `OnRemoved()` on each. Release resources and unsubscribe there. One failing callback does not interrupt the others.

## Capability: Short Component Registration

```csharp
mod.RegisterComponent<ExampleCounterComponent>(
    componentId: "sample-counter",
    match: m => m.ItemId = 9554);
```

`mod.RegisterComponent<TComponent>(...)` creates the component with a parameterless constructor and writes `componentId`, `PlanetFactory`, and entity id into the component context. Use `mod.RegisterComponent(componentId, m => m.ItemId = 9554, factory)` when construction needs `PlanetFactory`, entity id, `PrefabDesc`, or prebuild id directly. `mod.RegisterComponentForItem<TComponent>(componentId, itemKeyOrQualifiedKey)` defers registration until prototype resolution and logs a warning if the key is unknown. Use `factory.TryGetComponent<TComponent>(entityId, out var component)` to look up an attached instance.

## In-place upgrades and downgrades

After `PlanetFactory.UpgradeEntityWithComponents` returns, DSPCore checks that the same entity changed item ID or model index and matches the target prototype. An unchanged entity, a different target or an exception in the original method produces no component callbacks. Both directions use the stable `componentId` as identity. Multiple IDs may share a component class.

1. DSPCore removes all instances that stopped matching from lookup and tick lists before calling `OnRemoved()` on each. A later downgrade does not recover their discarded live state.
2. Each instance that still matches keeps its state and receives `OnUpgraded(int oldProtoId, int oldModelIndex, PrefabDesc newDesc)` once. Read the new item ID from `Factory!.entityPool[EntityId].protoId` and use `newDesc` to refresh model-specific caches. To keep a counter across tiers, register one ID with a `Predicate` that matches every tier.
3. DSPCore creates newly matching components and calls `Import` for a matching pending record or `IntoOtherSave()` when none exists, followed by `OnAdded(0)`. The factory also receives prebuild ID `0`. Pending records for absent mods or unmatched components survive subsequent saves. Demolishing the entity clears its pending records.

If a predicate throws, DSPCore preserves any existing instance for that ID and skips notification or creation for this change. If the factory throws or returns null, its record stays pending. Each callback failure is reported separately. A nested upgrade, entity removal or save switch stops subsequent notifications and attachments from the outer operation so they cannot affect a reused slot.

## Boundaries

- Components do not create vanilla `AssemblerComponent`, `StationComponent`, or other native components automatically.
- Component IDs must stay stable. Changing an ID creates a new save block.
- The current lifecycle covers power, factory logic, and post phases; it is not a replacement for every vanilla component internal tick.
- Supply a nonempty component ID, a valid factory and at least one of `ItemId`, `ModelIndex` or `Predicate`. All supplied conditions must match. Omitting all three throws `ArgumentException`.
- Re-registering the same component ID for the same owner replaces the old descriptor and rebuilds match indices. A factory returning null skips creation without recording an error and is retried on later matching entities.

## Examples

- `Examples/EntityComponent.md`
- `Examples/EntityComponentExample.cs`

Component block v2 appends the owning item IDs. Loading remaps those IDs before a record can be applied. A reused entity slot with a different item receives default state. Version 1 records have no item ID and retain descriptor matching. Records for unloaded planets remain pending.
