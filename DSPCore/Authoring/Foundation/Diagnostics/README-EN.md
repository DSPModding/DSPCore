# Author Declaration Diagnostics

The Diagnostics module lets DSPCore check author-registered declarations during startup and write suspicious declarations to the log and copyable diagnostic text. The public surface includes `mod.Info(...)`, `mod.Warn(...)`, `mod.Error(...)`, `Diagnostics.RunBuiltInChecks()`, and `Diagnostics.GetIssues()`.

## What This Module Provides

- Mod authors do not need to iterate every DSPCore registry to find common declaration mistakes.
- DSPCore runs built-in checks during startup. Warning and error issues are written to the BepInEx log and appear in the Diagnostics section of `Errors.BuildDiagnosticText(...)`.
- Authors can use short entries to add their own business checks to the same diagnostic text.
- Diagnostics preserve the load order and the resulting edits. Players can see exclusive domain conflicts on the main menu.

## Capability: Report Author Declaration Issues

```csharp
mod.Warn(
    code: "example.recipe.unreachable",
    message: "Recipe is registered but no machine can craft it.",
    subject: "recipe=9554");
```

Keep `code` stable so authors and players can search logs. Use `subject` for the concrete object, such as `item=9554`, `tab=com.example.machines`, or `recipe=9554`.

## Capability: Built-In Checks

Startup runs built-in checks once automatically. Tests or debugging code can also read them manually:

```csharp
IReadOnlyList<DiagnosticIssue> issues = Diagnostics.RunBuiltInChecks();
```

Current built-in checks cover:

- Missing or duplicate IDs on registered protos.
- Duplicate `GridIndex` values on registered items and recipes.
- Custom `GridIndex` values that point to no registered DSPCore tab.
- Tab declarations that have no icon or reference an unknown icon id.
- Options that reference an unknown settings page.
- Localization keys that are missing a basic Chinese or English entry.

## Conflict governance

Call `DspCore.Bind(this, ModKind.Standard, b => b.Exclusive(ExclusiveDomain.GalaxyGeneration))` in `Awake` to claim additional domains. Total conversions must select `ModKind.VanillaOverhaul`. Two total conversions conflict even when they touch separate resources.

| Check | Query on `Diagnostics` | Result |
| --- | --- | --- |
| Exclusive domains | `GetExclusiveDomainClaims()`, `GetExclusiveDomainConflicts()` | One `mod.conflict.exclusiveDomain` error per unresolved pair. The menu alerts once. Each new game, continuation and load checks again. Batch mode logs and blocks without a dialog. |
| Vanilla field writes | `GetVanillaMutationConflicts()` | A `proto.vanilla.writeConflict` error identifies the proto, field, both GUIDs and phases. |
| Harmony patches | `GetHarmonyPatchCollisions()` | `harmony.patch.collision` is informational. `IsOrdered` means every conflicting pair has an explicit `before` or `after` edge. |

The copied error report lists all three under `== Conflict Governance ==`. See the [adapter scenario](Examples/ConflictGovernance.md) and [code](Examples/ConflictGovernanceExample.cs).

### Claims and compatibility

Use `ExclusiveDomain.Custom("industry:balance")` for a shared custom domain. IDs and GUIDs are trimmed and compared case-insensitively. Repeating a claim merges compatible GUIDs and replaces the reason only when nonblank. Compatibility cannot waive total conversion or automatic resource conflicts. For other domains either owner can call `b.CompatibleWith(domain, otherGuid)` to resolve the pair in that domain. Compatibility can precede a claim and never creates one by itself.

### Field audit

DSPCore retains references to protos present before `Data` and compares values around each `Data`, `DataUpdates` and `DataFinalFixes` callback. It detects in-place array edits by content and refreshes the baseline between phases. New protos, repeated writes by the same mod, different fields and unchanged values are excluded.

| Proto | Tracked fields |
| --- | --- |
| Item | `GridIndex`, `StackSize`, `Type`, `FuelType`, `HeatValue`, `SubID`, `BuildIndex`, `MainCraft` (`maincraft.ID`) |
| Recipe | `GridIndex`, `Type`, `TimeSpend`, `Items`, `ItemCounts`, `Results`, `ResultCounts`, `Explicit`, `Handcraft` |
| Tech | `PreTechs`, `Items`, `ItemPoints`, `HashNeeded`, `UnlockRecipes`, `Position`, `IsHiddenTech` |

`before` and `after` control order only. Conflicting writes to the same audited field block entry. Vanilla veins use one claim per vein, shared by `mod.SetVeinColor` and changes to mining, model and icon fields in callbacks.

### Patch scan

After loading, DSPCore flags multiple transpiler owners on one method or a `bool` prefix alongside another owner's patch. Postfixes and `void` prefixes alone are safe. `RunBuiltInChecks()` reevaluates declarations and reuses the load-time field history and patch snapshot.

## Boundaries

- Ordinary diagnostics are advisory. Missing or inconsistent bindings, unresolved exclusive domains and conflicting vanilla field writes block game entry.
- Built-in checks only inspect declarations currently registered with DSPCore. If a mod registers declarations later, call `Diagnostics.RunBuiltInChecks()` after that registration or report issues manually.
- Diagnostic collections and built-in results are safe for concurrent reads and writes; while built-in checks run, calls to `mod.Info(...)`, `mod.Warn(...)` or `mod.Error(...)` from other threads stay in the manual list instead of being merged into that built-in result or cleared.
- Duplicate `GridIndex` checks cover items and recipes registered through DSPCore. The vanilla field audit covers edits within the three callback phases above.
- Localization checks only require common Chinese/English base entries. They do not judge text quality or full language coverage.
- Runtime error reporting remains owned by ErrorWindow / Errors. Diagnostics owns author declaration quality.

## Examples

- `Examples/DeclarationDiagnostics.md`
- `Examples/DeclarationDiagnosticsExample.cs`

## CPU samples

Register a stable entry once with `mod.RegisterProfilerEntry(id, displayName, parentId)`. Register the parent first. Use local names for `id` and a parent in the same mod. For example, register `factory`, then `tick` with `parentId: "factory"`. Use `other.mod:factory` for an external parent. Surrounding whitespace is trimmed from `id`, the bound GUID and `parentId` before comparing. Identical registrations reuse the handle. Reusing an ID with different metadata or referencing a missing parent raises an exception.

`displayName` is also resolved as a DSPCore localization key and otherwise shown as passed; language switches or localization revision changes refresh profile labels while preserving indentation and timing data.

Keep the returned `ProfilerSampleHandle`. Wrap the measured work in `Begin()` and a matching `End()` in `finally`. End nested samples in reverse order on the same thread. Each thread records up to 64 nested samples. When an inner sample misses its `End()`, the outer `End()` discards the unmatched inner frames, records its own time and later samples recover; calling `End()` on a handle that never began records nothing and does not pop another handle's active frame. With CPU profiling disabled both calls return immediately. The panel shows inclusive time and percentage using the game's averaging window; negative, `NaN` and `Infinity` values display as signed or symbolic text. Reset clears measurements and preserves registrations. [Example](Examples/DeclarationDiagnosticsExample.cs)

Use `using var scope = child.Sample(root)` to time both entries on the same thread. Omit `root` when it is already being timed. The scope is a value type.
