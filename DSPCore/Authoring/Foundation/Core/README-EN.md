# Core

## Bind in Awake

For a regular mod, use `var mod = DspCore.Bind(this);`. DSPCore reads the plugin GUID, assembly and configuration. Assets resolve from the plugin directory. By default the mod claims no exclusive domains and leaves achievements and competitive uploads enabled. Automatic resource conflict checks always apply.

Total conversions use `DspCore.Bind(this).AsVanillaOverhaul()`. Two total conversions conflict even when they change different resources. Each setting below is optional.

```csharp
var mod = DspCore.Bind(this)
    .Exclusive(ExclusiveDomain.TechTreeOverhaul)
    .SetCompetitiveUploadBlocked();
```

Each call applies immediately and returns the same `ModContext`. Later failures leave earlier settings in effect. Binding the same plugin instance again returns that context. When a mod keeps many loose files in a subfolder, call `mod.Resources.SetRootDirectory("assets")` before registering resources; relative paths always start at the plugin directory. Migrate old binding arguments and callbacks to chained calls and recompile.

DSPCore blocks new games, continuation and loading when a plugin with a hard dependency fails to bind, different assemblies share one GUID, exclusive resources conflict, or multiple total conversions are active. An unbound optional dependency or assembly reference alone generates a log warning. The menu demo can still run. See [conflict governance](../Diagnostics/README-EN.md#conflict-governance).

DSPCore initializes the registries and installs its runtime patches during startup. Import `DSPCore` to use the bound extensions. Use `DspCore.Version` for the framework version.

## Choose when to initialize

Call your setup methods in order in `Awake`. Replace old `mod.RegisterModule` calls with direct calls and recompile. If a failure should stop the next step, check the result first.

```csharp
var mod = DspCore.Bind(this);
RegisterOptions(mod);
mod.Data(AddMachines);
mod.DataUpdates(AdjustRecipes, o => o.After("other.mod"));
mod.DataPostLoad(data => BuildRecipeIndex(data.Recipes));
```

Your mod supplies the four handlers. Register only the steps you need. `After` and `Before` take other mods’ GUIDs and order registered callbacks within one phase. Check that optional targets exist before editing them. See [data phases](../../Content/DataPhases/README-EN.md).

## Conditional patches

```csharp
mod.Patch("core", ApplyCorePatch);
mod.Patch("integration", ApplyTargetPluginIntegration, p => p
    .RequirePlugin("com.example.target-plugin", "1.2.0")
    .When(IsFeatureEnabled, GetDisabledReason));
```

Each `RequirePlugin` or `When` adds a requirement. DSPCore checks all plugin instances and minimum versions before evaluating `When` predicates in declaration order. The first false predicate supplies the skip reason. If a predicate or reason callback throws, DSPCore reports the error and skips that attempt.

DSPCore tries registered patches after its built-in patches are ready in `Awake`. Later registrations get an immediate attempt. `Start` checks pending conditions again so dependencies that loaded later can qualify. After that, registering the same ID again can retry unmet conditions. Different mods may use the same ID. Each mod's `apply` callback runs at most once per ID, including when it throws.

Install patches in the `apply` callback passed to `mod.Patch`.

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
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`

Use `p.Description = "..."` for the patch description. Use `p.RequirePlugin(guid, minimumVersion)` and `p.When(condition, disabledReason)` to keep each constraint together.
