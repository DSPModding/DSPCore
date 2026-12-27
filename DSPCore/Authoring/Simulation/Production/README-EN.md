# Production rates

Implement `IProductionProcess` to expose steady-state net flows and power for one machine to calculators and exporters. Both mods reference DSPCore. The producer owns the probability, recirculation and upgrade formulas, so consumers can use the results without reading another mod's save format or copying its simulation code. DSPCore queries processes on demand and adds no simulation tick hooks.

## Querying processes

In `mod.OnProtosLoaded` or later, index only positive `Outputs` from available results. Preserve the machine item ID with each entry. A process may produce different rates on different machines. An unavailable result or an empty machine list contributes no source.

Request a snapshot on the game thread after prototypes load. This example evaluates each machine at 1800 items per minute with four points of acceleration. Omit `History` for offline planning.

```csharp
var context = new ProductionEvalContext(4, ProliferatorMode.Accelerate);
foreach (var process in Production.GetProcesses())
foreach (var machine in process.MachineItemIds)
{
    var rate = process.EvaluateSafe(machine, context);
    if (!rate.IsAvailable) continue;
    foreach (var item in rate.Outputs)
        if (item.PerMinute > 0)
            System.Console.WriteLine($"{process.OwnerModGuid} / {process.ProcessId} / {machine} / {item.ItemId} = {item.PerMinute}/min");
}
```

Each `GetProcesses()` call combines `LDB.recipes` with the registered providers. Pass `includeVanilla: false` to exclude the entire LDB adapter, including modded recipes in LDB. If enumeration fails midway, DSPCore discards all entries from that provider for this snapshot, reports the exception under the registered GUID and continues. `EvaluateSafe` reports evaluation exceptions under the process's `OwnerModGuid` and returns `ProductionRateResult.Unavailable`.

| Data | How to use it |
|---|---|
| `OwnerModGuid`, `ProcessId` | Together these identify a process. LDB uses DSPCore's GUID and `recipe:<current recipe ID>`. Keep a stable key for selections that must survive ID changes across saves. |
| `Category`, `DisplayNameKey`, `IconPath` | Group by category, translate the name and provide a fallback for missing icons. |
| `MachineItemIds`, `Mechanisms` | Select a building item ID and use the flags to show relevant spray, belt or mining controls. An empty list means no matching machine was found. |
| `Inputs`, `Outputs` | Positive net items per minute after combining duplicate slots and cancelling returns. Expected rates may be fractional. |
| `MaxThroughputPerMinute` | Gross processing limit including recirculation, useful for sizing belts. `null` means the process supplies no limit. |
| `WorkEnergyWatts`, `IdleEnergyWatts` | Working and idle power per machine in watts. Weight each by its share of time to estimate average power. |

`new ProductionEvalContext()` defaults to no spray, 1800 items per minute and a mining multiplier of 1. A zero-initialized `default` struct has zero belt throughput and mining speed. `FactorySpeedMultiplier` scales the machine's base speed and defaults to 1 when omitted. Processes with `MiningSpeed` can use `MiningSpeedMultiplier`. With `History` supplied, the LDB adapter checks `RecipeUnlocked`. Pass `GameMain.history` to follow current progress or omit it to plan locked recipes.

## Publishing and invalidation

Call `mod.RegisterProductionProcess(process)` on the `ModContext` returned by `DspCore.Bind(this)`. Derive your `IProductionProcess` implementation from `ModProductionProcess(mod)` to inherit `OwnerModGuid`. Use `mod.RegisterProductionProvider(provider, providerId)` to enumerate multiple processes on demand. Registering a single process from another mod throws `ArgumentException`. If a provider returns a process owned by another mod, DSPCore reports the mismatch and skips that provider for the current snapshot. Other providers remain available.

The provider ID defaults to the mod GUID. Registering the same provider ID within one mod replaces its previous registration. Single processes are replaced separately by `ProcessId`. Use distinct process IDs across a mod's sources because consumers receive every source's entries. Dispose the registration handle to unregister its current instance. Repeated disposal and stale handles leave replacements intact.

Cache snapshots against `Production.Version`. Registration, replacement, removal, prototype cache rebuilds and completed Cargo table updates by [Proliferators](../Proliferators/README-EN.md) advance the version. Call `mod.NotifyProductionChanged()` after changing your own formulas or settings. Refresh snapshots and rates when the version changes. Reevaluate affected rates when switching saves, changing assumptions or unlocking technology. Version reads and increments are atomic. Follow the game's thread requirements for prototype access and mod callbacks.

## Optional controls

