# Proto Access

ProtoAccess owns the author-facing capability of inspecting and modifying data registered by other mods during the second and third data phases.

`data.Items`, `data.Recipes`, `data.Techs` and `data.Tutorials` return snapshots. Each read merges LDB with registrations through the current phase, sorted by ID. Each ID appears once. Membership is fixed in each snapshot and proto references remain shared.

## What This Module Provides

- `ProtoPhaseContext` exposes lookup access to protos visible in the current phase.
- Common lookups can use `data.GetItem(...)`, `data.GetRecipe(...)`, `data.GetTech(...)`, and `data.GetTutorial(...)`.
- Use `data.CanMutate` to check the phase and `data.GetModel(...)` or `data.GetSignal(...)` for model and signal lookup.
- Returned values are the proto object references used by the current phase. Mutating them in `ModifyProtos` and `FinalizeProtos` takes effect before DSPCore writes to LDB or rebuilds derived caches.

## Capability: Adjust Data In ModifyProtos / FinalizeProtos

```csharp
mod.ModifyProtos(data =>
{
    var page = TabSlot.Vanilla(1);
    data.GetItem(1001).SetGridIndex(page, 1, 5);
    if (data.TryGetRecipe("other.mod:alloy", out var recipe))
        recipe.SetGridIndex(page, 1, 6);
});
```

`Get*` first checks DSPCore registrations visible to the current phase, then falls back to the current LDB object. Use it for cross-mod adjustments to items, recipes, techs, or tutorials declared by earlier phases.

## Boundaries

- `CreateProtos` is still mainly for declaring new protos. Cross-mod mutation belongs in `ModifyProtos` or `FinalizeProtos`.
- `CanMutate` is true only on the live `ModifyProtos` or `FinalizeProtos` context. It is false for `CreateProtos`, `OnProtosLoaded` and retained contexts. The framework cannot intercept direct writes to native fields.
- `Items` / `Recipes` / `Techs` / `Tutorials` merge current LDB objects and visible registrations by ID; a new registration cannot replace an existing ID.
- Pass the vanilla ID to `data.GetItem(1001)` or use a local or qualified stable key for mod content. `Get*` throws `InvalidOperationException` for missing targets. Use `TryGet*` for optional references.

## Examples

- `Examples/ProtoAccess.md`
- `Examples/ProtoAccessExample.cs`
