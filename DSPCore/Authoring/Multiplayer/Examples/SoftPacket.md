# Soft Packet Example

Use this when a feature has multiplayer state but should not make DSPCore depend directly on Nebula.

The mod declares packet, host relay, planet-data, and missing-save boundaries. A separate adapter can read `Multiplayer.GetAdapterSnapshot()` or use the `TryGet...` methods, connect those declarations to its own network transport, then call `DispatchPacket(...)`, `DispatchHostRelay(...)`, `TryExportPlanetData(...)`, or `ImportPlanetData(...)` when data is actually consumed.

Pass the bound `mod` to `SoftPacketExample.Register(mod)` at startup. The adapter passes the target mod’s GUID to `AdapterRead`.
