# BuildBar

## Automatic placement by vanilla category

Use your bound `mod` and an existing item before loading finishes. DSPCore finds free slots for you.

```csharp
mod.RegisterBuildBarItem(category: 3, item: itemProto);
```

For a new item, call `.BuildBar(3)` on its `ItemProtoBuilder`. Both paths use the same category placement rules. `BuildBarSlot` describes a fixed slot with `category`, `row`, and `index`.

A null item, a category outside 1–9 or a late declaration returns `false`. A `true` result accepts the declaration. IDs may be assigned later. At placement time DSPCore skips IDs outside 1–11999 or absent from LDB and logs a warning.

- Placement runs once after load callbacks finish and the vanilla table is ready. Within each category and mod, DSPCore sorts by final item ID and splits every ten items into a group, keeping the remainder together. Each ID appears once per category. Vanilla and explicit placements take priority. For duplicate declarations across mods, the first GUID in ordinal order wins.
- Longer groups go first, with ties ordered by GUID. Each group takes the first contiguous space that fits, scanning slots 1–10 left to right from the bottom row up. On an empty bar, 5+2 share a row, 8+8 use two rows and 12+8 form rows of 10 and 8+2. Groups that cannot fit by row 64 are skipped with a warning.
- Placement skips vanilla slots, explicit bindings including pending ones, existing player overrides including clears, and category 9 migration slots 2 and 3 on row 1. Locked items keep their positions. Unlocking, switching saves and reopening the menu leave the layout intact. Later player changes mask individual slots until the override is removed.

An item can appear in multiple categories. Each slot works independently. The native `ItemProto.BuildIndex` holds one position, so DSPCore writes the lowest index among the first-row defaults projected in this pass. Player overrides do not participate in this choice.

## Inventory display

Inventory mods can call `mod.RegisterInventoryDisplay(getItemCount, hasAnyItem)`. Omitting `hasAnyItem` uses `getItemCount(id) > 0`. Extended rows show the total count and allow owned items, as does the item picker. Queries must be read-only. Consumption stays with the mod. The same owner may update callbacks. A second owner gets `false`.

Each provider returns a complete total. DSPCore accepts one provider at a time to avoid double counting the backpack. Registration survives save changes. Call `mod.UnregisterInventoryDisplay()` on unload. It returns `true` on removal.

If `hasAnyItem` throws, the item is treated as unowned. If `getItemCount` throws, the build bar uses the vanilla backpack count. Each callback logs at most one warning per registration. Queries continue so transient failures can recover.

## Fixed slots

The BuildBar block also lets a mod place an existing item on a quick build bar slot. It does not create items; it maps an existing `ItemProto` or item id to a `category`, `row`, and `index` slot, then projects those bindings to the game build menu.

## What This Block Gives You

- You do not need to patch `UIBuildMenu.protos` or clone build bar buttons yourself.
- You can describe vanilla row 1 and DSPCore extended rows with the same slot model.
- Legacy BuildBarTool / LDBTool style `SetBuildBar` calls bridge to the same binding model, reducing the risk of multiple build bar patches overwriting each other.
- Extended row buttons reuse vanilla click behavior, icons, item counts, and unlock checks instead of forcing each mod to rebuild that UI behavior.
- DSPCore-owned player overrides can replace author defaults and are saved in the `.dspcore` sidecar.
- Players can reassign, clear or restore individual slots directly on the build bar.

## Capability: Bind Existing Items To Build Bar Slots

Use `mod.BindBuildBar` with a slot and item id to place an existing item on a quick build bar slot:

```csharp
bool accepted = mod.BindBuildBar(new BuildBarSlot(3, 2, 5), itemId: 9554);
```

For a new item, call `.BuildBar(category, row, index, conflictPolicy)` on its `ItemProtoBuilder` so the builder handles an item ID assigned later.

`category`, `row`, and `index` all start from 1. `row = 1` is the vanilla build bar row; `row > 1` is a DSPCore extended row.

Supported range:
- Vanilla row 1: `category` 1-15 and `index` 1-12, including the defense bar.
- DSPCore extended rows: `row` 2-64, `category` 1-9, and `index` 1-12, including extended rows for the defense bar.

Invalid slots or nonpositive item IDs return `false` before registration or deferred resolution. Player overrides accept zero to clear a slot and reject negative IDs.

The background grows upward to fit the current category. Press `Tab` to cycle through rows with shortcut slots. Only the selected row shows and responds to `F1`–`F10`. Changing categories or closing the menu returns to the first row. Mouse clicks work on every row.

Default bindings do not silently replace existing author defaults. When another author default already occupies the slot and the call does not replace it, `mod.BindBuildBar` returns `false` and records a `buildbar.bind.failed` diagnostic containing the slot, status, requested item id, and existing item id. Invalid arguments also return `false` and record that diagnostic. Writing an empty slot, rebinding the same item, or replacing explicitly returns `true` without a failure diagnostic.

To explicitly replace an existing author default, pass the replacement policy:

```csharp
bool replaced = mod.BindBuildBar(
    new BuildBarSlot(3, 2, 5),
    itemId: 9554,
    conflictPolicy: BuildBarConflictPolicy.ReplaceExisting);
```

Convert vanilla positions with `new BuildBarSlot(buildIndex / 100, row, buildIndex % 100)`. When an item ID is not assigned yet, queue it through `ItemProtoBuilder.BuildBar(category, row, index, conflictPolicy)` and the binding applies under the conflict policy once the ID resolves.

## Capability: Player Slot Overrides

The vanilla controls page lists `DSPCore Build Bar Reassign` (left Ctrl by default) and `DSPCore Build Bar Clear` (left Alt by default). All three gestures follow player rebindings.

