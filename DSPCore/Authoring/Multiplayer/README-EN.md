# Optional Multiplayer Bridge

During early Nebula join imports, `Multiplayer.IsClient` identifies the client on the callback thread. The player ID is zero until assigned. DSPCore commits deferred imports and cleanup exemptions only after all immediate callbacks succeed. Mods own rollback of their own changes.

Adapters implementing `IMultiplayerSessionTransport` supply `Multiplayer.Session`, `SendPacketToPlayer` and `SendPacketToOthers`. Use `OnSessionChanged`, `OnPlayerJoined` and `OnPlayerLeft` for session and host roster changes. The two-argument `RegisterPacket` callback receives payload and `MultiplayerPacketContext`. Unknown sender IDs are zero. Check the client role and `SenderIsHost` before applying host snapshots.

Only an active Nebula host can call `SendPacketToPlayer` and `SendPacketToOthers`. Client calls log a warning and return `false`. A client `SendPacket(..., MultiplayerSendTarget.All)` call is relayed through the host to the remaining clients (excluding the original sender) while preserving the original `SenderPlayerId` with `SenderIsHost` set to `false`. Targeted sends return `false` for player ID zero, an unconnected target, or zero matches after exclusion. A local host call to `SendHostRelay` dispatches with the local player ID and both `SenderIsHost` and `IsLocalEcho` set to `true`. Local dispatch returns `false` if there is no handler.

On unload, pass the original delegate to `OffSessionChanged`, `OffPlayerJoined` or `OffPlayerLeft`. Each call removes one matching subscription and returns `true` on success. An in-progress notification finishes its existing snapshot. Read `Multiplayer.Session` once when checking role and player ID across threads.

The Multiplayer module provides the soft multiplayer declarations and send abstractions without making the DSPCore main project depend on Nebula. Runtime detects loaded Nebula and lazily loads DSPCore's bundled `bridges/DSPCore.NebulaAdapter.bridge` (built by `DSPCore.NebulaAdapter`) only when needed, with zero loading and zero dependency without Nebula. Registering or unregistering a transport rejects null and refreshes `IsNebulaAvailable`; an existing custom transport no longer latches the lazy bridge state, so the bridge can activate after it is removed. Bridge retries and reactivation after deactivation reuse the loaded bridge assembly instead of calling `Assembly.Load` again.

## What This Module Provides

- Single-player mods do not receive a hard Nebula compile-time or runtime dependency through DSPCore.
- Multiplayer adapters can declare packet IDs and handling boundaries first, then a dedicated adapter can connect them to Nebula APIs.
- `Multiplayer.IsNebulaAvailable` is available for runtime branching.
- `Multiplayer.HasTransport` indicates whether a real multiplayer transport is attached; send methods return `false` without one.
- `RegisterHostRelay(...)` describes packets that should be handled and relayed by the host.
- `RegisterPlanetData(...)` describes export/import boundaries for client planet data requests.
- `RegisterClientIntoOtherSave(...)` describes initialization when a client has no multiplayer save data.
- `GetAdapterSnapshot()`, `TryGetPacket(...)`, `TryGetHostRelay(...)`, `TryGetPlanetDataRequest(...)`, and `TryGetClientSaveInitializer(...)` let standalone multiplayer adapters read declarations without depending on registry internals.
- `DispatchPacket(...)`, `DispatchHostRelay(...)`, `TryExportPlanetData(...)`, and `ImportPlanetData(...)` let adapters hand received data back to DSPCore so author handlers are invoked through one error-reporting path.
- `ApplyClientIntoOtherSaveInitializers()` can be called by adapters when a client has no multiplayer save data.
- `SendPacket(...)`, `SendHostRelay(...)`, and `RequestPlanetData(...)` send through the current transport without exposing Nebula types from the main project.

## Capability: Declare Multiplayer Boundaries

```csharp
Multiplayer.RegisterPacket(
    packetId: "com.example.sync-mode",
    ownerModGuid: "com.example.my-mod",
    handler: HandlePacket);

Multiplayer.RegisterHostRelay(
    packetId: "com.example.sync-mode",
    ownerModGuid: "com.example.my-mod",
    handleOnHost: HandleOnHost);

if (Multiplayer.HasTransport)
{
    Multiplayer.SendPacket("com.example.sync-mode", payload, MultiplayerSendTarget.LocalPlanet);
    Multiplayer.SendHostRelay("com.example.sync-mode", payload);
    Multiplayer.RequestPlanetData("com.example.planet-state", planetId);
}
```

