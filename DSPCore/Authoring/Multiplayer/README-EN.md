# Optional Multiplayer Bridge

During early Nebula join imports, `Multiplayer.IsClient` identifies the client on the callback thread. The player ID is zero until assigned. DSPCore commits deferred imports and cleanup exemptions only after all immediate callbacks succeed. Mods own rollback of their own changes.

DSPCore's bundled adapter attaches the multiplayer transport when Nebula is detected and loaded; mods do not implement internal transport interfaces. Use `mod.OnSessionChanged`, `mod.OnPlayerJoined` and `mod.OnPlayerLeft` for session and host roster changes; each returns an `IDisposable` that removes the subscription. The two-argument `mod.RegisterPacket` callback receives payload and `MultiplayerPacketContext`. Unknown sender IDs are zero. Check the client role and `SenderIsHost` before applying host snapshots.

Only an active Nebula host can call `packet.SendToPlayer` and `packet.SendToOthers`. Client calls log a warning and return `false`. A client `packet.Send(payload)` call is relayed through the host to the remaining clients (excluding the original sender) while preserving the original `SenderPlayerId` with `SenderIsHost` set to `false`. Targeted sends return `false` for player ID zero, the host itself, an unavailable roster or no matching live remote player. A local host call to `relay.Send` dispatches with the local player ID and both `SenderIsHost` and `IsLocalEcho` set to `true`. Local dispatch returns `false` if there is no handler.

Dispose the returned subscription handle to unsubscribe; repeated disposal is safe, and an in-progress notification finishes its existing snapshot. Read `Multiplayer.Session` once when checking role and player ID across threads.

The Multiplayer module provides author-facing soft multiplayer declarations and send abstractions without making the DSPCore main project depend on Nebula. Runtime detects loaded Nebula and lazily loads DSPCore's bundled `bridges/DSPCore.NebulaAdapter.bridge` (built by `DSPCore.NebulaAdapter`) only when needed, with zero loading and zero dependency without Nebula. The framework owns internal transport lifecycle; an existing custom transport no longer latches the lazy bridge state, and bridge retries or reactivation reuse the loaded bridge assembly.

## What This Module Provides

- Single-player mods do not receive a hard Nebula compile-time or runtime dependency through DSPCore.
- Multiplayer adapters can declare packet IDs and handling boundaries first, then a dedicated adapter can connect them to Nebula APIs.
- `Multiplayer.IsNebulaAvailable` is available for runtime branching.
- `Multiplayer.HasTransport` indicates whether a real multiplayer transport is attached; send methods return `false` without one.
- `mod.RegisterHostRelay(...)` describes packets that should be handled and relayed by the host.
- `mod.RegisterPlanetData(...)` describes export/import boundaries for client planet data requests.
- `mod.RegisterClientIntoOtherSave(...)` describes initialization when a client has no multiplayer save data.
- `mod.RegisterAutoSync(...)`, `mod.RegisterSyncedValue<T>(...)`, and `mod.RegisterHostCommand(...)` provide host-authoritative sync channels, values, and commands.
- `mod.OnSessionChanged`, `mod.OnPlayerJoined`, `mod.OnPlayerLeft`, `mod.OnPlanetLoadRequest`, and `mod.OnPlanetLoadFinished` return `IDisposable` handles that unsubscribe when disposed.
- Registration returns a sender or planet request that retains the protocol ID. Reuse it for each send.

## Registration and sending

```csharp
var mod = DspCore.Bind(this);
var packet = mod.RegisterPacket("factory-mode.v1", HandlePacket);
var relay = mod.RegisterHostRelay("factory-action.v1", HandleOnHost);
var planet = mod.RegisterPlanetData("factory-levels.v1", ExportLevels, ImportLevels);

if (Multiplayer.HasTransport)
{
    packet.Send(PacketTarget.LocalPlanet, payload);
    relay.Send(payload);
    planet.Request(planetId);
}
```

`packet.Send(payload)` broadcasts by default. To select a destination, pass `PacketTarget.Host`, `LocalPlanet`, `LocalStar`, `Planet(planetId)` or `Star(starId)` before the bytes or writer callback. Hosts can use `packet.SendToPlayer(playerId, payload)` and `packet.SendToOthers(excludedPlayerId, payload)` for targeted sends.

To use a remote protocol without registering or replacing a local handler, call `mod.CreatePacketSender(id)`, `mod.CreateHostRelaySender(id)`, `mod.CreateStateChangeSender(id)` or `mod.CreatePlanetDataRequest(id)`. Protocol IDs identify global targets and go on the wire unchanged. Registrations inherit ownership from the bound mod.

