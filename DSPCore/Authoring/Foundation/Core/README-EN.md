# Core

The Core block provides the DSPCore global entry point, built-in feature registration, module/feature declaration registries, runtime startup assembly, and a CommonAPI legacy module-query shim. It coordinates other authoring capabilities and systems; it does not own concrete behavior such as build bar, saves, icons, or achievements.

## Bind once and use `mod`

Call `var mod = DspCore.Bind(this, ModKind.Standard);` in `Awake`. Total conversions select `ModKind.VanillaOverhaul`, which is exclusive. Pass additional domains with `exclusiveDomains: new[] { ExclusiveDomains.GalaxyGeneration }` in the same call. The plugin supplies its GUID, configuration and assembly. Without the plugin instance, use `DspCore.Bind(PluginGuid, ModKind.Standard)`. Pass the returned `ModContext` to your modules and call `mod.AddTab(...)`, `mod.Data(...)` or `mod.SetVeinColor(...)`.

Older callers must supply the kind and recompile. Plugins directly depending on or referencing DSPCore must bind. Missing bindings, conflicting kinds or assemblies for the same GUID, and unresolved exclusive conflicts block game entry. See [conflict governance](../Diagnostics/README-EN.md#conflict-governance).

## What This Block Gives You

- You can use short entries through `using DSPCore;`, or use `DspCore` to access all global registries.
- DSPCore initializes built-in features and module declarations from BepInEx `Awake`, then assembles Harmony patches for systems.
- `Features` and `Modules` let mods declare feature/module metadata that other mods can query; declarations registered after DSPCore has started run their initialization callback immediately once.
- `Patches` can declare conditional patches that DSPCore schedules and logs when required plugins are missing, versions are too old, conditions disable the patch, or apply fails; patches registered after DSPCore already owns a Harmony instance are applied immediately through the same condition path.
- `Lifecycle` can register DSPCore runtime started, update, destroyed, and common save-chain callbacks for small framework-level initialization, cleanup, or save-boundary coordination.
- Legacy CommonAPI `CommonAPIPlugin.IsSubmoduleLoaded(...)` bridges to `Modules.TryGet(...)` for migration.

## Capability: Access Global Registries

`DspCore` is the aggregate entry point and contains:

- `DspCore.ProtoRegistration`
- `DspCore.BuildBar`
- `DspCore.Saves`
- `DspCore.Resources`
- `DspCore.Icons`
- `DspCore.Tabs`
- `DspCore.GameEnums`
- `DspCore.RecipeTypes` (legacy alias)
- `DspCore.KeyBinds`
- `DspCore.Achievements`
- `DspCore.Patches`

Examples should usually use short entries such as `mod.RegisterItem(...)`, `mod.Save(...)`, `BuildBar.BindQuickBar(...)`, and `mod.Patch(...)`. Use `DspCore` when you need registry snapshots or aggregate services.

## Capability: Declare Features And Modules

```csharp
var machines = mod.RegisterFeature(
    id: "machines",
    displayName: "Example Machines",
    initialize: InitializeMachines,
    priority: 100);

mod.RegisterModule(
    id: "compat.target-plugin",
    displayName: "Target Plugin Compatibility",
    initialize: InitializeCompatibility,
    dependencies: new[] { machines });
```

Pass local IDs. Both calls return full IDs for dependencies. External dependency IDs pass through unchanged. `mod.RegisterFeature(...)` is for feature-block-level capabilities. `mod.RegisterModule(...)` is for internal or cross-mod module metadata. Registering the same ID again before its initialization starts replaces the earlier descriptor; re-registering an ID whose initialization has started or completed throws `InvalidOperationException`, because the initialization callback never runs twice.

`FeatureDescriptor` and `ModuleDescriptor` can still be passed directly to the corresponding `Register(...)` methods for batch construction, configuration-driven registration, or advanced flows that need to keep descriptor objects.

During initialization, DSPCore orders both features and modules by dependency topology, then features by priority and ID and modules by ID; dependency cycles are logged and reported as diagnostics and fall back to that non-cyclic order for the cyclic entries. `Dependencies` entries that are null, empty, whitespace, or the declaration's own ID are ignored, and a null `Initialize` callback declares metadata only without reporting an error. Feature/module declarations registered after DSPCore has started run their initialization callback immediately once, initializing registered dependencies that have not run yet first. When a dependency is currently running its initialization callback, the dependent declaration is deferred until that callback returns, so a declaration never treats an initializing dependency as completed. Dependencies that are not registered yet are not waited for: the declaration initializes immediately, and a dependency registered later initializes after it. Registry reads and writes are thread-safe, and initialization callbacks run outside the registry lock, so callbacks and other threads may register or query declarations while a callback is running.

## Capability: Declare Conditional Patches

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

`mod.Patch(...)` is the normal author entry. `mod.PatchForPlugin(...)` is for integration patches that depend on another plugin. DSPCore applies registered declarations after `DSPCorePlugin.Awake()` assembles built-in runtime patches; if another mod registers a patch after DSPCore has started, DSPCore immediately tries to apply it with the existing Harmony instance. Patch identity combines the declaring mod GUID and the patch ID, so different mods can use the same ID without suppressing each other. If the target plugin is missing, the version is too old, `isEnabled` returns false, or `isEnabled` / `getDisabledReason` throws (reported to Errors), DSPCore logs the reason and skips `apply` without reserving the patch identity, so a later registration with the same ID can retry. For the same mod and ID, a patch that has applied or whose `apply` callback failed will not run again, avoiding duplicate patches and repeated side effects.

`DspCore.Patches.Register(new PatchDescriptor(...))` remains as the low-level registry path for batch registration or existing descriptor flows; it requires a non-empty patch ID, a non-empty owner mod GUID, and a non-null `apply` callback, and returns snapshots that are safe to read during concurrent registrations. If immediate application throws, the declaration is rolled back out of the registry instead of leaving a half-registered entry. Concrete Harmony patch code should still live in the owning system or your mod runtime code.

## Capability: Register DSPCore Lifecycle Callbacks

```csharp
Lifecycle.OnStarted(InitializeAfterDspCore);
Lifecycle.OnUpdate(PollSmallRuntimeState);
Lifecycle.OnDestroyed(DisposeState);
Lifecycle.OnBeforeSave(saveName => FlushRuntimeCache(saveName));
Lifecycle.OnBeforeLoad(_ => loading = true);
Lifecycle.OnAfterLoad(RebuildRuntimeCache);
Lifecycle.OnLoadFinished(_ => loading = false);
```

Each `Lifecycle.On*` has a matching `Subscribe*` method. For example, keep `var subscription = Lifecycle.SubscribeUpdate(PollSmallRuntimeState);` and call `subscription.Dispose()` on window close. Disposal removes only that registration and is safe to repeat. Dispatch uses a snapshot, so changes during a callback affect the next notification. Teardown clears old subscriptions before invoking destruction callbacks.

`OnStarted` runs after the DSPCore plugin entry finishes runtime bridge assembly; if registered after DSPCore has already started, it runs immediately once. `OnUpdate` follows the DSPCore plugin update loop, and `OnDestroyed` runs when the DSPCore plugin is destroyed.

Save-chain events include `OnNewGame`, `OnBeforeSave(saveName)`, `OnBeforeLoad(saveName)`, `OnAfterLoad`, and `OnSaveDeleted(saveName)`. They are forwarded from DSPCore's existing `GameData` / `GameSave` / save-delete bridge and are intended for cache refresh, temporary index cleanup, or non-persistent state coordination. Complex persistence should still use `Saves`.

Each `OnBeforeLoad` has one matching `OnLoadFinished(bool success)` after DSPCore releases the sidecar and remap context. Success runs `OnAfterLoad` first. A rejected preflight after `OnBeforeLoad`, a false result or an exception skips Postload and `OnAfterLoad` and finishes with `false`. Rejection before `OnBeforeLoad` raises neither event. Move loading-flag cleanup from `OnAfterLoad` to `OnLoadFinished`. Keep success-only work such as recalculating bonuses in `OnAfterLoad`.

Throw `SaveImportRejectedException` in `OnBeforeLoad` to reject an incompatible save. The remaining subscribers still receive the notification before the load stops and cleanup runs. Postload import can also reject the load but cannot undo vanilla import. See [strict save validation](../../Simulation/Saves/README-EN.md#strict-validation-rejecting-an-incompatible-save).

Framework started/destroyed events do not mean a specific game save, planet, factory, or UI surface exists.

## Capability: CommonAPI Compatibility Query

Legacy code calling:

```csharp
CommonAPI.CommonAPIPlugin.IsSubmoduleLoaded("example.module")
```

is redirected to `DSPCore.Modules.TryGet(...)`. `CommonAPISubmoduleDependencyAttribute` remains as an obsolete compatibility type, but it does not reproduce CommonAPI's full submodule scanning, version constraint, or loader behavior.

## What This Block Does Not Own

- It does not contain concrete feature behavior; saves, icons, build bar, achievements, and similar logic must stay in the owning authoring capability and system directories.
- It does not wait for dependencies that are not registered yet. `Dependencies` only orders declarations that are already registered when the dependent initializes; a late-registered feature/module still runs immediately when its dependencies are missing, and a dependency registered later runs after it.
- It does not own concrete feature patch implementations; `PatchRegistry` stores declarations, while concrete Harmony patch code should be supplied by the owning system or mod runtime code.
- Legacy API forwarders for CommonAPI and other libraries live under [`Compatibility/Shims/`](../../../Compatibility/Shims/).

## Runtime Startup

`DSPCorePlugin.Awake()` initializes DSPCore, registers legacy DSPModSave handlers, creates Harmony, assembles the currently implemented Proto, BuildBar, Saves, Achievements, Errors, Localization, Tabs, and GameEnums patches, then raises `Lifecycle.OnStarted`. Features, Modules, and Patches registered after DSPCore startup use the late-registration path, so dependent mods whose BepInEx `Awake` runs after DSPCore do not silently lose these declarations. `Update()` polls KeyBinds, picker surfaces, and `Lifecycle.OnUpdate`. Save-chain events are forwarded by `SaveRuntime` from the corresponding `GameSave` / `GameData` patches.

## Examples

- `Examples/Lifecycle.md`
- `Examples/LifecycleExample.cs`
- `Examples/ModuleDeclaration.md`
- `Examples/ModuleDeclarationExample.cs`
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`
