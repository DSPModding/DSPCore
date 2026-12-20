# BuildBar

## Automatic placement by vanilla category

Use your bound `mod` and an existing item before loading finishes. DSPCore finds free slots for you.

```csharp
mod.AddToBuildBar(category: 3, item: itemProto);
```

A null item, a category outside 1–9 or a late declaration returns `false`. A `true` result accepts the declaration. IDs may be assigned later. At placement time DSPCore skips IDs outside 1–11999 or absent from LDB and logs a warning.

- Placement runs once after load callbacks finish and the vanilla table is ready. Within each category and mod, DSPCore sorts by final item ID and splits every ten items into a group, keeping the remainder together. Each ID appears once per category. Vanilla and explicit placements take priority. For duplicate declarations across mods, the first GUID in ordinal order wins.
- Longer groups go first, with ties ordered by GUID. Each group takes the first contiguous space that fits, scanning slots 1–10 left to right from the bottom row up. On an empty bar, 5+2 share a row, 8+8 use two rows and 12+8 form rows of 10 and 8+2. Groups that cannot fit by row 64 are skipped with a warning.
- Placement skips vanilla slots, explicit bindings including pending ones, existing player overrides including clears, and category 9 migration slots 2 and 3 on row 1. Locked items keep their positions. Unlocking, switching saves and reopening the menu leave the layout intact. Later player changes mask individual slots until the override is removed.

An item can appear in multiple categories. Each slot works independently. The native `ItemProto.BuildIndex` holds one position, so DSPCore writes the lowest index among the first-row defaults projected in this pass. Player overrides do not participate in this choice.

## Inventory display

Inventory mods can call `mod.RegisterInventoryDisplay(count, owns)`. Extended rows show the total count and allow owned items, as does the item picker. Queries must be read-only. Consumption stays with the mod. The same owner may update callbacks. A second owner gets `false`.

Each provider returns a complete total. DSPCore accepts one provider at a time to avoid double counting the backpack. Registration survives save changes. Call `mod.UnregisterInventoryDisplay()` on unload. It returns `true` on removal.

If `owns` throws, the item is treated as unowned. If `count` throws, the build bar uses the vanilla backpack count. Each callback logs at most one warning per registration. Queries continue so transient failures can recover.

## Fixed slots

The BuildBar block also lets a mod place an existing item on a quick build bar slot. It does not create items; it maps an existing `ItemProto` or item id to a `category`, `row`, and `index` slot, then projects those bindings to the game build menu.

## What This Block Gives You

- You do not need to patch `UIBuildMenu.protos` or clone build bar buttons yourself.
- You can describe vanilla row 1 and DSPCore extended rows with the same slot model.
- Legacy BuildBarTool / LDBTool style `SetBuildBar` calls bridge to the same binding model, reducing the risk of multiple build bar patches overwriting each other.
- Extended row buttons reuse vanilla click behavior, icons, item counts, and unlock checks instead of forcing each mod to rebuild that UI behavior.
- DSPCore-owned player overrides can replace author defaults and are saved in the `.dspcore` sidecar.
- Players can hold the build-bar reassign key and click a slot to bind an item through the vanilla item picker, or hold the clear key over a slot to explicitly empty it.

## Capability: Bind Existing Items To Build Bar Slots

If you already have an `ItemProto`, prefer the extension method:

```csharp
itemProto.SetBuildBar(category: 3, row: 2, index: 5);
```

If you only have an item id, use the short entry point:

```csharp
BuildBar.BindQuickBar(category: 3, row: 2, index: 5, itemId: 9554);
```

`category`, `row`, and `index` all start from 1. `row = 1` is the vanilla build bar row; `row > 1` is a DSPCore extended row.

Supported range:
- Vanilla row 1: `category` 1-15 and `index` 1-12, including the defense bar.
- DSPCore extended rows: `row` 2-64, `category` 1-9, and `index` 1-12, including extended rows for the defense bar.

When any argument is below 1, outside the ranges above, or `itemId` is less than or equal to 0, binding and player override calls return `Invalid` / `false` without writing the registry or triggering deferred resolvers.

The background grows upward to fit the current category. Press `Tab` to cycle through rows with shortcut slots. Only the selected row shows and responds to `F1`–`F10`. Changing categories or closing the menu returns to the first row. Mouse clicks work on every row.

Default bindings do not silently replace existing author defaults. If you need to know whether a target slot is already occupied, use the structured result entry:

```csharp
BuildBarBindResult result = itemProto.SetBuildBarWithResult(category: 3, row: 2, index: 5);
if (result.Status == BuildBarBindStatus.Occupied)
{
    // ExistingItemId is the current author-default item occupying this slot.
}
```

To explicitly replace an existing author default, pass the replacement policy:

```csharp
itemProto.SetBuildBarWithResult(
    category: 3,
    row: 2,
    index: 5,
    conflictPolicy: BuildBarConflictPolicy.ReplaceExisting);
```

`BuildBarBindStatus.Applied` means an empty slot was written; `AlreadyBound` means the slot already contains the same item; `Occupied` means another author default exists and was kept; `Replaced` means the explicit policy replaced it; `Invalid` means invalid arguments. The old bool entry only reports whether the requested item became the current author default.

## Capability: Player Slot Overrides

DSPCore reuses the build bar itself as the player rebinding entry. Holding the `DSPCore Build Bar Reassign` key and clicking a slot opens the vanilla item picker. Holding the `DSPCore Build Bar Clear` key over a slot explicitly clears that slot. Both keys are injected into the vanilla key-binding page.