## Runtime queries and subscriptions

```csharp
var finished = mod.OnPlanetLoadFinished(planetId => changes.Invalidate());
// On mod unload
finished.Dispose();
```

Adapter declaration snapshots, dispatch, and transport registration are DSPCore internal integration rather than author-facing APIs. Mods use `Multiplayer.Write` / `Read` for payloads and `Multiplayer.IsNebulaAvailable`, `HasTransport`, `IsHost`, `IsClient`, and `Session` for runtime checks. Disposing an event handle more than once is safe, and handlers may safely unsubscribe or register other handlers from inside a callback.

Declaration validation and concurrency: registering an ID or request ID already owned by another mod throws `InvalidOperationException` and preserves the existing declaration, while the same mod replaces its own declaration. The `dspcore.mp.` prefix is reserved for DSPCore built-in channels: other mods cannot register or overwrite them. Registration and dispatch invoke handlers outside the lock, so callbacks may safely reenter registration, queries, sends, unsubscription, and internal auto-sync cleanup.

## Boundaries

- The main `DSPCore` project does not reference Nebula directly. Real Nebula packet send/receive behavior is implemented by `DSPCore.NebulaAdapter`.
- Send methods return `false` when no transport is installed or active; callers should fall back to single-player behavior.
- Adapter internals stay private to DSPCore; Nebula types stay out of the main DSPCore project.
- Send methods and planet-data import/export only invoke author handlers. They do not own network transport, permission checks, host/client role checks, or reliability policy.
- With Nebula, `PacketTarget.Host` sends only to the host. When the host sends to itself, it invokes the regular packet handler synchronously with both `SenderIsHost` and `IsLocalEcho` set to `true`.
- Packet IDs must stay stable to avoid protocol incompatibility.

## Examples

- `Examples/SoftPacket.md`
- `Examples/SoftPacketExample.cs`

## Checking proto IDs before joining

When both peers have DSPCore and Nebula installed (DSPCore automatically lazy-loads its bundled `bridges/DSPCore.NebulaAdapter.bridge`), Nebula first compares the DSPCore version, snapshot protocol and SHA-256 mapping digest. Any mismatch rejects the connection. Only version strings are available at this stage. Check the installed mods, configuration and `StableProtoIds.tsv`. When the core version string is long, the token uses a compact `+ids` identity digest that still binds the protocol, core version and proto digest; a `CheckVersion` policy defers only mod-declaration differences.

After version negotiation the adapter writes a 32-bit byte length followed by the full `ProtoIds.GetSnapshot()` payload, capped at 16 MiB. The client uses `ProtoIds.Compare(remote)` to verify the settings. On failure it logs the total and the first 32 identity, ID, range or binding differences and throws. Local assignments remain unchanged. Other transports can use `ProtoIdSnapshot.Write`, `Read` and `Compare` directly without Nebula types.

## Join settings and planet loads

Register during startup with `mod.RegisterModSync(version, configure)`. Reusing a GUID replaces its declaration. Without registrations the adapter keeps the previous version and snapshot format. Otherwise it hashes ordinally sorted GUID/version pairs and follows the snapshot with a length-prefixed settings block of up to 16 MiB. Each entry has a GUID, version and length-prefixed payload.

Call `mod.RegisterModSync("1")` for version checks alone. The following example imports immediately. To defer import, set `ImportWhenWorldReady` as the sole import callback. Combining deferred import with `ImportJoinState` or `OnJoinAborted` fails registration and preserves the previous declaration.

```csharp
mod.RegisterModSync("1", options =>
{
    options.ExportJoinState = writer => writer.Write(mode);
    options.ImportJoinState = reader => mode = reader.ReadInt32();
});
```

Both peers need the same registrations and exact versions by default. A custom `CheckVersion(host, local)` can defer a mod digest mismatch to per-mod validation. The client checks every entry before invoking import callbacks in GUID order. Each callback reads only its payload. An exception stops the join and identifies the mod. Earlier callbacks may already have run, so validate your payload before applying it.

Use `Multiplayer.Write` and `Read` for binary payloads. `packet.Send`, `relay.Send`, `packet.SendToPlayer` and `packet.SendToOthers` also accept a writer callback. The two-argument `mod.RegisterHostRelay` handler receives the payload and sender context.