Mods should prefer the parameter short entries for ordinary declarations. `MultiplayerPacketDescriptor`, `MultiplayerRelayDescriptor`, `MultiplayerPlanetDataDescriptor`, and `MultiplayerClientSaveDescriptor` can also be passed directly to the corresponding `Register...(...)` method for configuration-driven or batch construction.

## Capability: Adapter Declaration Reads And Dispatch

```csharp
MultiplayerBridgeSnapshot snapshot = Multiplayer.GetAdapterSnapshot();
foreach (MultiplayerPacketDescriptor packet in snapshot.Packets)
{
    // Adapter maps packet.PacketId to its own network transport.
}

// After the transport receives a packet, hand the stable id and payload back to DSPCore.
Multiplayer.DispatchPacket("com.example.sync-mode", payload);

// Call this when the host receives a packet that should be handled by the host.
Multiplayer.DispatchHostRelay("com.example.sync-mode", payload);

// Host exports planet data; the client imports it after receiving it.
if (Multiplayer.TryExportPlanetData("com.example.planet-state", planetId, out byte[] data))
{
    Multiplayer.ImportPlanetData("com.example.planet-state", planetId, data);
}
```

Adapters can also use `TryGetPacket(...)`, `TryGetHostRelay(...)`, and `TryGetPlanetDataRequest(...)` to query one declaration by stable id, or `TryGetClientSaveInitializer(...)` to query a client missing-save initializer by owner GUID.

`TryExportPlanetData(...)` returns `false` if export throws. Adapters should skip the reply in that case. A successful export may have an empty payload. Client missing-save initialization uses a snapshot, so handlers registered during a callback take effect on the next invocation.

Declaration validation and concurrency: `Register...` rejects null descriptors, empty stable IDs, empty owner mod GUIDs, and descriptors with required callbacks set to null. Registering an ID or request ID already owned by another mod throws `InvalidOperationException` and preserves the existing declaration, while the same mod replaces its own declaration. The `dspcore.mp.` prefix is reserved for DSPCore built-in channels: other mods cannot register or overwrite them, while DSPCore can still replace its own built-in handlers. The registry locks internally, returns snapshot copies, and invokes dispatch handlers outside the lock, so callbacks may safely reenter registration, lookups, nested dispatch, and internal auto-sync declaration removal. `TryGet...` and `Dispatch...` return `false` for null or whitespace IDs; `Dispatch...` converts a null payload to an empty array and a null context to the local context so built-in handlers do not hit null references, and unknown IDs return `false`.

## Boundaries

- The main `DSPCore` project does not reference Nebula directly. Real Nebula packet send/receive behavior is implemented by `DSPCore.NebulaAdapter`.
- Send methods return `false` when no transport is installed or active; callers should fall back to single-player behavior.
- Adapter entries expose declarations, dispatch, and initialization boundaries only; Nebula types stay out of the main DSPCore project.
- `Dispatch...` and planet-data import/export only invoke author handlers. They do not own network transport, permission checks, host/client role checks, or reliability policy.
- With Nebula, `MultiplayerSendTarget.Host` sends only to the host. When the host sends to itself, it invokes the regular packet handler synchronously with both `SenderIsHost` and `IsLocalEcho` set to `true`.
- Packet IDs must stay stable to avoid protocol incompatibility.

## Examples

- `Examples/SoftPacket.md`
- `Examples/SoftPacketExample.cs`

## Checking proto IDs before joining

When both peers have DSPCore and Nebula installed (DSPCore automatically lazy-loads its bundled `bridges/DSPCore.NebulaAdapter.bridge`), Nebula first compares the DSPCore version, snapshot protocol and SHA-256 mapping digest. Any mismatch rejects the connection. Only version strings are available at this stage. Check the installed mods, configuration and `StableProtoIds.tsv`. When the core version string is long, the token uses a compact `+ids` identity digest that still binds the protocol, core version and proto digest; a `checkVersion` policy defers only mod-declaration differences.

After version negotiation the adapter writes a 32-bit byte length followed by the full `ProtoIds.GetSnapshot()` payload, capped at 16 MiB. The client uses `ProtoIds.Compare(remote)` to verify the settings. On failure it logs the total and the first 32 identity, ID, range or binding differences and throws. Local assignments remain unchanged. Other transports can use `ProtoIdSnapshot.Write`, `Read` and `Compare` directly without Nebula types.

## Join settings and planet loads

