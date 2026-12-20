# Picker Requests

For immediate positioning on the main thread use `mod.OpenItemPicker(position, onReturn, showLocked: showLocked)` or `mod.OpenRecipePicker(position, onReturn, filter)`. Recipe filtering follows unlock checks and preserves callback identity. An already open window causes a null result.

The Pickers block lets a mod request a vanilla item, recipe, or signal picker from its own UI or flow, then receive the player's selection through a callback.

It does not own the item or recipe registration-position model. Authors still set `GridIndex` when registering items or recipes; when they need a new page, they get a `TabSlot` from Tabs first.

## What This Block Gives You

- You do not need to handle the different popup APIs for `UIItemPicker`, `UIRecipePicker`, and `UISignalPicker` yourself.
- Picker requests enter a DSPCore queue and are consumed during UI update, reducing the risk of opening pickers at the wrong UI timing.
- DSPCore centralizes result filtering, exception reporting, and `null` callbacks on failure.
- One `PickerRequest` model covers item, recipe, and signal selection.
- Live grids for item, recipe, and signal pickers apply request filters and move duplicate `GridIndex` entries to later empty cells so later registrations do not overwrite earlier visible entries.
- Picker row and column counts are derived from final `GridIndex` data; DSPCore expands arrays, materials, mouse hit testing, and visible content size together.

## Capability: Open One Picker

```csharp
mod.QueuePicker(
    kind: PickerKind.Item,
    filter: value => value is ItemProto item && item.ID > 0,
    showLocked: false,
    showAll: false,
    onReturn: value => { /* handle item, recipe, signal id, or null */ });
```

`Kind` chooses the item, recipe, or signal picker. `OnReturn` may receive an `ItemProto`, a `RecipeProto`, a signal id, or `null`.

## What DSPCore Does After The Call

- `Pickers.Open(...)` enqueues the request instead of opening UI immediately; passing a null request throws `ArgumentNullException`.
- `Pickers.OpenRecipe(...)` opens the recipe picker without filtering when `filter` is null.
- Runtime update consumes the current queue and opens pickers one by one.
- Item picker requests set `UIItemPicker.showAll` from `ShowAll` or `ShowLocked`.
- Item, recipe, and signal picker grids apply `Filter` while refreshing. If the returned value still fails `Filter`, DSPCore calls `OnReturn(null)`.
- Vanilla `UIItemPicker`, `UIRecipePicker`, `UISignalPicker`, and `UISignalTagPicker` receive duplicate `GridIndex` fallbacks and dynamic row/column expansion. Blueprint icons, description icons, smart-input icons, and other vanilla surfaces that reuse signal/tag pickers benefit from this.
- If opening or callback handling throws, DSPCore reports the exception to Errors and calls `OnReturn(null)`.

## What This Block Does Not Own

- It does not allocate `TabSlot` values; page registration belongs to Tabs.
- It does not set `GridIndex`; item and recipe cells belong to ProtoRegistration and the proto objects themselves.
- `OnReturn` is not guaranteed to be non-null. Cancel, filter failure, or exceptions all return null.
- It does not provide a custom picker UI; current runtime uses vanilla picker popups.
- It does not skip signal/tag picker injection based on GenesisBook, OrbitalRing, FE, or similar plugin GUIDs; DSPCore owns the vanilla picker surfaces uniformly.
- It does not directly adapt rebuilt picker UIs that do not reuse vanilla pickers. Those third-party surfaces need dedicated runtime adapters.
- It does not accept explicit picker row or column declarations from mods; runtime scans registered `GridIndex` data and computes the layout automatically.

## Examples

- `Examples/PickerRequest.md`
- `Examples/PickerRequestExample.cs`

## Loot Filter And Replicator Window