- Hold Reassign and click a slot to open the vanilla item picker. Cancel to keep the current item.
- Hover over a slot and press Clear. Moving over other slots while holding Clear leaves them intact.
- Hold both keys and click a slot to remove its override and restore the vanilla or author default. This temporarily shows categories with overrides and cleared slots without unlocking buildings. Choose distinct bindings for the two actions.

Category 9 (`category = 9`) supports the same row-1 reassign and clear interactions. Vanilla uses slot 2 in sandbox mode and slot 3 outside sandbox mode, and migrates the item between them when sandbox mode changes; when DSPCore projects category 9 slots 2/3 it records the original vanilla foundation/planting item and restores it to the active slot when the player override is cleared or removed. Explicitly clearing a category 9 slot clears both migration slots.

Player overrides live in `.dspcore`. With managed protos and overrides present, `.dsv` also carries a copy. Loading prefers the sidecar build bar block and uses the embedded copy when that block is absent. Only item IDs change across profiles. Categories, rows, slots and explicit clears stay intact.

The player override layer and binding queries stay internal to DSPCore and are not public author API; players still maintain overrides through the vanilla build bar reassign/clear interactions and DSPCore saves. Overrides take precedence over author defaults and are saved through DSPCore's `.dspcore` sidecar. Passing `0` explicitly empties the slot; removing the override returns to the author default.

## What DSPCore Does After The Call

- Registration records author default slot-to-item bindings. When another author default already occupies the same slot, the default policy keeps the existing binding, returns `false` from `mod.BindBuildBar`, and records a `buildbar.bind.failed` diagnostic instead of silently replacing it.
- Authors that need to replace an existing default must use `BuildBarConflictPolicy.ReplaceExisting`; a successful explicit replacement returns `true`.
- After `UIBuildMenu.StaticLoad`, `row = 1` bindings are written to vanilla `UIBuildMenu.protos`, and the item's `BuildIndex` is updated.
- Category 9 vanilla row-1 slots 2/3 migrate to the active slot based on sandbox mode (slot 2 in sandbox, slot 3 outside sandbox); projection and clearing preserve the original vanilla foundation/planting item and restore it when the override is removed.
- When the build menu opens and refreshes, `row > 1` bindings create or refresh DSPCore extended buttons.
- When an extended button is clicked, DSPCore temporarily injects the item into the current category's vanilla slot and invokes the vanilla build bar click logic.
- Runtime reads effective bindings after applying player overrides on top of author defaults; player overrides are imported and exported with DSPCore saves.
- Deferred item resolvers are isolated per binding: a throwing resolver logs at most one warning and other deferred bindings still materialize. Throwing entries are quarantined instead of being retried on every read or per-frame build bar refresh. Quarantined entries are re-armed once at explicit refresh points: build bar projection after save load or `UIBuildMenu.StaticLoad` (`BuildBarRuntime.Apply`), and the next build menu open (`UIBuildMenu._OnOpen`). A repeated failure stays quarantined without another warning; success applies the conflict policy and invalidates the cached snapshot. Deferred resolvers that return a non-positive value without throwing keep the existing pending-resolution behavior. A resolver that re-enters the registry does not recursively expand the same deferred pass; final state still follows the conflict policy.
- After a player changes a slot through build-bar hotkeys, DSPCore immediately refreshes the current build bar projection.
- If the current save has no DSPCore BuildBar data yet, DSPCore reads RebindBuildBar's `RebindBuildBar/CustomBarBind.cfg` and imports `[BuildBarBinds]` row-1 entries for categories 1-8 as player overrides, skipping category 9 special slots so foundation/planting and sandbox migration stay intact.
- Legacy item IDs follow the current save's mapping once. Explicit clears remain `0`. Missing managed items are skipped with a warning. A read failure reports an error and restores defaults without carrying over the previous world's bindings or a partial import.
- DSPCore normally omits the BuildBar block when there are no player overrides. If the legacy config still contains valid bindings, DSPCore writes an empty block so restoring defaults does not bring those bindings back on reload. An explicit `0` clears a slot and is always saved as an override.
- BuildBar save blocks validate the entry count against the remaining bytes (16 bytes per entry) and reject out-of-range or duplicate slots, so malformed data cannot drive later allocation or overrides.

## Migration Note

Start with `mod.RegisterBuildBarItem(category, item)` or the builder’s `.BuildBar(category)`. Use `mod.BindBuildBar(slot, itemId, conflictPolicy)` for a fixed slot, or the builder’s `.BuildBar(category, row, index, conflictPolicy)` while creating an item.

## What This Block Does Not Own

- It does not create `ItemProto`, recipes, icons, or localization entries; those belong to `mod.CreateProtos(...)`, Icons, and Resources.
- It does not decide whether an item is unlocked; extended buttons use vanilla history unlock state and sandbox instant-item state for interactivity.
- It does not take over RebindBuildBar's rebinding UI, hotkeys, or later config writes; DSPCore only imports existing `CustomBarBind.cfg` entries into its own player override layer. Later DSPCore player edits are written by the build-bar hotkey interaction to the `.dspcore` save.
- `row = 1` is limited by vanilla `UIBuildMenu.protos` dimensions, supporting `category` 1-15 and `index` 1-12; extended rows support `row` 2-64, `category` 1-9, and `index` 1-12. Out-of-range slots are rejected against the same bounds at registration, player overrides, build bar projection, and save block reads.
- Structured binding results, full binding queries, and player override writes are not public author API; they stay internal to DSPCore for runtime, hotkey interactions, and save logic.

## Examples

- `Examples/QuickBarBinding.md`
- `Examples/QuickBarBindingExample.cs`
