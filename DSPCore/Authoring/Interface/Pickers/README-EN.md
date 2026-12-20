# Item, recipe and signal pickers

Use the bound mod from a main-thread UI callback. DSPCore handles the vanilla popup, grid filtering and cancellation, so a mod can select a value without patching each picker.

| Entry | Result |
| --- | --- |
| `mod.PickItem()` | `ItemProto?` |
| `mod.PickRecipe()` | `RecipeProto?` |
| `mod.PickSignal()` | Encoded signal ID (`int?`), including item and recipe icons. Vanilla zero becomes `null`. |

```csharp
var handle = mod.PickItem()
    .Anchor(button)
    .Position(new Vector2(50f, 350f))
    .InitialTab("machines")
    .ShowLocked()
    .Draggable()
    .Filter(item => item.ID >= 9000)
    .OnSelected(item => { if (item != null) selectedItemId = item.ID; })
    .OpenCancelable();
```

## Configure and open

- `Position(Vector2)` takes finite coordinates relative to the popup parent. It takes priority over `Anchor(Component)` in either call order. Without a position the popup uses the anchor location or the origin.
- `InitialTab(1)` and `InitialTab(2)` select vanilla item pages, including the corresponding icon pages in the signal picker. Other numbers throw. A string resolves against this mod first, then a unique ID. Unknown IDs leave the default page. The last setting wins.
- `ShowLocked()` includes locked items and recipes while retaining machine restrictions and filters. Signal icons already follow vanilla visibility independently of unlocks. `Draggable()` enables left-button dragging. Both settings default to false and accept false to turn them off.
- `Filter(...)` runs during grid refresh and again on the final candidate. Errors are reported under the calling mod. A rejected result, cancellation, or unavailable or busy picker sends one `null` to `OnSelected(...)`. An existing selection stays active when another caller finds it busy.
- `Open()` opens immediately. `OpenCancelable()` also returns a `PickerHandle`. On the UI thread, `handle.Cancel()` ends only this call. A same-kind open inside a close callback waits until the next update and can be cancelled while waiting.
- The nearest `UiWindow` or top-level canvas child owns an anchored popup. Losing the window or disabling the anchor closes the popup and releases its filter. Without an anchor, use the vanilla close controls or the handle. UI teardown releases pending handles.

## Vanilla surfaces

Register tabs with `mod.AddTab(...)` and assign native `GridIndex` cells with `GridIndexes.From(...)`. DSPCore sizes arrays, buffers, materials, hit testing and visible content from the grid data, moving collisions to later empty cells. This covers the vanilla item, recipe, signal and tag-icon grids, including other windows that reuse them. Independent third-party pickers need their own adapters.

## Loot Filter And Replicator Window

- Custom `UILootFilter` tabs use negative category types (`-TabSlot.Value`) after the vanilla 0/1/2 buttons so they never collide with the vanilla pick/drop branches; negative categories keep the 8-row pick layout and tooltip branch.
- Custom loot filter pages scan items by their `GridIndex` page, keep unlock and `UILootFilter.showAll` filtering, and expand `indexArray`, `stateArray`, `protoArray`, both `ComputeBuffer`s, icon size, `_Grid`/`_Rect` material parameters, and mouse hit cells together.
- Custom `UIReplicatorWindow` recipe pages use positive `TabSlot.Value` as `currentType`, scan unlocked recipes by `GridIndex` (sandbox direct-obtain ignores unlock), and expand recipe index/state arrays, `ComputeBuffer`s, material parameters, selection positioning, mouse hit testing, and selected recipe positioning together.
- The replicator recipe grid and loot filter use 14 to 17 columns based on item and recipe `GridIndex` values. The crafting queue stays at 14 slots. Item, recipe, signal and signal-tag pickers measure their own content.

## Dropdown Overlay And Tooltip Order

- Inside a scroll view, a DSPCore `UiComboBox` moves its dropdown list outside the nearest `ScrollRect` while the input stays in place. Outside scroll views, the list moves to the top of the nearest canvas.
- Closing restores the list immediately. Disabling defers restoration to the next update, leaving reopened lists open and releasing lists whose owners were destroyed. Restoration covers the original parent, sibling index, anchors, pivot, position, size, offsets, and scale.
- After every `UIButtonTip` and `UIItemTip` `SetTip`, the canvas child holding the tooltip moves to the last sibling so later custom windows cannot cover it.
- Overlay nodes are reused per host; layers are created or found only on open and close, never allocated on a per-frame path.

See `Examples/PickerSelection.md` for a walkthrough.
