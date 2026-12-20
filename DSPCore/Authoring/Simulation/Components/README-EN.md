# Entity Components

The Components module lets mods attach custom logic to concrete entities inside a planet factory. Authors can use `mod.Component<TComponent>(...)` for components with parameterless constructors, and pass a factory when construction needs full context. DSPCore creates components when matching entities are built, then forwards removal, factory ticks, and save import/export lifecycle calls.

## What This Module Provides

- Mods do not need to patch `PlanetFactory.CreateEntityLogicComponents` and `RemoveEntityWithComponents` individually.
- One entity can host multiple DSPCore components identified by stable IDs, and component state is stored in the `.dspcore` sidecar.
- If a planet factory is not loaded during save import, DSPCore keeps pending data and restores it after `GameData.GetOrCreateFactory`.
- DSPCore allocates sparse tables per planet on demand and preserves the vanilla `EntityData` layout. Restore rechecks component predicates. Removing an entity clears pending data so a reused ID starts clean.
- On entity removal, save reload or game teardown, DSPCore detaches the old components before calling `OnRemoved()` on each. Release resources and unsubscribe there. One failing callback does not interrupt the others.

## Capability: Short Component Registration

```csharp
mod.Component<ExampleCounterComponent>(
    componentId: "com.example.counter",
    itemId: 9554);
```

`mod.Component<TComponent>(...)` creates the component with a parameterless constructor and writes `componentId`, `PlanetFactory`, and entity id into the component context. Use `mod.Component(componentId, factory, itemId: 9554)` when construction needs `PlanetFactory`, entity id, `PrefabDesc`, or prebuild id directly. `mod.ComponentForItem<TComponent>(componentId, itemKeyOrQualifiedKey)` defers registration until prototype resolution and logs a warning if the key is unknown. Use `Components.TryGet<TComponent>(factory, entityId, out var component)` to look up an attached instance.

## Boundaries

- Components do not create vanilla `AssemblerComponent`, `StationComponent`, or other native components automatically.
- Component IDs must stay stable. Changing an ID creates a new save block.
- The current lifecycle covers power, factory logic, and post phases; it is not a replacement for every vanilla component internal tick.
- Supply a nonempty component ID, a valid factory and at least one of `itemId`, `modelIndex` or `predicate`. All supplied conditions must match. Omitting all three throws `ArgumentException`.
- Re-registering the same component ID for the same owner replaces the old descriptor and rebuilds match indices; another mod claiming that ID gets `InvalidOperationException` and the original descriptor and snapshot stay intact. A factory returning null skips creation without recording an error and is retried on later matching entities.

## Examples

- `Examples/EntityComponent.md`
- `Examples/EntityComponentExample.cs`
