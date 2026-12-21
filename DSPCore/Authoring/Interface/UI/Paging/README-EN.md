# Paging and card browsing

After creating the window, set `UiPager.PageFormat`, `UiPagedList<T>.PageFormat` or `browser.List.PageFormat` to a format such as `{0} of {1}` or a localization key. Pages start at 1. Both values are zero for empty lists. Language and format changes refresh the label. Empty or invalid formats fall back to `current / total`.

The `Ui.CardBrowser` overload accepts header and footer heights immediately after total height. Use finite nonnegative heights that leave positive space for the list and detail. `Header` and `Footer` span the browser width and stay fixed while details scroll. A zero height omits that node and returns `null`. The original overload reserves no space. Add child controls once at creation. Selection, page turns and empty refreshes preserve them. See [the example](Examples/CardBrowserExample.cs).

Wheel paging follows Unity's frontmost raycast hit. `AttachWheel(area)` adds a transparent surface behind the children to cover gaps. Overlays need raycast targets. Nested scroll views take priority and paging pauses during text entry. Call `DetachWheel()` for standalone bindings or toggle `WheelPaging` on lists.

`EmptyText` accepts a localization key and defaults to the framework hint when empty. A language or translation revision change rebinds visible rows and details even when `VersionSelector` is unchanged. Read translated values in bind callbacks and subscribe to events only once.
