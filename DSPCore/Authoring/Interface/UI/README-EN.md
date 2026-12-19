# UI Common Framework

The UI block provides common Unity UI scaffolding for DSPCore: window lifecycle helpers, tabbed windows, base controls, declarative grid layout, themed cards, and small descriptor objects.

It does not provide concrete business pages. A mod's own pages, navigation, unlock rules, save state, and business buttons remain owned by that mod or by the relevant authoring capability.

## What This Block Gives You

- Shared window creation, initialization, update, close, and destroy flow, so each mod does not need to patch `UIRoot` again.
- Reusable controls such as check boxes, combo boxes, sliders, flat buttons, image buttons, and image button groups.
- `GridDsl`, `LayoutGrid`, `LayoutTrack`, and `LayoutInsets` for fixed-size UI layout without hand-written coordinate math in every page.
- `GridDsl.FormCard(...)`, `ListCard(...)`, `DetailCard(...)`, and `StatusFooter(...)` for common tool-page scaffolds.
- `UiPageLayout` for vanilla-DSP rectilinear translucent surfaces, 1px horizontal/vertical hairline dividers, frameless section headers, flat sidebar nav rows, slim scrollbars, and state borders (no jarring rounded card boxes).
- Lightweight descriptor objects such as `UiButtonDescriptor` and `UiNodeFactory` for sharing UI metadata across capabilities.

## Visual layouts and bindings