Category 9 (`category = 9`) supports the same row-1 reassign and clear interactions. Vanilla uses slot 2 in sandbox mode and slot 3 outside sandbox mode, and migrates the item between them when sandbox mode changes; when DSPCore projects category 9 slots 2/3 it records the original vanilla foundation/planting item and restores it to the active slot when the player override is cleared or removed. Explicitly clearing a category 9 slot clears both migration slots.

Player overrides live in `.dspcore`. With managed protos and overrides present, `.dsv` also carries a copy. Loading prefers the sidecar build bar block and uses the embedded copy when that block is absent. Only item IDs change across profiles. Categories, rows, slots and explicit clears stay intact.

If your own UI also lets players rebind build bar slots, write to the same player override layer:

```csharp
BuildBar.SetPlayerOverride(category: 3, row: 2, index: 5, itemId: 9555);
BuildBar.ClearPlayerOverride(new BuildBarSlot(3, 2, 5));
```

Overrides take precedence over author defaults and are saved through DSPCore's `.dspcore` sidecar. Passing `itemId = 0` explicitly empties the slot; call `ClearPlayerOverride(...)` to remove the override and return to the author default.
`BuildBar.OpenEditor()` remains only as an obsolete source-compatibility entry and no longer opens a separate window.

## What DSPCore Does After The Call

- Registration records author default slot-to-item bindings. When another author default already occupies the same slot, the default policy keeps the existing binding and returns `Occupied` instead of silently replacing it.
- Authors that need to replace an existing default must use `BuildBarConflictPolicy.ReplaceExisting`; the result's `ExistingItemId` tells you which old item was replaced or kept.
- If `category`, `row`, or `index` is less than 1 or outside the supported ranges above, or item id is less than or equal to 0, bindings and player overrides are rejected and return `Invalid` / `false`.
- After `UIBuildMenu.StaticLoad`, `row = 1` bindings are written to vanilla `UIBuildMenu.protos`, and the item's `BuildIndex` is updated.
- Category 9 vanilla row-1 slots 2/3 migrate to the active slot based on sandbox mode (slot 2 in sandbox, slot 3 outside sandbox); projection and clearing preserve the original vanilla foundation/planting item and restore it when the override is removed.
- When the build menu opens and refreshes, `row > 1` bindings create or refresh DSPCore extended buttons.
- When an extended button is clicked, DSPCore temporarily injects the item into the current category's vanilla slot and invokes the vanilla build bar click logic.
- Runtime reads effective bindings after applying player overrides on top of author defaults; player overrides are imported and exported with DSPCore saves.
- Deferred item resolvers are isolated per binding: a throwing resolver logs at most one warning and other deferred bindings still materialize. Throwing entries are quarantined instead of being retried on every read or per-frame build bar refresh. Quarantined entries are re-armed once at explicit refresh points: build bar projection after save load or `UIBuildMenu.StaticLoad` (`BuildBarRuntime.Apply`), and the next build menu open (`UIBuildMenu._OnOpen`). A repeated failure stays quarantined without another warning; success applies the conflict policy and invalidates the cached snapshot. Deferred resolvers that return a non-positive value without throwing keep the existing pending-resolution behavior. A resolver that re-enters the registry does not recursively expand the same deferred pass; final state still follows the conflict policy.
- After a player changes a slot through build-bar hotkeys, DSPCore immediately refreshes the current build bar projection.
- If the current save has no DSPCore BuildBar data yet, DSPCore reads RebindBuildBar's `RebindBuildBar/CustomBarBind.cfg` and imports `[BuildBarBinds]` row-1 entries for categories 1-8 as player overrides, skipping category 9 special slots so foundation/planting and sandbox migration stay intact.
- DSPCore normally omits the BuildBar block when there are no player overrides. If the legacy config still contains valid bindings, DSPCore writes an empty block so restoring defaults does not bring those bindings back on reload. An explicit `0` clears a slot and is always saved as an override.
- BuildBar save blocks validate the entry count against the remaining bytes (16 bytes per entry) and reject out-of-range or duplicate slots, so malformed data cannot drive later allocation or overrides.

## Migration Note

Legacy `BuildBarTool` / `LDBTool.SetBuildBar` shims belong in the standalone `DSPModCompat` project. Mods targeting DSPCore should use `ItemProto.SetBuildBar(...)` or `BuildBar.BindQuickBar(...)` directly.

## What This Block Does Not Own

- It does not create `ItemProto`, recipes, icons, or localization entries; those belong to ProtoRegistration, Icons, and Resources.
- It does not decide whether an item is unlocked; extended buttons use vanilla history unlock state and sandbox instant-item state for interactivity.
- It does not take over RebindBuildBar's rebinding UI, hotkeys, or later config writes; DSPCore only imports existing `CustomBarBind.cfg` entries into its own player override layer. Later DSPCore player edits are written by the build-bar hotkey interaction to the `.dspcore` save.
- `row = 1` is limited by vanilla `UIBuildMenu.protos` dimensions, supporting `category` 1-15 and `index` 1-12; extended rows support `row` 2-64, `category` 1-9, and `index` 1-12. Out-of-range slots are rejected against the same bounds at registration, player overrides, build bar projection, and save block reads.

## Examples

- `Examples/QuickBarBinding.md`
- `Examples/QuickBarBindingExample.cs`
