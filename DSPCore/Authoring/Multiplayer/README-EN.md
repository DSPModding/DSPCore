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

Keep the object returned by `mod.RegisterPacket`, `mod.RegisterHostRelay`, `mod.RegisterStateChange` or `mod.RegisterPlanetData` and reuse it for sends or requests. Pass a stable local ID without a colon. DSPCore combines it with the bound GUID and uses `modGuid:localId` for registration, transmission and planet requests. Update both peers together.

## Runtime queries and subscriptions

```csharp
var finished = mod.OnPlanetLoadFinished(RefreshPlanetView);
// On mod unload
finished.Dispose();
```

Adapter declaration snapshots, dispatch, and transport registration are DSPCore internal integration rather than author-facing APIs. Mods use `Multiplayer.Write` / `Read` for payloads and `Multiplayer.IsNebulaAvailable`, `HasTransport`, `IsHost`, `IsClient`, and `Session` for runtime checks. Disposing an event handle more than once is safe, and handlers may safely unsubscribe or register other handlers from inside a callback.

Different mods can reuse a local ID. Registering the same kind and ID again replaces that mod’s handler. Old unqualified IDs dispatch only when a single owner matches that kind. Ambiguous messages are ignored. Built-in channels retain their original IDs and reserve `dspcore.mp.`. Handlers run outside the lock and can register, query, send or unsubscribe during dispatch.

## Boundaries

- The main `DSPCore` project does not reference Nebula directly. Real Nebula packet send/receive behavior is implemented by `DSPCore.NebulaAdapter`.
- A send returns `false` when the transport declines the request. Never redirect rewards or refunds to the local player when a remote recipient disconnects.
- Adapter internals stay private to DSPCore; Nebula types stay out of the main DSPCore project.
- The host accepts only live connections in the current `Connected` roster. Clients verify the current upstream connection. `SenderPlayerId` can be zero when the host ID is unknown. Use `SenderIsHost` to identify the host and validate your own permissions and arguments.
- Client sends to `All`, a local area, or a specified planet or star go through the host on registered ordinary packet routes. The host excludes the sender and preserves the original player ID and `SenderIsHost = false`. The host resolves local areas from the sender’s recorded position, checks explicit destinations and runs its handler only inside the selected area. Authoritative changes use dedicated request channels. Nebula’s native area routers discard nested DSPCore envelopes.
- A Nebula client session can start before world creation. DSPCore buffers up to 1,024 registered upstream messages with a combined payload of 4 MiB. It retains the latest snapshot per automatic channel and preserves delta order. Once both the world and initial player data are ready, it verifies the connection again. Disconnecting or changing sessions clears the buffer.
- With Nebula, `PacketTarget.Host` sends only to the host. When the host sends to itself, it invokes the regular packet handler synchronously with both `SenderIsHost` and `IsLocalEcho` set to `true`.
- Packet IDs must stay stable to avoid protocol incompatibility.

## Examples

- `Examples/SoftPacket.md`
- `Examples/SoftPacketExample.cs`

## Checking proto IDs before joining

When both peers have DSPCore and Nebula installed (DSPCore automatically lazy-loads its bundled `bridges/DSPCore.NebulaAdapter.bridge`), Nebula first compares the DSPCore version, snapshot protocol and SHA-256 mapping digest. Any mismatch rejects the connection. Only version strings are available at this stage. Check the installed mods, configuration and `StableProtoIds.tsv`. When the core version string is long, the token uses a compact `+ids` identity digest that still binds the protocol, core version and proto digest; a `CheckVersion` policy defers only mod-declaration differences.

After version negotiation the adapter writes a 32-bit byte length followed by the full proto ID snapshot payload, capped at 16 MiB. The client bridge checks it automatically. A mismatch aborts the join and logs the total and first 32 identity, ID, range or binding differences. Local assignments remain unchanged. Use `mod.RegisterModSync` for your mod’s version and settings exchange.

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

When Nebula loads the birth planet's factory, the host may still list the client as syncing. Planet requests then share the early message buffer. The client sends them once the world and player are ready. If the factory has finished loading, the response arrives after `OnPlanetLoadFinished`. Perform updates that depend on this data in your import callback.

## State-change relays, deferred join import, and player state queries

