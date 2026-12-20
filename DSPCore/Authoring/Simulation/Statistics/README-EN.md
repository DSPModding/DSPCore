# Virtual factory statistics

Orbital factories and research hubs can use the game's production and research histories. DSPCore reserves tail slots after physical factory capacity and includes sources in galaxy and star totals, charts, storage and reference speed tips. See the [orbital factory example](Examples/OrbitalFactoryExample.cs).

## Source lifetime

During startup call `mod.RegisterVirtualStatSource("orbit.0", 0, "orbit.name")`. Use a unique local key for each source. For lookup or removal, create the descriptor with `mod.CreateVirtualStatSource(...)`, retain its `SourceKey` and call `mod.RegisterVirtualStatSource(source)`. Duplicate registrations throw. `StarIndex` is zero-based. Out-of-range declarations stay inactive in smaller galaxies. `GetAll` returns a snapshot of all declarations, so adding or removing sources while iterating does not change an obtained list. Register fixed sources at startup. For dynamic sources, register in the structure's `OnAssigned` or the mod's load callback and call `VirtualStats.Unregister(sourceKey)` in both `OnRemoved` and `OnReset`. Change registrations while simulation workers are idle.

`IsRegistered(sourceKey)` includes declarations inactive in the current galaxy; `IsRegistered`, `Unregister` and `TryGet*` return `false` for a `null` or empty key. Unregistering an existing source returns `true`, releases its production and traffic statistics and shifts later slots left. An unknown key returns `false`. You can register the same key again. Query the new statistics and avoid caching slot indices. Fixed declarations attach again on the next load, so remove save-specific declarations during reset.

If the statistics block loads first, DSPCore retains the keyed history and restores it once when the source attaches. Unregistering the source, detaching the pool or loading a save without the block clears the corresponding pending data. A corrupt pending or active history for one source is reported and discarded; that source keeps empty statistics without blocking other sources.

`TryGetFactoryStat` resolves the current `FactoryProductionStat` by key. Use `TryGetVirtualAstroId` and `TryGetFactoryStatByVirtualAstroId` for statistics UI and store stable keys across saves. Enable `IncludeTraffic` to obtain a separate transport history with `TryGetTrafficStat`. DSPCore saves histories by key in a sidecar block and omits it when no sources are active. Teardown releases all slots. Query the new objects after loading.

## Reporting and display

Add deltas to `productRegister`, `consumeRegister` or `hashRegister` after `PrepareTick` and before settlement. Vanilla serial and parallel paths advance each slot. Report each delta once and coordinate concurrent writes to the same item. Allocate sources selectively because each uses the game's full register arrays.

`GetStorageCount` reports units. `GetReferenceSpeed` and `GetConsumeReferenceSpeed` provide production and consumption per minute during statistics refresh; `NaN`, infinity and negative values are treated as zero and never reach the vanilla statistics panel. A callback exception from one source is reported while other sources keep refreshing. Include stocked items with no production yet in `ItemIds`. `FacilityItemId` selects the facility icon for speed tips and defaults to the product. Tracking targets the owning star. Physical factories, power networks and planet lists remain unchanged.

A virtual source's `DisplayNameKey` is resolved through DSPCore localization and used for planet-filter options in statistics windows; language switches and localization revision changes refresh existing option labels without duplicating virtual entries or changing stable ids and statistics curves.