Pass `autoSyncOnPlanetLoad: true` to `mod.RegisterPlanetData` to request data when the client starts loading a planet. Until the factory is ready, only the latest response for each request ID and planet is kept. Completion drains it before `mod.OnPlanetLoadFinished` handlers run. Allocating a factory does not end buffering. Responses outside a load and manual registrations import immediately. Session end and game teardown discard pending data. Subscribe with `mod.OnPlanetLoadRequest` and `mod.OnPlanetLoadFinished`, save the returned `IDisposable` handles, and dispose them when no longer needed.

## State-change relays, deferred join import, and player state queries

- **Bidirectional state changes**: Use `var change = mod.RegisterStateChange(packetId, apply)` with `change.Send(write)`. Clients automatically send through host relay, the host verifies the remote client sender and relays accepted (`true`) changes to all other clients, and remote-request echo loops are blocked before the writer runs. State changes received before the client session is published are buffered in arrival order and applied when the client session activates; the buffer is capped at 1024 entries or 4 MiB, dropping new arrivals with one warning. A throwing callback is reported for its mod without stopping later entries. Switching to host or leaving the session discards the buffer, and switching to another session (even while still a client) or replacing the transport during application aborts the remaining old entries so stale state cannot overwrite the new session.
- **Join-sync and `IntoOtherSave` protection**: By default, when a client imports join state during handshake, the immediately following client `GameData.NewGame` skips `IntoOtherSave` once for that mod so freshly imported state is not wiped. When a mod needs `GameMain.galaxy` to exist before applying join state, register via `options.ImportWhenWorldReady = import`: DSPCore runs `IntoOtherSave` first to clear stale state, then flushes the deferred import as soon as the client world is created—no `Update()` polling needed.
- **Read-only player location queries**: Use `Multiplayer.TryGetPlayerState(playerId, out MultiplayerPlayerState state)` or `Multiplayer.TryGetPlayerLocation(playerId, out planetId, out uPosition)` to query state supplied by the active adapter without reflecting into Nebula internals.
- **Host-side remote player inventory & reconnect pending delivery queue**:
  - `Multiplayer.TryGetPlayerInventory(playerId, out PlayerInventorySnapshot snapshot)` reads local or remote player inventory, delivery package, and live connection status;
  - Pass a reconnect key to `mod.RequestGivePlayerItem(playerId, itemId, count, o => o.ReconnectDeliveryKey = key)` to save queued and in-flight grants on the host. Username keys retry automatically on reconnect and for players already online after loading. For custom keys, verify the recipient and call `mod.DeliverPendingPlayerItems(playerId, key)`. Zero and local IDs leave the queue intact. Timeouts, disconnects and unavailable or full bags preserve outstanding counts and spray points. Retries reuse the delivery token. Only the remainder of a partial delivery gets a new token.
  - `mod.RequestTakePlayerItem(playerId, itemId, count, onResult)` performs an acknowledged item take from a remote client.
  - Switching worlds completes outstanding requests as `Disconnected`. Late acknowledgments and timeouts do not enqueue deliveries in the new world. Import validates the whole queue before replacing it; duplicate tokens and truncated records fail the block.
  - With Nebula, the client sends an extra mecha snapshot before acknowledging each successful keyed grant or replay. The host checks the receipt in that snapshot before reducing the balance. Each inventory holds up to 16,384 unconfirmed receipts. At capacity it defers new keyed grants while continuing to answer retries. Confirmed and unkeyed receipts share a rolling in-memory cache of 256 entries. Unkeyed grants and item takes do not persist in the queue.
  - **Update DSPCore on both peers.** The handshake includes the `-inv1` protocol marker. Restore the game save with its matching Nebula `.server` and DSPCore `.dspcore` files when present. Older mecha snapshots have no receipts for past deliveries, so upgrading cannot identify items received before an old acknowledgment was lost.
- **Pragmatic low-code sync layer (small-tolerance, minimal boilerplate)**:
  - `mod.RegisterAutoSync(saveHandler)` / `mod.RegisterAutoSync(id, write, read, o => o.MinIntervalSeconds = 0.5f)` for throttled host-authoritative snapshot broadcasts and automatic join sync;
  - `mod.RegisterSyncedValue<T>(id, defaultValue)` for reactive host-authoritative values with client `value.OnChanged(handler)` events;
  - `mod.RegisterHostCommand(id, executeOnHost, dirtyChannel)` for one-line client-to-host command relay that marks the associated sync channel dirty automatically.

