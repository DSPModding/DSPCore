# Research Matrix Extension (Matrices)

The Matrices module lets mod authors declare their own registered items as research matrices so that labs, the lab window, research speed calculation, matrix insertion, lab chaining, matrix effects, and tech property override items all recognize the new matrices.

## What this module provides

- **No hand-written lab transpilers**: DSPCore rewrites the hard-coded matrix logic in `LabComponent`, `FactorySystem`, `PlanetFactory.InsertInto`, `UILabWindow`, `LabMatrixEffect`, `TechProto.GenPropertyOverrideItems`, and `GameHistoryData.Import`. Authors only declare the matrix item id.
- **Arbitrary item ids**: matrix indices are allocated after the six vanilla matrices (`6001..6006`) in registration order, supporting non-contiguous item ids such as `6278`, `6279`, and `6280` without relying on the `itemId - 6001` contiguous assumption.
- **Metadata equivalence**: `SetMetadataEquivalent(baseItemId, ratio)` declares how a custom matrix folds into base matrices for `TechProto.PropertyOverrideItemArray` at the given ratio; repeated calls accumulate multiple base matrices.
- **Automatic lab window expansion**: once custom matrices are registered, the lab window clones extra matrix buttons, resizes the window, lays buttons out in a three-column grid, and tints custom progress bars with the declared color.

## Quick start

```csharp
var mod = DspCore.Bind(this);

int boseMatrix = 6278; // Use the final ID assigned to your matrix item.

mod.RegisterMatrix(boseMatrix, new Color32(51, 102, 204, 255))
   .SetShaderState(0.75f)
   .SetMetadataEquivalent(6001, 2)   // equals two electromagnetic matrices
   .SetMetadataEquivalent(6002, 1);  // equals one energy matrix

// Query: index 6 (after the six vanilla matrices)
// TryGetItemId returns false for out-of-range indices.
if (Matrices.TryGetIndex(boseMatrix, out int index)) { /* ... */ }
int total = Matrices.Count; // 6 vanilla, 8 with two custom matrices, 9 with three
```

Register during your mod `Awake` (before the data phase), and make sure the item itself is registered through `ProtoRegistration`.

## Runtime behavior

`RegisterMatrix` makes the slot immediately queryable. `Color32` tints the lab window progress bar. `SetShaderState` takes a finite production animation state, including zero, and defaults to the sixth vanilla state. Identical repeats are allowed and conflicting values throw.

## Lab research speed

```csharp
mod.CreateProtos(data => data.CloneBuilding("fast-lab", 2901).ResearchSpeedMultiplier(1.5f));
```

Declare the multiplier when creating an item or cloning a building during the data phases. DSPCore indexes the final registered item after those phases. Items sharing a model remain independent. No custom matrices are required. Labs scale research speed before applying stock limits and keep their production speed. Use a finite positive multiplier. Identical repeats on an item are allowed and conflicting values throw. Scaled speeds above 100000 fall back to the original speed. The model rate from `mod.SetResearchSpeedMultiplier(modelIndex, multiplier)` applies only to items without a declaration.

## Matrix projection

- With no custom matrices registered, `Matrices.Count` is `6`, DSPCore leaves vanilla `LabComponent.matrixIds`, `matrixPoints`, and `matrixShaderStates` untouched, and the matrix slots retain their original layout.
- After registration, `LabComponent.matrixIds` becomes `6001..6006` plus custom item ids; `matrixPoints` and `matrixShaderStates` grow with it, and `matrixServed` / `matrixIncServed` are resized in `LabComponent.SetFunction` while keeping existing stock.
- Research speed limits, needed matrices, stock insertion, lab chaining, and property override items iterate the actual matrix indices; hot paths only compare integers and look up tables without boxing or allocations. Old saves or old labs with six-slot stock arrays are expanded automatically while preserving existing stock before research speed calculation, needs refresh, stock insertion, lab chaining, and window updates; negative or missing matrix stock stops research instead of returning a negative speed.
- DSPCore refreshes matrix tables and generated metadata costs before preload and tech dependency rebuilding. `data.CreateTech` defaults to lab research. Supply costs with `ResearchCost.Hash(hashes, new ItemAmount(item, points))`. Registering a matrix later preserves the selected mode. Choose `.LabTech(false)` for item unlocks.
- When late registration happens before the next Tick/Import, `PlanetFactory.EntityFastFillIn` expands the entity lab's matrix stock arrays first so old six-slot labs cannot overflow the new `matrixIds`; `UILabWindow._OnInit` leaves the recipe empty instead of dereferencing `maincraft` when a matrix item proto is not in `LDB` yet.
- In matrix mode the lab window shows extra slots according to icon enablement; outside matrix mode custom matrix slots become visible again while recipe-only expanded slots beyond the current matrix count keep their original visibility instead of being forced visible.
- By default, the seventh and later matrices reuse the vanilla fully-lit shader state for matrix animation, and `LabMatrixEffect` clones extra cubes from the equivalent base matrix or the first cube.

Building briefs and production statistics also expand old lab arrays before reading them, including when the first update tick has yet to run. Existing stock and spray points stay in their original slots.

## Boundaries

- The total matrix count is capped at `12` (six vanilla plus up to six custom matrices); registering beyond it throws `InvalidOperationException`.
- Registering the same item id again with the same color is idempotent and returns a handle for the existing index without adding a slot; registering the same item id with a different color throws `InvalidOperationException` instead of silently dropping the new color. Registry writes use a lock and immutable snapshots so concurrent reads never observe a half-updated state.
- Only registered custom matrices can declare metadata equivalence; base matrices must be vanilla matrices (`6001..6006`) and cannot point to themselves or another custom matrix, unknown or non-vanilla base matrices throw `ArgumentException`, and ratios must be positive integers.
- `PropertySystem.matrixIds` (mecha properties and respawn cost) remains the separate vanilla six-matrix table and is outside this module.
- `LabComponent.Import` expands old stock arrays after loading. Stock is stored by slot, so keep the matrix set and registration order stable across sessions.
