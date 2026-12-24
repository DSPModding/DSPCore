# Star And Galaxy Systems

Register a local key such as `storage`. DSPCore adds the bound GUID when saving, so two mods may use the same key. Legacy records without an owner are applied only when the key has one owner. Use `mod.TryGetStarSystem<T>(star, key, out var system)` to query your instance.

The Galaxy module provides star-level and galaxy-level lifecycle. Authors can use `mod.RegisterStarSystem<TSystem>(...)` or `mod.RegisterGalaxySystem<TSystem>(...)` for systems with parameterless constructors, and pass factories when construction needs `StarData` or `GalaxyData` immediately. DSPCore creates systems after galaxy data exists, then forwards `SpaceSector.GameTick` updates and sidecar saves.

## What This Module Provides

- Mods do not need to maintain `starId -> system` maps and galaxy singleton state themselves.
- Star systems and galaxy systems use stable system IDs in saves.
- Suitable for galaxy-wide caches, interstellar events, star-level scans, and cross-planet scheduling.

## Capability: Short Star / Galaxy System Registration

```csharp
mod.RegisterGalaxySystem<ExampleGalaxySystem>(
    systemId: "sample-galaxy");
```

`mod.RegisterStarSystem<TSystem>(...)` and `mod.RegisterGalaxySystem<TSystem>(...)` create systems with parameterless constructors and write `systemId` plus `StarData` / `GalaxyData` into the system context. Use `mod.RegisterStarSystem(systemId, factory)` or `mod.RegisterGalaxySystem(systemId, factory)` to read `StarData` or `GalaxyData` during construction.

`star.TryGetStarSystem<T>(systemId, out var system)` and `galaxy.TryGetGalaxySystem<T>(systemId, out var system)` only query existing instances. A null object, empty ID, type mismatch or missing instance returns `false`. After a save switch, pass the new object even when the star ID is unchanged.

## Boundaries

- The current update hook is space sector tick, not UIStarmap rendering.
- Planet factory logic belongs in the Planets module.
- System IDs must stay stable.
- An empty system ID or a null factory throws `ArgumentException` at registration.
- Re-registering the same system ID for the same owner replaces the old descriptor.
- A galaxy or star factory returning null skips that attempt without recording an error and is retried on later ticks/checks; a throwing factory is reported once and suppresses retries within the same descriptor snapshot to avoid per-frame error storms.
- A null slot in `stars` neither blocks other stars nor caches the ensure as complete; once that slot receives star data, the next tick or `EnsureGalaxy` creates the missing systems.
- Reentrant `GalaxyLifecycleRuntime.ClearAllState()` inside a system's `Init()` aborts the outer ensure immediately without writing cached state; system descriptors registered during callbacks are initialized in the same ensure pass, with a bounded pass count to prevent infinite registration.
- Save import rejects negative galaxy or star record counts with `InvalidDataException`, leaving neither partial records nor corrupted existing state.

Each galaxy and star system instance initializes once in a new game. Leaving the game clears the session's system references and pending data.

## Examples

- `Examples/GalaxyLifecycle.md`
- `Examples/GalaxyLifecycleExample.cs`
