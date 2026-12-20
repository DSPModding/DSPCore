# Interop (Cross-Mod Commands, Services & Event Bus)

`Interop` lets large Dyson Sphere Program mods communicate **without hard DLL references**, offering service discovery, zero-reference named commands (RPC), and an error-isolated topic event bus.

## What It Solves

- **Eliminates brittle reflection**: Mods no longer need `AccessTools.TypeByName` and `MethodInfo.Invoke` to integrate with other large mods.
- **Avoids tight DLL coupling**: Two mods can agree on string command IDs, event topic names, and primitive/tuple payloads without referencing each other's assemblies.
- **Isolates subscriber failures**: Exceptions thrown inside one event subscriber are recorded in `Errors` and never break the publisher or other healthy subscribers.

`TryInvoke` checks the declared result type before execution. The void overload accepts actions only. A result request must accept the command's declared return type. Signature mismatches return `false` without invoking the handler.

## Public APIs

### 1. Named Commands (Zero-Reference RPC)

- `Interop.RegisterCommand<TArg, TResult>(commandId, ownerModGuid, handler, description)`
- `Interop.RegisterCommand<TArg>(commandId, ownerModGuid, handler, description)`
- `Interop.RegisterCommand(commandId, ownerModGuid, handler, description)`
- `Interop.HasCommand(commandId)`
- `Interop.TryInvoke<TArg, TResult>(commandId, arg, out result)` / `TryInvoke<TArg>(...)` / `TryInvoke(...)`

With `ModContext` (`var mod = DspCore.Bind(this, ModKind.Standard);`), call `mod.RegisterCommand(...)` directly without repeating `ownerModGuid`.

### 2. Topic Event Bus (Pub / Sub)

- `Interop.Subscribe<TPayload>(topic, ownerModGuid, handler)` / `Subscribe(topic, ownerModGuid, handler)` returns an `IDisposable` handle to unsubscribe cleanly.
- `Interop.Publish<TPayload>(topic, payload)` / `Publish(topic)` delivers to matching subscribers and returns the delivered count.

### 3. Service Directory

- `Interop.PublishService<TService>(ownerModGuid, service, serviceId)`
- `Interop.TryGetService<TService>(out service, serviceId)`

## Defaults, Conflicts, and Boundaries

- **Naming convention**: Prefer `"{modGuid}:{action}"` for command IDs and topics to avoid collisions across mods.
- **Repeated registration**: Re-registering the same `commandId` or `serviceId` replaces the prior entry; subscribing to a topic appends listeners in order.
- `Publish` uses a snapshot of the current subscriptions. Each handle removes only its own registration, even for duplicate callbacks. Disposing a handle repeatedly is safe.
- `TryInvoke<TArg, TResult>` returns `false` without invoking a command that returns `void`. The `Interop` section of `Errors.BuildDiagnosticText(...)` lists registered services and commands.
- **Out of scope**: Interop is in-process only (use `Multiplayer` for network transport) and does not structurally map unrelated private types; use primitives, `ValueTuple`, or dictionaries for zero-reference payloads.

## Examples

- [CrossModInterop.md](Examples/CrossModInterop.md)
- [CrossModInteropExample.cs](Examples/CrossModInteropExample.cs)
