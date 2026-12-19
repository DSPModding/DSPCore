# Planet Systems

The Planets module lets mods create one system per loaded `PlanetFactory`. Authors can use `PlanetSystems.Register<TSystem>(...)` for systems with parameterless constructors, and use `PlanetSystemDescriptor` when construction needs the `PlanetFactory` immediately. DSPCore forwards factory creation, local planet rendering, factory ticks, and sidecar save lifecycle calls.

## What This Module Provides

- Mods do not need to maintain their own `planetId -> system` dictionaries and delayed load restore logic.
- Data for unloaded planet factories is kept pending during import and restored when the factory loads.
- If planet system data is missing on load, DSPCore creates fresh systems for loaded factories. Each detached system receives one `Free()` call.
- A new game keeps the system and initial values of an already created birth factory. If the factory loads later, its system initializes then. Reusing a planet ID with a different factory does not carry over state.
- Planet systems are suitable for planet-wide caches, projection state, building scan indices, and cross-entity scheduling.

## Capability: Short Planet System Registration

```csharp
PlanetSystems.Register<ExamplePlanetSystem>(
    systemId: "com.example.planet-cache",
    ownerModGuid: "com.example.my-mod");
```

`Register<TSystem>(...)` creates the system with a parameterless constructor and writes `systemId` and `PlanetFactory` into the system context. Use `PlanetSystems.Register(new PlanetSystemDescriptor(...))` when construction needs to read `PlanetFactory` immediately.

## Boundaries

- A planet system is initialized only after a `PlanetFactory` exists.
- `DrawUpdate` is forwarded after local planet `FactoryModel.OnCameraPostRender`.
- Planet systems do not replace star or galaxy state; use the Galaxy module for cross-planet state.
- System IDs and owner mod GUIDs must be non-empty, and the factory cannot be null; invalid descriptors throw `ArgumentException` when constructing `PlanetSystemDescriptor` or registering them, and `Register(null)` throws `ArgumentNullException`.
- Re-registering the same system ID for the same owner replaces the old descriptor; another mod claiming that ID gets `InvalidOperationException` and the original descriptor and snapshot stay intact. `PlanetSystemRegistry.TryGet(null)` or an empty ID returns `false`. `GetAll()` returns a read-only snapshot; a factory returning null skips that attempt without recording an error and is retried on the next factory creation/load check.

## Examples

- `Examples/PlanetSystem.md`
- `Examples/PlanetSystemExample.cs`