- **Bidirectional state changes**: Use `var change = mod.RegisterStateChange(packetId, apply)` with `change.Send(write)`. Clients automatically send through host relay, the host verifies the remote client sender and relays accepted (`true`) changes to all other clients, and remote-request echo loops are blocked before the writer runs. State changes received before the client session is published are buffered in arrival order and applied when the client session activates; the buffer is capped at 1024 entries or 4 MiB, dropping new arrivals with one warning. A throwing callback is reported for its mod without stopping later entries. Switching to host or leaving the session discards the buffer, and switching to another session (even while still a client) or replacing the transport during application aborts the remaining old entries so stale state cannot overwrite the new session.
- **Join-sync and `IntoOtherSave` protection**: By default, when a client imports join state during handshake, the immediately following client `GameData.NewGame` skips `IntoOtherSave` once for that mod so freshly imported state is not wiped. When a mod needs `GameMain.galaxy` to exist before applying join state, register via `options.ImportWhenWorldReady = import`: DSPCore runs `IntoOtherSave` first to clear stale state, then flushes the deferred import as soon as the client world is created—no `Update()` polling needed.
- **Read-only player location queries**: Use `Multiplayer.TryGetPlayerState(playerId, out MultiplayerPlayerState state)` or `Multiplayer.TryGetPlayerLocation(playerId, out planetId, out uPosition)` to query state supplied by the active adapter without reflecting into Nebula internals.
- Enumerate `Multiplayer.Session.Players` for the known connected players when the session was published. Each entry provides `Id`, `Username`, `IsLocal`, `IsHost`, `IsConnected`, `PlanetId`, `StarId` and universe `Position`. The local player appears once assigned an ID. Clients may only know their own player. Query again for current positions.
- **Rewards, refunds and reconnect delivery**
  - `Multiplayer.TryGetPlayerInventory(playerId, out var snapshot)` reads the inventory, delivery package and connection status. `snapshot.IsLocal` indicates live local storage. Remote references point to potentially stale adapter replicas and edits do not synchronize. Offline, only ID zero is local. A stale nonzero ID fails lookup and grants report `Unavailable`.
  - After `Multiplayer.TryGetPlayerState` succeeds, use `mod.RequestGivePlayerItem(playerId, itemId, count, o => o.ReconnectDeliveryKey = state.Username)` to save queued and in-flight grants on the host. Username keys retry automatically on reconnect and for players already online after loading. The host checks the remote username before the first send and each retry. Missing, renamed or duplicate names and reused IDs leave the grant pending. Use the username, never an order number. Usernames cannot distinguish accounts that use the same name at different times. Zero and local IDs leave the queue intact. Timeouts, disconnects and unavailable or full bags preserve outstanding counts and spray points. Retries reuse the delivery token. Only the remainder of a partial delivery gets a new token.
  - `mod.TakeLocalItem(itemId, count)` takes items from the local main inventory and immediately returns actual quantity, proliferator points and the remaining amount. Clients reject legacy remote take packets.
  - Switching worlds completes outstanding requests as `Disconnected`. Late acknowledgments and timeouts do not enqueue deliveries in the new world. Import validates the whole queue before replacing it; duplicate tokens and truncated records fail the block.
  - A named grant still checks the local username when given zero or the local player ID. If the name differs or is unknown, the host queues the grant for the named recipient and a client returns `Unavailable`. The local inventory stays unchanged.
  - `OnResult` runs once. When the host queues a balance after rejection, partial delivery, an offline recipient or a lost acknowledgment, the result is `QueuedForReconnect`. `ActualCount` and `ActualInc` give confirmed credit. The host queue owns `RemainingCount`, so do not refund it again. For unkeyed grants, callers may handle a confirmed `Rejected` or `Partial` balance. A timeout or an in-flight disconnect leaves delivery uncertain. Avoid automatic retries in that case.
  - With Nebula, the client sends an extra mecha snapshot before acknowledging each successful keyed grant or replay. The host checks the receipt in that snapshot before reducing the balance. Each inventory holds up to 16,384 unconfirmed receipts. At capacity it defers new keyed grants while continuing to answer retries. Confirmed and unkeyed receipts share a rolling in-memory cache of 256 entries. Unkeyed grants and item takes do not persist in the queue.
  - **Update DSPCore on both peers.** The handshake includes the `-inv1-r2` protocol marker. The adapter budgets the UTF-8 length of the GUID, separators and both version fields against the 123-byte WebSocket close reason limit. Restore the game save with its matching Nebula `.server` and DSPCore `.dspcore` files when present. Older mecha snapshots have no receipts for past deliveries, so upgrading cannot identify items received before an old acknowledgment was lost.