Use `ProductionParameterSpec.CreateBool(key, label, defaultValue)` for toggles, `CreateIntRange(key, label, (min, max), defaultValue)` for sliders and `CreateEnum(key, label, choices, defaultValue)` for dropdowns. All three accept an optional current-value reader as the last argument. A toggle reader returns `bool`. Use object initializers for `new ProductionEvalContext { History = GameMain.history }` and for optional result properties such as `MaxThroughputPerMinute`.

Keep `Evaluate` read-only and return expected rates for one machine. Return `Array.Empty<ProductionParameterSpec>()` from `Parameters` to expose only the calculation. For interactive scenarios, declare Config-style controls that a calculator can render. DSPCore keeps scenario overrides out of mod configuration files.

`spec.Resolve(context)` first checks `context.Parameters[spec.Key]`. Only a missing override triggers `GetCurrentValue(context.History)`. Without a reader, it uses `DefaultValue`. Readers must handle null history. `context.GetParam(key, fallback)` reads a raw override only. Keys and labels must be nonempty and defaults must be valid.

| Kind | Control and constraints |
|---|---|
| `Bool` | Toggle clamped to 0 or 1. |
| `IntRange` | Integer slider clamped to inclusive bounds. `Max` must be at least `Min`. |
| `Enum` | Dropdown with at least one choice, unique integer values and nonempty label keys. Unknown values select the default. |

The [tower walkthrough](Examples/CustomProductionProcess.md) and [C# example](Examples/CustomProductionProcessExample.cs) show a single registered process with two controls, calculator rendering and safe evaluation.

## LDB adapter and proliferators

`context.ApplyStandardProliferator(productive)` returns speed, output and working power multipliers from the active `Cargo.accTableMilli`, `incTableMilli` and `powerTableRatio`. Levels are clamped to 0 through 10 and to each array's bounds. A missing table gives a neutral multiplier of 1. `None` uses level zero. `Evaluate` already includes proliferation, so applying these factors again would double count it.

- Assemblers match `assemblerRecipeType`. Research recipes use `labAssembleSpeed`. Both speeds use 10000 for normal speed and 3600 ticks per minute. Normal cycles require `TimeSpend × 10000` progress and extra cycles require `TimeSpend × 100000`. Only normal cycles consume inputs. For assembler recipes with `SetPowerFactor` of 2 or higher, the calculation first adds the extra energy cost at the current speed. Working energy uses integer division with the per-mille `powerTable` before conversion to watts at 60 ticks per second. Spray leaves idle power unchanged.
- `ExtraProducts` on a productive recipe advances extra progress by `speed × incTableMilli[level] × 10`. If `recipe.productive` is false, requesting extra products accelerates both inputs and outputs using `speed × (1 + accTableMilli[level])`. Both branches add 0.1 before truncating to an integer and clamp extreme speed multipliers to avoid overflow that reverses inputs and outputs.
- [Recipe categories](../../Content/GameEnums/README-EN.md) use the same machine item and recipe IDs as the picker. A mixed machine can serve several categories. Each process uses one category key. Pass a `RecipeType` to `mod.ExcludeVanillaProductionMachine` to exclude just that category.
- Fractionation assumes up to 30 cargo stacks per second and four items per stack in vanilla. Include stacks and recirculation in `BeltItemsPerMinute`. Each success consumes one item and produces one item. Its probability is `min(1, ResultCounts[0] / (float)ItemCounts[0] × (1 + accTableMilli[level]))`. `None` models unsprayed input. Both sprayed modes use the speed table for the supplied points. At `q` items per second, round `(1000 + 50 × max(0, q - 30)) × powerTableRatio[level]` to the nearest per-mille unit before calculating integer energy per tick.
- When a custom building reuses a vanilla prefab flag (such as `isFractionator`) while running mod-owned production logic, call `mod.ExcludeVanillaProductionMachine(machineItemId, ERecipeType.Fractionate)` to omit it from the vanilla LDB adapter's machine candidates.
- Energy exchange assumes full load in either direction and reports only power drawn. Photon production assumes a fully warmed receiver at full reception without a lens. Steady-state rates assume full power and unobstructed flow. Startup, congestion and individual random draws are outside the model.

### Composite assemblers

In `CreateProtos`, declare `.AssemblerRecipeType(ERecipeType.Assemble, ERecipeType.Smelt, kind)` on the building, using `kind` from `mod.RegisterRecipeType("casting")`. The first call replaces inherited categories. Subsequent calls append unique entries. Query `GameEnums.CanMachineUseRecipe(itemId, recipeId)` after loading. Use `mod.RegisterRecipeTypeMatcher` for compatibility with native or dedicated enum values. Registering, replacing or removing a matcher advances `Production.Version`. Refresh cached process lists when the version changes. See [GameEnums](../../Content/GameEnums/README-EN.md).
