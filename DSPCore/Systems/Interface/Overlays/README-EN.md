# Overlay And Tooltip Order

This directory holds runtime rules that portal dropdown overlays and raise tooltips; it exposes no author API.

## Dropdown Overlay

- Inside a scroll view, only the list of a DSPCore `UiComboBox` or `UiCornerComboBox` moves outside the nearest `ScrollRect`. Outside scroll views, the list moves to the top layer of the nearest canvas. Vanilla controls keep their hierarchy.
- Closing the dropdown restores the original parent, sibling index, anchors, pivot, position, size, offsets, and scale.
- Disabling a control defers restoration until the next update to avoid reparenting during destruction. Reopened lists stay open. Destroyed controls release their detached lists.
- Overlay nodes are reused per host and are only found or created on open and close paths.

## Tooltip Order

- After every `UIButtonTip` and `UIItemTip` `SetTip`, the canvas child holding the tooltip moves to the last sibling so later custom windows cannot cover it.

## Related Files

- `OverlayPortalState.cs`: snapshot data plus sibling clamp and raise rules.
- `OverlayPortalRuntime.cs`: Unity hierarchy portal and restore implementation.