- **Pragmatic low-code sync layer (small-tolerance, minimal boilerplate)**:
  - `var sync = mod.RegisterAutoSync(id, write, read, o => o.MinIntervalSeconds = 0.5f)` registers a snapshot channel. Call `sync.MarkDirty()` on the host to schedule a throttled broadcast. Joining players receive a snapshot automatically.
  - `mod.RegisterSyncedValue<T>(id, defaultValue)` for reactive host-authoritative values with client `value.OnChanged(handler)` events;
  - `mod.RegisterHostCommand(id, executeOnHost, dirtyChannel)` for one-line client-to-host command relay that marks the associated sync channel dirty automatically.

Auto-sync defaults to a one-second interval with `RegisterJoinSync` enabled. To keep a previous save channel, pass its ID and callbacks explicitly, as in `mod.RegisterAutoSync("save", state.Export, state.Import)`. Synced values default to 0.25 seconds. For custom binary formats, create `var codec = new MultiplayerCodec<T>(write, read)` and use `mod.RegisterSyncedValue(id, defaultValue, codec)` or `mod.RegisterHostCommand(id, codec, executeOnHost)`. The host callback receives the argument followed by the sender ID. Dispose the handle from `value.OnChanged(handler)` to unsubscribe.

Nebula captures the handshake registry when it creates a room. If the current room lacks the DSPCore handshake, the host sends one initial snapshot per channel to each joining player via the registered packet handlers. A bridge that restores registration mid-session keeps using this fallback until the next room. On first installation, load the bridge before hosting or joining so Nebula registers its packet processors.

`RegisterAutoSync` and `RegisterSyncedValue` enforce a minimum broadcast interval of 50 ms. If `minIntervalSeconds` is NaN, infinite or too large for an `Int64` timer tick count, registration throws `ArgumentOutOfRangeException` without replacing the existing channel.

Re-registering the same owner, channel kind and ID retires the previous sender. Synced value IDs must be nonempty after trimming. Packet name collisions between owners or between a regular channel and the `val.` prefix used by `RegisterSyncedValue` throw `InvalidOperationException` and preserve the existing channel. The built-in string codec distinguishes null from empty. Older readers still decode null as empty. Use the newly returned channel. Each automatic join snapshot uses its channel packet ID, independently of the mod version declaration. Update both ends together. With `RegisterJoinSync` disabled the host still sends a targeted packet on join.

If Nebula lacks or declines join registration, the host sends one targeted initial snapshot per automatic channel when a remote player finishes connecting. Duplicate join notifications do not repeat the send. `RegisterModSync` version checks and settings exchange are unavailable in that mode.

`FlushNow()` bypasses throttling. `SyncToPlayer()` targets one player without consuming a pending broadcast. Both channel methods return `false` when called recursively during a send. A new `MarkDirty()` during the send remains pending. When the transport rejects a broadcast by returning `false`, the channel retries at the normal interval. If export or transmission throws, the channel reports the error and returns `false` without scheduling a retry. After recovery, mark dirty or flush explicitly. Leaving the host role, replacing the transport or changing a known host ID (including clearing it to zero) clears pending broadcasts. Initial ID assignment and roster updates preserve pending broadcasts. If the role, transport or host ID changes during export, the stale send is aborted and returns `false`.

`value.OnChanged(handler)` subscribes to notifications for local changes and for new host values received by clients. A throwing listener does not block later listeners. If a listener changes the value again, remaining listeners see only the newer value. The host marks the channel dirty before notification, so flushing inside a listener does not requeue the same change.

Both typed and parameterless `HostCommand` relays check the remote identity on the host before decoding or executing. Like `RegisterStateChange`, they require the sender to appear in the connected roster. Empty or missing rosters reject writes, including during the handshake. Zero and local IDs, echoes and senders marked as host are rejected as well.

## Inventory requests and batches

`mod.RequestGivePlayerItem(playerId, itemId, count)` defaults to zero proliferator points and no persistent delivery. Its configuration callback can set `Inc`, `OnResult`, `ReconnectDeliveryKey` and `TimeoutSeconds`. Rewards and refunds credit the recipient without debiting another player. Only the host can grant remotely, with a default receipt timeout of ten seconds. Local callbacks may run synchronously.

`mod.TakeLocalItems(costs, complete)` accepts item/count pairs. DSPCore validates the entire batch before taking items in order from the local main inventory. The completion callback runs synchronously once with full-payment status and ordered receipts. Partial payments remain debited. Recheck the quote before granting rewards and refund confirmed takes when needed.

## Aborted join imports

`options.OnJoinAborted = cleanup` notifies started immediate imports in reverse order on failure, including the throwing mod. Preflight failures invoke no cleanup. Each mod restores its own state.