Auto-sync defaults to a one-second interval with `RegisterJoinSync` enabled and a default save-handler channel ID of `save`. Synced values default to 0.25 seconds. For custom binary formats, create `var codec = new MultiplayerCodec<T>(write, read)` and use `mod.RegisterSyncedValue(id, defaultValue, codec)` or `mod.RegisterHostCommand(id, codec, executeOnHost)`. The host callback receives the argument followed by the sender ID. Dispose the handle from `value.OnChanged(handler)` to unsubscribe.

`RegisterAutoSync` and `RegisterSyncedValue` enforce a minimum broadcast interval of 50 ms. If `minIntervalSeconds` is NaN, infinite or too large for an `Int64` timer tick count, registration throws `ArgumentOutOfRangeException` without replacing the existing channel.

Re-registering the same owner, channel kind and ID retires the previous sender. Synced value IDs must be nonempty after trimming. Packet name collisions between owners or between a regular channel and the `val.` prefix used by `RegisterSyncedValue` throw `InvalidOperationException` and preserve the existing channel. The built-in string codec distinguishes null from empty. Older readers still decode null as empty. Use the newly returned channel. Each automatic join snapshot uses its channel packet ID, independently of the mod version declaration. Update both ends together. With `RegisterJoinSync` disabled the host still sends a targeted packet on join.

`FlushNow()` bypasses throttling. `SyncToPlayer()` targets one player without consuming a pending broadcast. Both channel methods return `false` when called recursively during a send. A new `MarkDirty()` during the send remains pending. When the transport rejects a broadcast by returning `false`, the channel retries at the normal interval. If export or transmission throws, the channel reports the error and returns `false` without scheduling a retry. After recovery, mark dirty or flush explicitly. Leaving the host role, replacing the transport or changing a known host ID (including clearing it to zero) clears pending broadcasts; initial ID assignment and roster updates do not. If the role, transport or host ID changes during export or send, the stale-session send is aborted and returns `false`. Host snapshots for `AutoSync`/`SyncedValue` that arrive before the client session is published (for example during handshake) keep the latest payload and apply it once when the client session activates; switching to another role or replacing the transport discards the buffer.

`value.OnChanged(handler)` subscribes to notifications for local changes and for new host values received by clients. A throwing listener does not block later listeners. If a listener changes the value again, remaining listeners see only the newer value. The host marks the channel dirty before notification, so flushing inside a listener does not requeue the same change.

Both typed and parameterless `HostCommand` relays check the remote identity on the host before decoding or executing. Like `RegisterStateChange` and `HostRequestStream`, they require a valid remote identity: the sender must appear in the connected roster. Empty or missing rosters reject writes, including during the handshake. Zero and local IDs, echoes and senders marked as host are rejected as well.

## Ordered requests and inventory batches

Each `HostRequestStream` tracks one sequence per sender. Write a nonzero room ID and a positive increasing sequence as two Int64 values before the body. Call `requests.Dispatch(bytes, context, room, handle, maxLength)` in a host relay after checking world readiness. The byte limit includes the 16-byte header. Dispatch rejects echoes, wrong roles, senders failing remote identity validation, stale rooms and repeats: the connected roster must contain the sender. Empty or missing rosters reject writes. A valid sequence is consumed before the handler runs. Call Remove on departure and Clear on world changes.

`mod.RequestGivePlayerItem(playerId, itemId, count)` defaults to zero proliferator points and no persistent delivery. Its configuration callback can set `Inc`, `OnResult`, `ReconnectDeliveryKey` and `TimeoutSeconds`. Grants and takes wait ten seconds for a remote receipt by default. Local callbacks may run synchronously.

`mod.RequestTakePlayerItems(player, costs, complete)` accepts item/count pairs. The completion callback receives full-payment status and ordered receipts, including partial takes. Recheck the quote before granting rewards and refund confirmed takes when needed. Local callbacks can run immediately.

Use `new SnapshotPublisher(write, packet.Send)` for periodic full snapshots. Call `Publish()` on the same thread. The sender must consume the writer callback before returning. Reused buffers skip unchanged sends and failed sends preserve the previous baseline. Call `Invalidate()` on a world change.

## Aborted imports and rejoins

`options.OnJoinAborted = cleanup` notifies started immediate imports in reverse order on failure, including the throwing mod. Preflight failures invoke no cleanup. Each mod restores its own state.

`mod.CreateHostRequestStream(maxLength)` sets the limit once, including the 16-byte header. Oversized or truncated headers are rejected before consuming the sequence. Pass the agreed room ID to `stream.Dispatch(payload, context, room, handle)`. Player ID reuse after departure and host changes reset the sequence. Roster refreshes retain it.
