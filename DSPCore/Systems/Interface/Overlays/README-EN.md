# Overlay And Tooltip Order

This directory holds runtime rules that portal dropdown overlays and raise tooltips; it exposes no author API.

## Dropdown Overlay

- Inside a scroll view, only the list of a DSPCore `UiComboBox` moves outside the nearest `ScrollRect`. Vanilla controls and dropdowns outside scroll views keep their hierarchy.
- Closing or disabling the dropdown restores the original parent, sibling index, anchors, pivot, position, size, offsets, and scale.
- Overlay nodes are reused per host and are only found or created on open and close paths.

## Tooltip Order

- After every `UIButtonTip` and `UIItemTip` `SetTip`, the canvas child holding the tooltip moves to the last sibling so later custom windows cannot cover it.

## Related Files

- `OverlayPortalState.cs`: snapshot data plus sibling clamp and raise rules.
- `OverlayPortalRuntime.cs`: Unity hierarchy portal and restore implementation.
