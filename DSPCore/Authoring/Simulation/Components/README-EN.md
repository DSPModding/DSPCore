# Entity Components

The Components module lets mods attach custom logic to concrete entities inside a planet factory. Authors can use `Components.Register<TComponent>(...)` for components with parameterless constructors, and use `ComponentDescriptor` when construction needs full context. DSPCore creates components when matching entities are built, then forwards removal, factory ticks, and save import/export lifecycle calls.

## What This Module Provides

- Mods do not need to patch `PlanetFactory.CreateEntityLogicComponents` and `RemoveEntityWithComponents` individually.
- One entity can host multiple DSPCore components identified by stable IDs, and component state is stored in the `.dspcore` sidecar.
- If a planet factory is not loaded during save import, DSPCore keeps pending data and restores it after `GameData.GetOrCreateFactory`.
- DSPCore allocates sparse tables per planet on demand and preserves the vanilla `EntityData` layout. Restore rechecks component predicates. Removing an entity clears pending data so a reused ID starts clean.
- On entity removal, save reload or game teardown, DSPCore detaches the old components before calling `OnRemoved()` on each. Release resources and unsubscribe there. One failing callback does not interrupt the others.

## Capability: Short Component Registration

```csharp
Components.Register<ExampleCounterComponent>(
    componentId: "com.example.counter",
    ownerModGuid: "com.example.my-mod",
    itemId: 9554);
```

`Register<TComponent>(...)` creates the component with a parameterless constructor and writes `componentId`, `PlanetFactory`, and entity id into the component context. Use `Components.Register(new ComponentDescriptor(...))` when construction needs `PlanetFactory`, entity id, `PrefabDesc`, or prebuild id directly.

## Boundaries

- Components do not create vanilla `AssemblerComponent`, `StationComponent`, or other native components automatically.
- Component IDs must stay stable. Changing an ID creates a new save block.
- The current lifecycle covers power, factory logic, and post phases; it is not a replacement for every vanilla component internal tick.
- Component IDs and owner mod GUIDs must be non-empty, the factory cannot be null, and at least one of `itemId`, `modelIndex`, or `predicate` is required; omitting all three throws `ArgumentException` when constructing `ComponentDescriptor` or registering it. A predicate-only descriptor such as an explicit `predicate: _ => true` remains legal.
- Re-registering the same component ID for the same owner replaces the old descriptor and rebuilds match indices; another mod claiming that ID gets `InvalidOperationException` and the original descriptor and snapshot stay intact. `ComponentRegistry.TryGet(null)` or an empty ID returns `false`, and `Register(null)` throws `ArgumentNullException`. `GetAll()` returns a read-only snapshot that cannot be mutated through an array cast; a factory returning null skips creation without recording an error and is retried on later matching entities.

## Examples

- `Examples/EntityComponent.md`
- `Examples/EntityComponentExample.cs`