- Custom `UILootFilter` tabs use negative category types (`-TabSlot.Value`) after the vanilla 0/1/2 buttons so they never collide with the vanilla pick/drop branches; negative categories keep the 8-row pick layout and tooltip branch.
- Custom loot filter pages scan items by their `GridIndex` page, keep unlock and `UILootFilter.showAll` filtering, and expand `indexArray`, `stateArray`, `protoArray`, both `ComputeBuffer`s, icon size, `_Grid`/`_Rect` material parameters, and mouse hit cells together.
- Custom `UIReplicatorWindow` recipe pages use positive `TabSlot.Value` as `currentType`, scan unlocked recipes by `GridIndex` (sandbox direct-obtain ignores unlock), and expand recipe index/state arrays, `ComputeBuffer`s, material parameters, selection positioning, mouse hit testing, and selected recipe positioning together.
- The replicator recipe grid and loot filter use 14 to 17 columns based on item and recipe `GridIndex` values. The crafting queue stays at 14 slots. Item, recipe, signal and signal-tag pickers measure their own content.
- `mod.OpenItemPicker(position, onReturn, filter, showLocked)` accepts a custom `Func<ItemProto, bool>` filter predicate that automatically filters `UIItemPicker.RefreshIcons` and clears when the picker closes, removing the need for separate `UIItemPicker` Harmony patches.

## Mod-Context Picker

`ModContext.PickItem()` and `PickRecipe()` configure one picker call fluently, so authors no longer wrap positions, filters, and callbacks by hand.

```csharp
var handle = context.PickItem()
    .Anchor(triggerButton)
    .ShowAll()
    .Draggable()
    .InitialTab("items")
    .Filter(item => item.ID >= 9000)
    .OnSelected(item => { /* receives null on cancel or failure */ })
    .OpenCancelable();
```

### What DSPCore Does After The Call

- `Anchor(Component)` provides the popup position and identifies the owner described below.
- `InitialTab(string)` resolves the registered tab id to `TabSlot.Value` and uses it as the initial picker page; an unregistered id opens the default page without reporting an error.
- `Filter(Func<T, bool>)` filters during grid refresh like the older entry points and re-checks the returned result once.
- `OnSelected(Action<T?>)` receives exactly one callback for selection, close, cancel, owner loss, or failure; cancel cases receive `null`.
- `InitialTab(1)` and `InitialTab(2)` target vanilla tabs. Other numbers throw. The last initial tab wins. A string ID resolves against the calling mod first, then a unique registered ID.
- `ShowAll()` includes locked entries on the chosen tab. It preserves grid validity, filters and machine restrictions. `Draggable()` enables left-button dragging for this call. Both are off by default and accept `false` to turn them off again.
- `Open()` opens immediately. `OpenCancelable()` also returns a handle. On the UI thread, call `handle.Cancel()` to receive one null result. An old or completed handle has no effect. A call made during close waits for the next update and can be cancelled before then.
- An uninitialized or busy picker returns null to the new caller and leaves the existing session intact.

### Ownership And Lifetime

- The nearest `UiWindow` owns the picker, falling back to the top-level canvas child. When the owner is destroyed or inactive, DSPCore destroys the session, closes the picker, and clears the DSPCore filter request.
- When the owning window switches tabs (the anchor becomes inactive while the window stays alive), DSPCore cancels the session and closes the picker.
- Ownership checks run per frame only while a session is active, with no allocations on the steady path.
- Without `Anchor`, the session ends through the picker's own close flow.

### What It Does Not Own

- It does not allocate tabs or cells; `InitialTab(string)` only reads slots already registered in `Tabs`.
- It does not replace vanilla picker interactions such as Esc or outside clicks; those behave as a normal close and the callback receives `null`.
- The older entries `Pickers.OpenItem`, `Pickers.OpenRecipe`, `Pickers.Open(PickerRequest)`, and `Pickers.GetAll()` keep their previous behavior.

## Dropdown Overlay And Tooltip Order

- Inside a scroll view, a DSPCore `UiComboBox` moves its dropdown list outside the nearest `ScrollRect` while the input stays in place. Outside scroll views, the list moves to the top of the nearest canvas.
- Closing restores the list immediately. Disabling defers restoration to the next update, leaving reopened lists open and releasing lists whose owners were destroyed. Restoration covers the original parent, sibling index, anchors, pivot, position, size, offsets, and scale.
- After every `UIButtonTip` and `UIItemTip` `SetTip`, the canvas child holding the tooltip moves to the last sibling so later custom windows cannot cover it.
- Overlay nodes are reused per host; layers are created or found only on open and close, never allocated on a per-frame path.

See `Examples/PickerSelection.md` for a walkthrough.
