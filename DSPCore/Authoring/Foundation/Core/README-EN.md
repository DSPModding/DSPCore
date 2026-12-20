# Core

## Bind once in `Awake`

Call `var mod = DspCore.Bind(this, ModKind.Standard);` in `Awake`. Total conversions select `ModKind.VanillaOverhaul`, which is exclusive. Pass additional domains with `exclusiveDomains: new[] { ExclusiveDomains.GalaxyGeneration }` in the same call. The plugin supplies its GUID, configuration and assembly. Pass the returned `ModContext` to your modules and call `mod.AddTab(...)`, `mod.Data(...)` or `mod.SetVeinColor(...)`.

Older callers must supply the kind and recompile. Plugins directly depending on or referencing DSPCore must bind. Missing bindings, conflicting kinds or assemblies for the same GUID, and unresolved exclusive conflicts block game entry. See [conflict governance](../Diagnostics/README-EN.md#conflict-governance).

DSPCore initializes the registries and installs its runtime patches during startup. Import `DSPCore` to use the bound extensions. Use `DspCore.Version` for the framework version.

## Module registration and lookup

```csharp
var machines = mod.RegisterModule(
    id: "machines",
    displayNameKey: "example.module.machines",
    initialize: InitializeMachines,
    priority: 100);

mod.RegisterModule(
    id: "compat.target-plugin",
    displayNameKey: "example.module.compat",
    initialize: InitializeCompatibility,
    dependencies: new[] { machines });
```

`mod.RegisterModule` takes a local ID and returns its full ID. Pass the returned ID as a dependency or use another mod’s full module ID. `Modules.TryGet(id, out var module)` looks up a declaration. `Modules.GetAll()` returns a sorted snapshot that includes built-in modules. A null initialization callback registers metadata only.

Batch initialization runs registered dependencies first. Among ready modules, smaller `priority` values run earlier (default `0`), then IDs break ties in ordinal order. Null, blank and self dependencies are ignored. A cycle emits `core.module.cycle` and cycle members fall back to priority and ID order. Other modules still wait for their dependencies.

After startup, registration initializes the module immediately unless a dependency is running. Dependents then wait until that callback returns. Missing dependencies never delay registration. Callbacks run outside the registry lock. Repeating an ID replaces the declaration until initialization starts. Later attempts throw `InvalidOperationException`. DSPCore records callback exceptions once, lets dependents continue and does not retry the failed callback.

## Conditional patches

```csharp
mod.Patch(
    id: "example.core-patch",
    apply: ApplyCorePatch,
    description: "Apply example runtime patch.",
    isEnabled: IsFeatureEnabled,
    getDisabledReason: () => "example feature is disabled");

mod.PatchForPlugin(
    id: "example.target-plugin-integration",
    requiredPluginGuid: "com.example.target-plugin",
    apply: ApplyTargetPluginIntegration,
    description: "Enable integration when the target plugin is loaded.",
    minimumPluginVersion: "1.2.0");
```

`mod.Patch(...)` is the normal author entry. `mod.PatchForPlugin(...)` is for integration patches that depend on another plugin. DSPCore applies registered declarations after `DSPCorePlugin.Awake()` assembles built-in runtime patches. If another mod registers a patch after DSPCore has started, DSPCore immediately tries to apply it with the existing Harmony instance. Patch identity combines the declaring mod GUID and the patch ID, so different mods can use the same ID without suppressing each other. If the target plugin is missing, the version is too old, `isEnabled` returns false, or `isEnabled` / `getDisabledReason` throws (reported to Errors), DSPCore logs the reason and skips `apply` without reserving the patch identity, so a later registration with the same ID can retry. For the same mod and ID, a patch that has applied or whose `apply` callback failed will not run again, avoiding duplicate patches and repeated side effects.

Use `Patches.GetAll()` to inspect declarations. The apply callback installs the actual patch using your mod’s runtime code.

## Lifecycle callbacks

```csharp
Lifecycle.OnStarted(InitializeAfterDspCore);
var updates = Lifecycle.OnUpdate(PollSmallRuntimeState);
Lifecycle.OnDestroyed(DisposeState);
Lifecycle.OnBeforeSave(saveName => FlushRuntimeCache(saveName));
Lifecycle.OnBeforeLoad(_ => loading = true);
Lifecycle.OnAfterLoad(RebuildRuntimeCache);
Lifecycle.OnLoadFinished(_ => loading = false);
```

All nine `Lifecycle.On*` methods return `IDisposable`. Call `updates.Dispose()` when you close the window. Repeated disposal is safe and removes only that registration. Dispatch uses a snapshot, so changes during a callback affect the next notification. Teardown clears old subscriptions before invoking destruction callbacks.

`OnStarted` runs after the DSPCore plugin entry finishes runtime bridge assembly. If registered after DSPCore has already started, it runs immediately once. `OnUpdate` follows the DSPCore plugin update loop, and `OnDestroyed` runs when the DSPCore plugin is destroyed.

Save-chain events include `OnNewGame`, `OnBeforeSave(saveName)`, `OnBeforeLoad(saveName)`, `OnAfterLoad`, and `OnSaveDeleted(saveName)`. They are forwarded from DSPCore's existing `GameData` / `GameSave` / save-delete bridge and are intended for cache refresh, temporary index cleanup, or non-persistent state coordination. Complex persistence should still use `Saves`.

Each `OnBeforeLoad` has one matching `OnLoadFinished(bool success)` after DSPCore releases the sidecar and remap context. Success runs `OnAfterLoad` first. A rejected preflight after `OnBeforeLoad`, a false result or an exception skips Postload and `OnAfterLoad` and finishes with `false`. Rejection before `OnBeforeLoad` raises neither event. Move loading-flag cleanup from `OnAfterLoad` to `OnLoadFinished`. Keep success-only work such as recalculating bonuses in `OnAfterLoad`.

Throw `SaveImportRejectedException` in `OnBeforeLoad` to reject an incompatible save. The remaining subscribers still receive the notification before the load stops and cleanup runs. Postload import can also reject the load but cannot undo vanilla import. See [strict save validation](../../Simulation/Saves/README-EN.md#strict-validation-rejecting-an-incompatible-save).

Framework started/destroyed events do not mean a specific game save, planet, factory, or UI surface exists.

## Examples

- `Examples/Lifecycle.md`
- `Examples/LifecycleExample.cs`
- `Examples/ModuleDeclaration.md`
- `Examples/ModuleDeclarationExample.cs`
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`