Register during startup with `Multiplayer.RegisterModSync(guid, version, exportJoinState, importJoinState, checkVersion)` or `mod.RegisterModSync(version, ...)`. Reusing a GUID replaces its declaration. Without registrations the adapter keeps the previous version and snapshot format. Otherwise it hashes ordinally sorted GUID/version pairs and follows the snapshot with a length-prefixed settings block of up to 16 MiB. Each entry has a GUID, version and length-prefixed payload.

Both peers need the same registrations and exact versions by default. A custom `checkVersion(host, local)` can defer a mod digest mismatch to per-mod validation. The client checks every entry before invoking import callbacks in GUID order. Each callback reads only its payload. An exception stops the join and identifies the mod. Earlier callbacks may already have run, so validate your payload before applying it.

Use `Multiplayer.Write` and `Read` for binary payloads. `SendPacket`, `SendHostRelay`, `SendPacketToPlayer` and `SendPacketToOthers` also accept a writer callback. The two-argument host relay handler receives the payload and sender context.

Pass `autoSyncOnPlanetLoad: true` to `RegisterPlanetData` to request data when the client starts loading a planet. Until the factory is ready, only the latest response for each request ID and planet is kept. Completion drains it before `OnPlanetLoadFinished` handlers run. Allocating a factory does not end buffering. Responses outside a load and manual registrations import immediately. Session end and game teardown discard pending data. Subscribe with `OnPlanetLoadRequest` and `OnPlanetLoadFinished`, then remove the same delegates with the matching `Off` methods. See [SoftPacketExample.cs](Examples/SoftPacketExample.cs).

## State-change relays, deferred join import, and player state queries

- **Bidirectional state changes**: Use `Multiplayer.RegisterStateChange(packetId, guid, Func<BinaryReader, bool> apply)` (or `mod.RegisterStateChange`) with `Multiplayer.SendStateChange(packetId, write)`. Clients automatically send through host relay, the host verifies the remote client sender and relays accepted (`true`) changes to all other clients, and remote-request echo loops are blocked automatically. State changes received before the client session is published are buffered in arrival order and applied when the client session activates; the buffer is capped at 1024 entries or 4 MiB, dropping new arrivals with one warning. A throwing callback is reported for its mod without stopping later entries. Switching to host or leaving the session discards the buffer, and switching to another session (even while still a client) or replacing the transport during application aborts the remaining old entries so stale state cannot overwrite the new session.
- **Join-sync and `IntoOtherSave` protection**: By default (`ModSyncDescriptor.SkipIntoOtherSaveOnClient = true`), when a client imports join state via `ImportJoinState` during handshake, the immediately following client `GameData.NewGame` skips `IntoOtherSave` once for that mod so freshly imported state is not wiped. When a mod needs `GameMain.galaxy` to exist before applying join state, register via `Multiplayer.RegisterModSyncWhenWorldReady(...)` (or `mod.RegisterModSyncWhenWorldReady(...)`): DSPCore runs `IntoOtherSave` first to clear stale state, then flushes `ImportWhenWorldReady` as soon as the client world is created—no `Update()` polling needed.
- **Read-only player location queries**: Use `Multiplayer.TryGetPlayerState(playerId, out MultiplayerPlayerState state)` or `Multiplayer.TryGetPlayerLocation(playerId, out planetId, out uPosition)` when the active transport implements `IMultiplayerPlayerStateProvider` (implemented by `DSPCore.NebulaAdapter`), removing the need to reflect into Nebula internals.
- **Host-side remote player inventory & reconnect pending delivery queue**:
  - `Multiplayer.TryGetPlayerInventory(playerId, out PlayerInventorySnapshot snapshot)` reads local or remote player inventory, delivery package, and live connection status;
  - `Multiplayer.RequestGivePlayerItem(playerId, itemId, count, inc, onResult, reconnectDeliveryKey)` performs an acknowledged item delivery to a remote client, persisting undelivered items into the host save queue when `reconnectDeliveryKey` is provided and delivering automatically on reconnect when the key matches the username. For custom keys the host verifies the remote player and calls `Multiplayer.DeliverPendingPlayerItems(playerId, key)`. Zero and local IDs leave the queue intact. Timeouts, disconnects and not-yet-ready joins retry on a timer with a fresh request id while a stable delivery token caches the client receipt so lost-ACK retries never duplicate items; partial or full-package rejections keep the remaining quantity and uncredited proliferator points queued;
  - `Multiplayer.RequestTakePlayerItem(playerId, itemId, count, onResult)` performs an acknowledged item take from a remote client.
  - Switching worlds completes outstanding requests as `Disconnected`. Late acknowledgments and timeouts do not enqueue deliveries in the new world. Import validates the whole queue before replacing it; duplicate tokens and truncated records fail the block.
  - The client retains the last 256 receipts in memory. Retries are deduplicated only while the receipt is still available, including across player ID reassignment. Restarting the process clears these receipts.
