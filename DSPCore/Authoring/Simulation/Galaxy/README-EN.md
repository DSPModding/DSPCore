# Star And Galaxy Systems

The Galaxy module provides star-level and galaxy-level lifecycle. Authors can use `GalaxySystems.RegisterStar<TSystem>(...)` or `GalaxySystems.RegisterGalaxy<TSystem>(...)` for systems with parameterless constructors, and use descriptors when construction needs `StarData` or `GalaxyData` immediately. DSPCore creates systems after galaxy data exists, then forwards `SpaceSector.GameTick` updates and sidecar saves.

## What This Module Provides

- Mods do not need to maintain `starId -> system` maps and galaxy singleton state themselves.
- Star systems and galaxy systems use stable system IDs in saves.
- Suitable for galaxy-wide caches, interstellar events, star-level scans, and cross-planet scheduling.

## Capability: Short Star / Galaxy System Registration

```csharp
GalaxySystems.RegisterGalaxy<ExampleGalaxySystem>(
    systemId: "com.example.galaxy",
    ownerModGuid: "com.example.my-mod");
```

`RegisterStar<TSystem>(...)` and `RegisterGalaxy<TSystem>(...)` create systems with parameterless constructors and write `systemId` plus `StarData` / `GalaxyData` into the system context. Use the matching descriptor when construction needs to read `StarData` or `GalaxyData` immediately.

## Boundaries

- The current update hook is space sector tick, not UIStarmap rendering.
- Planet factory logic belongs in the Planets module.
- System IDs must stay stable.
- Star and galaxy system IDs and owner mod GUIDs must be non-empty, and factories cannot be null; `StarSystemRegistry.Register` / `GalaxySystemRegistry.Register` validate these conditions, `Register(null)` throws `ArgumentNullException`, and other invalid input throws `ArgumentException`.
- Re-registering the same system ID for the same owner replaces the old descriptor; another mod claiming that ID gets `InvalidOperationException`, keeping the original descriptor and snapshot instead of silently overwriting them.
- `GetAll()` returns a read-only snapshot. A galaxy or star factory returning null skips that attempt without recording an error and is retried on later ticks/checks; a throwing factory is reported once and suppresses retries within the same descriptor snapshot to avoid per-frame error storms.
- A null slot in `stars` neither blocks other stars nor caches the ensure as complete; once that slot receives star data, the next tick or `EnsureGalaxy` creates the missing systems.
- Reentrant `GalaxyLifecycleRuntime.ClearAllState()` inside a system's `Init()` aborts the outer ensure immediately without writing cached state; system descriptors registered during callbacks are initialized in the same ensure pass, with a bounded pass count to prevent infinite registration.
- Save import rejects negative galaxy or star record counts with `InvalidDataException`, leaving neither partial records nor corrupted existing state.

Each galaxy and star system instance initializes once in a new game. Leaving the game clears the session's system references and pending data.

## Examples

- `Examples/GalaxyLifecycle.md`
- `Examples/GalaxyLifecycleExample.cs`
