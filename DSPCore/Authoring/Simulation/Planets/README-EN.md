# Planet Systems

Register a local key such as `storage`. DSPCore adds the bound GUID when saving, so two mods may use the same key. Legacy records without an owner are applied only when the key has one owner. Use `mod.TryGetPlanetSystem<T>(factory, key, out var system)` to query your instance.

The Planets module lets mods create one system per loaded `PlanetFactory`. Authors can use `mod.RegisterPlanetSystem<TSystem>(...)` for systems with parameterless constructors, and pass a factory when construction needs the `PlanetFactory` immediately. DSPCore forwards factory creation, local planet rendering, factory ticks, and sidecar save lifecycle calls.

## What This Module Provides

- Mods do not need to maintain their own `planetId -> system` dictionaries and delayed load restore logic.
- Data for unloaded planet factories is kept pending during import and restored when the factory loads.
- If planet system data is missing on load, DSPCore creates fresh systems for loaded factories. Each detached system receives one `Free()` call.
- A new game keeps the system and initial values of an already created birth factory. If the factory loads later, its system initializes then. Reusing a planet ID with a different factory does not carry over state.
- Planet systems are suitable for planet-wide caches, projection state, building scan indices, and cross-entity scheduling.

## Capability: Short Planet System Registration

```csharp
mod.RegisterPlanetSystem<ExamplePlanetSystem>(
    systemId: "sample-planet-cache");
```

`mod.RegisterPlanetSystem<TSystem>(...)` creates the system with a parameterless constructor and writes `systemId` and `PlanetFactory` into the system context. Use `mod.RegisterPlanetSystem(systemId, factory => new MySystem(factory))` when construction needs to read `PlanetFactory` immediately. Look up an instance with `factory.TryGetPlanetSystem<MySystem>(systemId, out var system)`.

## Boundaries

- A planet system is initialized only after a `PlanetFactory` exists.
- `DrawUpdate` is forwarded after local planet `FactoryModel.OnCameraPostRender`.
- Planet systems do not replace star or galaxy state; use the Galaxy module for cross-planet state.
- An empty system ID or a null factory throws `ArgumentException` at registration.
- Re-registering the same system ID for the same owner replaces the old descriptor. A factory returning null skips that attempt without recording an error and is retried on the next factory creation/load check.

## Examples

- `Examples/PlanetSystem.md`
- `Examples/PlanetSystemExample.cs`