- **Pragmatic low-code sync layer (small-tolerance, minimal boilerplate)**:
  - `mod.RegisterAutoSync(saveHandler, minIntervalSeconds)` / `mod.RegisterAutoSync(id, write, read, minIntervalSeconds)` for throttled host-authoritative snapshot broadcasts and automatic join sync;
  - `mod.SyncValue<T>(id, defaultValue)` for reactive host-authoritative values with client `Changed` events;
  - `mod.RegisterHostCommand(id, executeOnHost, dirtyChannel)` for one-line client-to-host command relay that marks the associated sync channel dirty automatically.

`RegisterAutoSync` and `SyncValue` enforce a minimum broadcast interval of 50 ms. If `minIntervalSeconds` is NaN, infinite or too large for an `Int64` timer tick count, registration throws `ArgumentOutOfRangeException` without replacing the existing channel.

Re-registering the same owner, channel kind and ID retires the previous sender. Synced value IDs must be nonempty after trimming. Packet name collisions between owners or between a regular channel and the `val.` prefix used by `SyncValue` throw `InvalidOperationException` and preserve the existing channel. The built-in string codec distinguishes null from empty. Older readers still decode null as empty. Use the newly returned channel. Each automatic join snapshot uses its channel packet ID, independently of the mod version declaration. Update both ends together. With `registerJoinSync` disabled the host still sends a targeted packet on join.

`FlushNow()` bypasses throttling. `SyncToPlayer()` targets one player without consuming a pending broadcast. Both channel methods return `false` when called recursively during a send. A new `MarkDirty()` during the send remains pending. When the transport rejects a broadcast by returning `false`, the channel retries at the normal interval. If export or transmission throws, the channel reports the error and returns `false` without scheduling a retry. After recovery, mark dirty or flush explicitly. Leaving the host role, replacing the transport or changing a known host ID (including clearing it to zero) clears pending broadcasts; initial ID assignment and roster updates do not. If the role, transport or host ID changes during export or send, the stale-session send is aborted and returns `false`. Host snapshots for `AutoSync`/`SyncedValue` that arrive before the client session is published (for example during handshake) keep the latest payload and apply it once when the client session activates; switching to another role or replacing the transport discards the buffer.

`Changed` fires for local changes and for new host values received by clients. A throwing listener does not block later listeners. If a listener changes the value again, remaining listeners see only the newer value. The host marks the channel dirty before notification, so flushing inside a listener does not requeue the same change.

Both typed and parameterless `HostCommand` relays check the remote identity on the host before decoding or executing. Like `RegisterStateChange` and `HostRequestStream`, they require a valid remote identity: a nonempty roster must contain the sender, while an empty roster accepts a nonzero, non-local, non-echo sender not marked as host during the handshake window between join and `Connected`. Missing rosters reject writes. Zero and local IDs, echoes and senders marked as host are rejected as well.

## Ordered requests and inventory batches

Each `HostRequestStream` tracks one sequence per sender. Write a nonzero room ID and a positive increasing sequence as two Int64 values before the body. Call `requests.Dispatch(bytes, context, room, maxLength, handle)` in a host relay after checking world readiness. The byte limit includes the 16-byte header. Dispatch rejects echoes, wrong roles, senders failing remote identity validation, stale rooms and repeats: a nonempty roster must contain the sender, while an empty roster accepts a valid remote identity and a missing roster rejects. A valid sequence is consumed before the handler runs. Call Remove on departure and Clear on world changes.

`Multiplayer.RequestTakePlayerItems(player, costs, complete)` accepts item/count pairs. The completion callback receives full-payment status and ordered receipts, including partial takes. Recheck the quote before granting rewards and refund confirmed takes when needed. Local callbacks can run immediately.

Use `new SnapshotPublisher(write, body => Send(name, body))` for periodic full snapshots. Call `Publish()` on the same thread. The sender must consume `body` before returning. Reused buffers skip unchanged sends and failed sends preserve the previous baseline. Call `Invalidate()` on a world change.
