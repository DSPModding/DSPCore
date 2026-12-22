# Core

## Bind in Awake

For a regular mod, use `var mod = DspCore.Bind(this);`. DSPCore reads the plugin GUID, assembly and configuration. Assets resolve from the plugin directory. By default the mod claims no exclusive domains and leaves achievements and competitive uploads enabled. Automatic resource conflict checks always apply.

Total conversions use `DspCore.Bind(this).AsVanillaOverhaul()`. Two total conversions conflict even when they change different resources. Each setting below is optional.

```csharp
var mod = DspCore.Bind(this)
    .Assets("assets")
    .Exclusive(ExclusiveDomain.TechTreeOverhaul)
    .SetCompetitiveUploadBlocked();
```

Each call applies immediately and returns the same `ModContext`. Later failures leave earlier settings in effect. Binding the same plugin instance again returns that context. Set `Assets` before registering resources. Relative paths always start at the plugin directory. Migrate old binding arguments and callbacks to chained calls and recompile.

Missing bindings for plugins referencing or depending on DSPCore, different assemblies sharing one GUID, and unresolved exclusive conflicts block game entry. See [conflict governance](../Diagnostics/README-EN.md#conflict-governance).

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

`mod.Patch(...)` is the normal author entry. `p.RequirePlugin(...)` is for integration patches that depend on another plugin. DSPCore applies registered declarations after `DSPCorePlugin.Awake()` assembles built-in runtime patches. If another mod registers a patch after DSPCore has started, DSPCore immediately tries to apply it with the existing Harmony instance. Patch identity combines the declaring mod GUID and the patch ID, so different mods can use the same ID without suppressing each other. If the target plugin is missing, the version is too old, `When` returns false, or `When` / `disabledReason` throws (reported to Errors), DSPCore logs the reason and skips `apply` without reserving the patch identity, so a later registration with the same ID can retry. For the same mod and ID, a patch that has applied or whose `apply` callback failed will not run again, avoiding duplicate patches and repeated side effects.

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
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`

Use `p.Description = "..."` for the patch description. Use `p.RequirePlugin(guid, minimumVersion)` and `p.When(condition, disabledReason)` to keep each constraint together.