Windows registered through `UiWindowManager` appear in the [designer snapshot](../../../../tools/DSPCore.LayoutEditor/README-EN.md#ui-designer). The default identity uses the plugin associated with the window class assembly and the window name. Control paths include names and same-name ordinals. Call `rect.WithLayoutId("rate")` before export and application for stable IDs. Keep them unique within a window and avoid `$` and `/`.

- Existing window: call `window.ApplyLayout(json)` after building the controls. Only edited property groups apply to existing controls; listeners and player input are preserved. Check the window version if a target is missing, moved or duplicated.
- Declared window: call `mod.RegisterPanel("production", json)` with a matching owner and panel ID. Registering again replaces the design for the next `window.ApplyPanel(mod, "production")`. Snapshots prefer a live window over its declaration.
- Both application methods return a map of control IDs to `RectTransform` instances. Applying again reuses generated controls. Bind events once. Recreate the window after removing controls from a shipped design. See the [production panel example](Examples/PanelDesignExample.cs).

For dual-navigation windows, `$` targets the visible panel. Title, anchor and size changes leave the outer wrapper intact. Reloading undoes the previous preview and removes its temporary controls. If the new design fails, DSPCore attempts to restore the previous preview. Preview controls can be recreated, so bind application events after a non-preview apply.

Title localization refreshes only update the visible panel's title text and do not change `LayoutTitle`, `HasLayoutSize`, or the `$` visible-panel layout contract.

When multiple plugins share an assembly, DSPCore checks the creation call stack for the plugin and falls back to the assembly name. Use `ApplyPanel` to specify the mod and panel explicitly.

## Capability: Window Lifecycle

`UiWindow` starts centered on the same layer as the vanilla storage tank window and hides with the in-game UI. Creation initializes the template automatically. For a small window, set `GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 190f);` once in `_OnCreate()`. Reopening preserves its size and dragged position. Call `ApplyFixedWindowSize()` to restore the default size and center it.

Window titles are resolved as DSPCore localization keys and refresh when the language or localization revision changes; `LayoutTitle` keeps the caller-supplied title, and dual-navigation windows still locate the title under the visible panel.

`UiWindowManager.CreateWindow<T>(name, title)` creates and registers a window. At runtime, DSPCore wires `UiWindowRuntimePatches` into `UIRoot`:

- After `UIRoot._OnOpen`, registered windows are initialized.
- After `UIRoot._OnUpdate`, window updates are forwarded; windows still update while the game is paused.
- Vanilla dialogs and windows handle Esc first. After `UIGame._OnUpdate`, an unconsumed current-frame Esc closes only the topmost active functional DSPCore window if the game is running and no vanilla function window, pause menu or fullscreen UI is active.
- After `UIGame.ShutAllFunctionWindow`, functional windows are closed.
- After `UIRoot._OnDestroy`, windows are freed and destroyed.

Initialization, updates, functional-window closing, top-window Esc closing, and freeing isolate failures per window; one window throwing is logged and no longer blocks the rest of the batch. `UiSidebarWindow.JumpToPage` and `UiDualNavWindow.JumpToPage` resolve the full group and subpage match before switching or expanding anything, so a missing subpage leaves navigation unchanged. `UiDialogWindow` invokes the cancel callback once when closed through its corner close, Esc, or replacement by another dialog; confirming does not invoke cancel and closing again after confirmation does not repeat it.

Mods still decide when to create a window, when to open it, and what the window displays.

## Capability: Multi-Style Window Templates (`UiWindow` / `UiSidebarWindow` / `UiDualNavWindow` / `UiOptionPanelWindow` / `UiDialogWindow`)

DSPCore provides five reusable window shells that mods can inherit or open out of the box:

- `UiWindow`: plain single-page base window shell.
- `UiSidebarWindow`: collapsible left-sidebar grouped navigation window shell (`AddGroup`, `AddPage`, `JumpToPage`, `TryGetCurrentPageRoute`).
- `UiDualNavWindow`: vanilla statistics-panel (P-panel) style shell (`UiDualNavCategory`, `UiDualNavPage`) with dual-axis top-category and left-subpage navigation, draggable top bar with click suppression, native highlight transitions and click audio, lazy page build and per-frame updates, plus `JumpToPage`, `JumpToCategory`, and `TryGetCurrentPageRoute`.
- `UiOptionPanelWindow`: ready-to-use standalone mod settings popup window bound directly to an `OptionSection` or mod GUID (including options not shown on the vanilla settings tab) with zero layout code.
- `UiDialogWindow`: ready-to-use compact message, confirmation, and text-input dialog (`ShowMessage`, `ShowConfirm`, `ShowInput`).

These handle generic in-window navigation and are separate from item/recipe/replicator tabs owned by the `Tabs` capability.

## Capability: Research Result Text And Image Dialog (`UiResearchResultDialog`)

`UiResearchResultDialog` reuses the vanilla research result window instance to show mod text and image prompts. Mods no longer patch `UIResearchResultWindow.SetTechId` themselves, reserve negative tech ids, or keep a dialog dictionary.

- `Show(heading, conclusion, items, windowTitle)`: body heading, conclusion, and optional item icon row; an empty `windowTitle` restores the vanilla title captured before opening.
- `ShowSprite(windowTitle, sprite, conclusion)`: window title, a single large sprite centered in the icon row, and an optional conclusion.

Runtime behavior:

- It drives the vanilla window instance directly: after writing icons, item tooltips, body text, and window height it calls the window's own `_Open()`, so the vanilla expand delay and fade-in stay in effect.
- The window title comes from the caller; after the dialog closes, the title returns to the vanilla title captured before opening, so later vanilla tech unlock results keep their original title.
- Title, body heading and conclusion refresh on language switches, localization revision changes or window reactivation; an empty title or a vanilla tech id restores the vanilla title text.
- Icons and item tooltips are rewritten on every show; the next vanilla tech result refills them with vanilla logic, so no earlier icons remain.
- Text arguments are resolved against localizations registered in DSPCore and otherwise shown as passed, so callers may pass either localization keys or already translated text.
- When the game UI is not ready (`UIRoot`, `UIGame`, or the window is not initialized yet), it returns `false` without throwing, and the caller decides whether to delay or ignore.
- Multiple mods share the same vanilla window instance; a later call collapses the current result and shows again. No negative ids and no static dictionary, so repeated calls do not accumulate memory.
- Closing follows vanilla behavior (Enter, close button, or vanilla fade-out); DSPCore does not take over window input.

## Capability: Base Controls And Reactive Option Binding

Current control wrappers include:

- `UiCheckButton`
- `UiCheckBox` (supports `ConfigEntry<bool>` and `OptionEntry<bool>` two-way binding)
- `UiComboBox` (supports `ConfigEntry<int>`, `OptionEntry<int>`, and `OptionEntry<TEnum>` two-way binding)
- `UiCornerComboBox`
- `UiFlatButton`
- `UiImageButton`
- `UiImageButtonGroup`
- `UiProgressBar` (sharp vanilla-style horizontal progress bar with `GridDsl.ProgressBarNode` and `UiPageLayout.CreateProgressBar`)
- `UiSideSlider`
- `UiSlider`

`UiWindow` and `GridDsl` include direct `OptionEntry<T>` binding overloads (`CheckBoxNode`, `SliderNode`, `LabeledSliderNode`, `LabeledComboBoxNode`, `AddInputField`) with automatic unsubscription on `OnFree`. `UiTextStyle` provides semantic palettes (`UiTextTone`) and non-multiplied vs vanilla 5x HDR material calibration (`UiTextMaterialMode`). `UiPageLayout.CreateScrollableArea` / `GridDsl.ScrollableArea` provide borderless scroll regions with auto-hiding scrollbars, and `UiRoundedSpriteFactory` is public for direct 9-sliced sprite reuse.

`AddCheckBox`, `AddSlider`, `AddSideSlider`, and `AddInputField` require a non-null `OptionEntry`. Changes to option values or metadata refresh visibility, editability, and labels. Controls unsubscribe on destruction. Dropdowns suppress `OnSelChanged` during external `SetIndex` or `SetItems` updates but still notify on user selection.

Control boundary contract:

- `UiSlider`: `WithMinMaxValue` rejects NaN, Infinity, and `min > max`; rejected calls leave the previous range and label unchanged. After applying a new range, the current value clamps into that range without raising `OnValueChanged`. `WithValue` rejects non-finite values and clamps finite values into the current range; programmatic writes are silent and do not raise `OnValueChanged`, while user drags or direct `SliderChanged` calls raise the callback. Callbacks may reenter value updates. Keep Unity control operations on the main thread. `WithLabelFormat` validates the format before mutating state; null or empty falls back to `G`, and an invalid format keeps the previous format and label.
- `UiCheckBox` / `UiCheckButton`: `SetConfigEntry(null)` and `WithConfigEntry(null)` (plus `SetOptionEntry(null)` / `WithOptionEntry(null)` on `UiCheckBox`) unbind the previous source without throwing. While bound, external config or option changes synchronize `Checked` and the check image (`UiCheckButton` also refreshes its colors); clicking or setting `Checked` in code writes back to the bound source, but only clicks raise `OnChecked`. Synchronizing writes do not recursively trigger themselves, destroy automatically unsubscribes, and rebinding detaches old delegates so the old source no longer affects the control.
- `UiSideSlider`, `UiProgressBar`, `UiComboBox` / `UiCornerComboBox`: side sliders share `UiSlider` range, value, and format validation, silent programmatic writes, and callback dispatch outside the lock, validating width, text width, range, and value before creation; `UiProgressBar.SetProgress` rejects NaN and Infinity so the fill `anchorMax.x` is never corrupted; dropdowns accept `SetItems(null)` and `SetConfigEntry(null)`, clamp the selected index to the last item on shrink, and reset to 0 when emptied.
- `UiFlatButton` / `UiCheckButton`: missing `labelText` no longer throws during width/height calculation or `UpdateSize`; `UiCheckButton` still measures from `rectTrans`.
- `UiImageButtonGroup`: null, non-member, and destroyed buttons are ignored or pruned; duplicate adds do not create duplicate members, and removing a member clears its `Group`.

## Capability: Declarative Grid Layout

`GridDsl` provides short factory methods:

```csharp
var root = GridDsl.Grid(
    rows: [GridDsl.Px(72f), GridDsl.Fr(1f)],
    cols: [GridDsl.Fr(1f)],
    rowGap: 16f,
    children:
    [
        GridDsl.Header("Title", "Summary", row: 0, col: 0),
        GridDsl.ContentCard(row: 1, col: 0)
    ]);
```

`GridLayoutRuntime.BuildRoot(window, parent, root)` builds the layout nodes into a `RectTransform` hierarchy.

`GridDsl` card factories reject null form rows, list items, or detail descriptors with `ArgumentNullException`, clamp long-label combo and slider widths to finite non-negative values, and make negative `labelWidth` values collapse to zero in `LabeledValueNode`. `LayoutTrack`, `LayoutInsets`, and `LayoutRect` accept only finite non-negative values; negative, `NaN`, or infinite values throw `ArgumentOutOfRangeException`. `GridLayoutRuntime` treats negative or non-finite `rowGap` / `columnGap` as 0 and rejects negative or out-of-range `row` / `col`, non-positive `rowSpan` / `colSpan`, and spans beyond remaining tracks before indexing track arrays instead of silently clamping invalid spans to 1.

## Capability: Form, List, And Detail Scaffolds

Common tool pages can use the standard card helpers directly:

```csharp
GridDsl.FormCard("Status", rows, row: 1, col: 0);
GridDsl.ListCard("Items", items, item => SelectItem(item), row: 1, col: 0);
GridDsl.DetailCard(detail, row: 1, col: 1);
GridDsl.StatusFooter("Ready", "Close", Close, row: 2, col: 0);
```

These helpers only generate layout nodes. Form rows use `UiFormRowDescriptor`, list items use `UiListItemDescriptor`, and detail panels use `UiDetailDescriptor`. Selection callbacks and concrete business state remain owned by the caller.

## Capability: Vanilla-Style Layout & Divider Primitives (`UiPageLayout`)

`UiPageLayout` follows vanilla Dyson Sphere Program's sharp rectilinear translucent slate visual language (1px hairline dividers instead of nested rounded boxes):

- **Hairline dividers**: `AddHorizontalDivider` and `AddVerticalDivider` (1px horizontal/vertical rules).
- **Flat surfaces & section headers**: `CreateFlatPanel` (sharp rectilinear translucent pane with optional 1px frame) and `CreateSectionHeader` (title + optional count + 1px underline).
- **Flat sidebar nav rows**: `CreateNavRow` (transparent idle fill, subtle cyan active fill, sharp 3px cyan left indicator bar matching vanilla tutorial/options sidebars).
- **Borderless scroll areas**: `CreateScrollableArea` (with auto-hiding slim 5px scrollbar and `RectMask2D` clipping).
- **Page scaffolds**: `CreatePageHeader` (frameless header band + 1px cyan bottom rule), `CreateFooterCard` (frameless footer band + 1px top rule), `CreateContentCard` / `CreateScrollableContentCard` (sharp 1px hairline surfaces), `AddEmptyStateHint`, and `SetCardState`.

`UiRoundedSpriteFactory` remains public for backwards compatibility, while all built-in DSPCore surfaces (Mod Settings tab, New-Game Mod Options sub-page, option popups, progress bars, and scrollbars) use the sharp vanilla style.

`UiPageLayout.SetProgress` ignores a `NaN` progress value and leaves the current `anchorMax` untouched. `AddCardHeader` prefers the parent's resolved `rect.width` (falling back to `sizeDelta.x`) for its separator width so horizontally stretched scroll containers do not collapse. A nav row hover tint restores its normal color when disabled.

## Capability: Descriptors

`UiNodeFactory` can still create lightweight descriptor objects:

```csharp
var button = new UiNodeFactory().Button(
    id: "example.copy",
    title: "Copy",
    tooltip: "Copy error text");
```

Pass this descriptor to `UiNodeFactory.CloneButton(template, parent, button, onClick)` to clone a GameObject with both `Button` and `UIButton`. Before binding the new independent click event and tooltip title/body, the clone clears the template's copied `Button` persistent listeners, `UIButton` `onClick` / `onDoubleClick` / `onRightClick` / `onClickEnable` / `onMouseDown` events, `eventReceiver`, `data`, and `Localizer` components; the template's own events, data, and localizers stay untouched. The clone label is caller-owned, so no `Localizer` remains to refresh it or subscribe again on language changes. The caller sets the label, position and visibility and destroys the clone with its panel.

`button.BindTooltip(refresh, richTitle: true)` refreshes only that button on binding and pointer entry. Update `tips.tipTitle` and `tips.tipText` in the callback. Rebinding replaces the callback only after a successful initial refresh. Rich titles take effect before measurement. Reusing a tooltip for a plain title restores the previous setting. The binding lives as long as the button.

`UiPagingWheel` steps only while hovered and when the wheel delta reaches the threshold. A nonpositive or nonfinite threshold disables paging.

## Capability: Paging Controls (`Ui.Pager` / `Ui.PagedList<T>` / `Ui.CardBrowser<T>`)

The three entries share one paging state so pages no longer hand-roll page labels, slot rebuilds, and detail scroll resets:

- `Ui.Pager(parent, left, top, width, pageSize, objectName)`: previous and next buttons plus a page label, bound to a `UiPagerState`. `SetCount(count)` writes the item count and clamps an out-of-range page; `Step(delta)`, `SetPage(page)`, `Previous()`, and `Next()` turn pages and raise `PageChanged`; `AttachWheel(area)` binds wheel paging to any rectangle.
- Previous and next buttons default to the `DSPCore.UI.Pager.Previous` / `DSPCore.UI.Pager.Next` localization keys (`zh-CN`: “上一页”/“下一页”, `en-US`: “Previous”/“Next”); `PreviousLabel` / `NextLabel` accept either keys or literal text, custom text refreshes on the existing controls when the language or localization revision changes, and a null or empty value clears that button label.
- `Ui.PagedList<T>(parent, objectName, left, top, width, height, keySelector, bind, pageSize, emptyText)`: creates a fixed number of slots and renders only the current page. `bind(index, item, slot)` writes an item into a `UiPagedSlot` (`Title`, `Subtitle`, `Status`, `Icon`, `Progress`). `Refresh(items)` pushes a snapshot and returns `UiPagingChange` flags.
- `Ui.CardBrowser<T>(parent, objectName, left, top, width, height, keySelector, bindList, bindDetail, pageSize, listWidth, emptyText)`: paged list on the left plus scrolling detail on the right; `bindDetail(item, detail)` writes `detail.Title` and `detail.Body`, and the detail remeasures and scrolls back to top when the selected key changes.

Runtime behavior:

- Stable-key selection: selection records the key returned by `keySelector`. After a refresh the selection follows its item through reordering; when the key disappears or goes out of range the selection returns to the first item on the first page; an empty list clears the selection and shows the empty state.
- Widget callbacks and validation: automatic selection changes during `UiPagedList<T>.Refresh` (empty-to-non-empty, removed selection, becoming empty) and cross-page `Select` / `SelectIndex` / `SelectSlot` all raise `SelectionChanged` after rendering; created lists require finite positive `width` and `height`, `RefreshInterval` rejects NaN and Infinity, and a zero or negative interval only stops automatic pulling without affecting manual refresh.
- Out-of-range recovery: when items shrink, the page index clamps to the last page; `UiPagerState.IndexOfSlot` and `SlotOfIndex` return `-1` for out-of-range slots, so the control hides surplus slots instead of destroying nodes.
- Slot reuse: slot nodes are built once and page turns only rebind visible slots; a hidden slot rebinds by full index when it reappears.
- Optional incremental refresh: setting `Source` and `RefreshInterval` (seconds) makes the control pull snapshots on that interval; with `VersionSelector` provided, slots and detail whose key and version are unchanged skip binding. Without a version selector every refresh rebinds conservatively, while text writes still deduplicate by string comparison.
- Wheel paging: turning the mouse wheel while hovering the list, or an area bound through `AttachWheel`, turns pages; `WheelPaging` disables it.
- Detail scroll-to-top: `UiCardBrowser<T>` calls `ScrollToTop` when the selected key changes; a version update of the same selection only remeasures height and keeps the reading position.
- Card browser boundary: `Ui.CardBrowser<T>` requires finite `left`, `top`, `width`, `height`, and `listWidth`, positive sizes, and `listWidth + 16 < width`; the detail card starts at `listWidth + 16` with width `width - listWidth - 16`. `Invalidate` or replacing `VersionSelector` forces detail rebinding while keeping the scroll position for the same selected key; a same-key version update also only remeasures height. When `bindDetail` throws, this detail commit is not recorded and the next refresh retries at the same version; reentrant selection changes inside `bindDetail` win, and the outer bind does not overwrite the newer state or scroll to top twice. Changing `EmptyText` while empty immediately remeasures the empty body height. Built-in detail binding is driven by the list's post-render `AfterRender` hook and is verified separately from the external `SelectionChanged` callback.
- Hot path: per-frame checks read `Time.unscaledTime`, `Input.mouseScrollDelta`, and booleans without string concatenation, LINQ, or new collections; page labels, button state, text content, and borders are written only when values change.

`UiPagedListState<T>` and `UiPagerState` are Unity-free state objects, so paging, selection, and rebind decisions can be verified without a UI. See `Examples/PagedCardBrowser.md` for a runnable scenario.

## What This Block Does Not Own

- It does not register concrete pages.
- It does not decide which game entry point opens a page.
- It does not own item, recipe, icon, or picker content.
- It does not save business window state.
- It does not handle a mod's own unlock conditions, categories, tasks, markets, or other business navigation.
- It does not replace capabilities that already have clear ownership, such as `Tabs`, `PickerSurfaces`, and `ErrorWindow`.
