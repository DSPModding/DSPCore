# UI Common Framework

[Building windows and inspectors](Examples/BuildingWindow.md) · [Slots, text input, scrolling and dialogs](Examples/StandardControls.md)

For `OptionEntry<T>` bindings, `CheckBoxNode`, `LabeledSliderNode` and `LabeledComboBoxNode` take an optional `onChanged` callback before `tooltip` and style options. Read the current labels through `UiComboBox.Items` or `UiCornerComboBox.Items`.

The UI block provides common Unity UI scaffolding for DSPCore: window lifecycle helpers, tabbed windows, base controls, declarative grid layout, themed cards, and small descriptor objects.

It does not provide concrete business pages. A mod's own pages, navigation, unlock rules, save state, and business buttons remain owned by that mod or by the relevant authoring capability.

## What This Block Gives You

- Shared window creation, initialization, update, close, and destroy flow, so each mod does not need to patch `UIRoot` again.
- Reusable controls such as check boxes, combo boxes, sliders, flat buttons, image buttons, and image button groups.
- `GridDsl`, `LayoutGrid`, `LayoutTrack`, and `LayoutInsets` for fixed-size UI layout without hand-written coordinate math in every page.
- `GridDsl.FormCard(...)`, `ListCard(...)`, `DetailCard(...)`, and `StatusFooter(...)` for common tool-page scaffolds.
- `UiPageLayout` for vanilla-DSP rectilinear translucent surfaces, 1px horizontal/vertical hairline dividers, frameless section headers, flat sidebar nav rows, slim scrollbars, and state borders (no jarring rounded card boxes).
- Use `button.Clone(parent, id, titleKey, onClick, tooltipKey)` for an independent copy of a vanilla button.

Bind a vanilla building with `mod.BindBuildingWindow<T>(itemId, bind)` or pass a local key or `"other.mod:key"` for mod buildings. The caller owns the window. Dispose the handle to detach it. See [building windows](Examples/BuildingWindow.md).

## Shared mod HUD button

At plugin startup, keep the handle returned by `var entry = mod.AddHudEntry("settings", "FactoryTools.OpenSettings", Options.OpenWindow);`. DSPCore lists actions from every mod by ascending `Order`, mod GUID and local ID under one **MOD** button. Each mod can use it without reserving screen space or patching game input. The button appears when the game UI is ready. Players can drag it, click to expand or collapse the list, and toggle **Show mod HUD button** on the DSPCore settings page. Visibility defaults to on. With no registrations, the button and its hit area are absent.

- Supply a nonblank `localId` and `titleKey`. The default is text only with order 0. After the click handler you can pass `o => { o.IconPath = "icons/settings.png"; o.Order = 10; o.VisibleWhen = () => enabled; }`. Avoid allocations in the per-frame predicate. An exception hides that entry. When no entries are visible the button disappears. Different mods may use the same local ID. Reusing a live ID within one mod throws `InvalidOperationException`. Call `entry.Dispose()` to release the ID. Repeated disposal is safe. Adding or removing entries collapses the list.
- Titles follow language changes. Icons accept virtual paths, vanilla resource paths and PNG paths relative to the mod's asset root. Missing icons leave the title clickable. The list scrolls beyond eight entries.
- Dragging suppresses clicks. The button ignores actions during text entry. An unclaimed Esc collapses the list when no vanilla window has priority. Selecting an entry collapses the list before calling `onClick`. Callbacks can remove and register entries. `Errors.GetReports()` attributes exceptions to the owning mod.
- Registrations survive UI teardown. DSPCore recreates the controls in the next game. Hiding the button or disposing an entry leaves `mod.BindKey` intact. See [Open mod settings from the HUD or a shortcut](Examples/HudEntry.md).

## Visual layouts and bindings

Windows created with `mod.CreateWindow` appear in the [designer snapshot](../../../../tools/DSPCore.LayoutEditor/README-EN.md#ui-designer). The bound mod and the window name identify each panel. Control paths include names and same-name ordinals. Call `rect.WithLayoutId("rate")` before export and application for stable IDs. Keep them unique within a window and avoid `$` and `/`.

- Existing window: call `window.ApplyLayout(json)` after building the controls. Only edited property groups apply to existing controls; listeners and player input are preserved. Check the window version if a target is missing, moved or duplicated.
- Declared window: use `var id = mod.RegisterPanel(json)` to register a design. Omit `owner` to inherit it from the bound mod or, for direct application, from the window. An explicit owner must match the bound identity. Name the window using the returned ID and call `window.ApplyPanel()`, or call `window.ApplyPanel(id)` for a differently named window. Repeating registration replaces the design on the next application. Snapshots prefer a live window over its declaration.
- Both application methods return a map of control IDs to `RectTransform` instances. Applying again reuses generated controls. Bind events once. Recreate the window after removing controls from a shipped design. See the [production panel example](Examples/PanelDesignExample.cs).

For dual-navigation windows, `$` targets the visible panel. Title, anchor and size changes leave the outer wrapper intact. Reloading undoes the previous preview and removes its temporary controls. If the new design fails, DSPCore attempts to restore the previous preview. Preview controls can be recreated, so bind application events after a non-preview apply.

Title localization refreshes only update the visible panel's title text and do not change `LayoutTitle`, `HasLayoutSize`, or the `$` visible-panel layout contract.

When multiple plugins share an assembly, DSPCore checks the creation call stack for the plugin and falls back to the assembly name. Use `ApplyPanel` to specify the mod and panel explicitly.

## Capability: Window Lifecycle

`UiWindow` starts centered on the same layer as the vanilla storage tank window and hides with the in-game UI. Creation initializes the template automatically. For a small window, set `GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 190f);` once in `_OnCreate()`. Reopening preserves its size and dragged position. Call `ApplyFixedWindowSize()` to restore the default size and center it.

Window titles are resolved as DSPCore localization keys and refresh when the language or localization revision changes; `LayoutTitle` keeps the caller-supplied title, and dual-navigation windows still locate the title under the visible panel.

`mod.CreateWindow<T>(name, title)` creates and registers a window. At runtime, DSPCore wires `UiWindowRuntimePatches` into `UIRoot`:

- After `UIRoot._OnOpen`, registered windows are initialized.
- After `UIRoot._OnUpdate`, window updates are forwarded; windows still update while the game is paused.
- Vanilla dialogs and windows handle Esc first. After `UIGame._OnUpdate`, an unconsumed current-frame Esc collapses the open HUD list or, if the list is closed, closes the topmost active functional DSPCore window. This requires a running game with no active vanilla function window, pause menu or fullscreen UI.
- After `UIGame.ShutAllFunctionWindow`, functional windows are closed.
- After `UIRoot._OnDestroy`, windows are freed and destroyed.

Initialization, updates, functional-window closing, top-window Esc closing, and freeing isolate failures per window; one window throwing is logged and no longer blocks the rest of the batch. `UiSidebarWindow.JumpToPage` and `UiDualNavWindow.JumpToPage` resolve the full group and subpage match before switching or expanding anything, so a missing subpage leaves navigation unchanged. `UiDialogWindow` invokes the cancel callback once when closed through its corner close, Esc, or replacement by another dialog; confirming does not invoke cancel and closing again after confirmation does not repeat it.

Mods still decide when to create a window, when to open it, and what the window displays.

## Capability: Multi-Style Window Templates (`UiWindow` / `UiSidebarWindow` / `UiDualNavWindow` / `UiOptionPanelWindow` / `UiDialogWindow`)

DSPCore provides five reusable window shells that mods can inherit or open out of the box:

- `UiWindow`: plain single-page base window shell.
- `UiSidebarWindow`: collapsible left-sidebar grouped navigation window shell (`AddGroup`, `AddPage`, `JumpToPage`, `TryGetCurrentPageRoute`).
- `UiDualNavWindow`: vanilla statistics-panel (P-panel) style shell (`UiDualNavCategory`, `UiDualNavPage`) with dual-axis top-category and left-subpage navigation, draggable top bar with click suppression, native highlight transitions and click audio, lazy page build and per-frame updates, plus `JumpToPage`, `JumpToCategory`, and `TryGetCurrentPageRoute`.
- `UiOptionPanelWindow` accepts `window.BindMod(filter)` for options owned by a `ModContext` or `window.BindSection(section)` for one section. Rebinding replaces the source. The panel excludes key bindings and respects visibility, read-only and enabled conditions. It includes options that omit `ShowInSettings()`.
- `UiDialogs.Message`, `UiDialogs.Confirm` and `UiDialogs.Input` return a shared `UiDialogWindow` created by Unity. Use the returned instance to close the dialog. Buttons default to `DSPCore.UI.Confirm` and `DSPCore.UI.Cancel`. Empty hints use `DSPCore.UI.Empty` and list actions use `DSPCore.UI.Open`.

These handle generic in-window navigation and are separate from item/recipe/replicator tabs owned by the `Tabs` capability.

## Capability: Research Result Text And Image Dialog (`Ui`)

`Ui` reuses the vanilla research result window instance to show mod text and image prompts. Mods no longer patch `UIResearchResultWindow.SetTechId` themselves, reserve negative tech ids, or keep a dialog dictionary.

- `Ui.ShowResearchResult(heading, conclusion, items, windowTitle)`: body heading, conclusion, and optional item icon row; an empty `windowTitle` restores the vanilla title captured before opening.
- `Ui.ShowResearchSprite(windowTitle, sprite, conclusion)`: window title, a single large sprite centered in the icon row, and an optional conclusion.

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

- `UiCheckButton` and `UiCheckBox` accept `OptionEntry<bool>`.
- `UiComboBox` and `UiCornerComboBox` accept `OptionEntry<int>`, `OptionEntry<TEnum>` and `OptionEntry<string>` with `OptionChoice[]` labels and values.
- Use `BindOption(entry, onChanged)` to bind or rebind either dropdown. Call `Unbind()` to disconnect the option. String choices show localized labels and write raw values. Rebinding and destruction release the old subscription.
- Subscribe with `+=` and unsubscribe with `-=`. `OnChecked` supplies a `bool`, `OnValueChanged` a `float`, and `OnSelChanged` a zero-based index. Button `OnClick` handlers use `Action`.
- `UiFlatButton`
- `UiImageButton`
- `UiImageButtonGroup`
- `UiProgressBar` (sharp vanilla-style horizontal progress bar with `GridDsl.ProgressBarNode` and `UiProgressBar.CreateProgressBar`)
- `UiSideSlider`
- `UiSlider`

Window controls and their factories take the parent before the coordinates. For example, use `window.AddButton(root, 8, 20, "Apply", Apply)` or `window.AddColumnButton(root, 0, 2, 20, "Apply", Apply)` for equal columns. Call `window.DestroyWindow()` to release the window permanently.

Start grid bindings with the source, label and items or mapper. Pass a change handler before an optional `UiGridTooltip`, for example `GridDsl.CheckBoxNode(enabled, "Show", Refresh, new UiGridTooltip("Show", "Show the preview"))`. A scrollable content card shows an automatic scrollbar by default. Set `scrollbarMode: UiScrollbarMode.Hidden` to keep scrolling without the bar.

`window.AddText(...)` and `window.AddTipsButton(...)` track bounds for automatic sizing. `UiWindow` and `GridDsl` support direct `OptionEntry<T>` binding through `CheckBoxNode`, `SliderNode`, `LabeledSliderNode` and `LabeledComboBoxNode`. The discrete `AddSideSlider` overload defaults `textWidth` to 0. Positive values right-align the label. `UiPageLayout` provides colors, text materials and layout helpers. `UiRectTransformUtils` handles positioning and button extensions.

The option overloads of `AddCheckBox`, `AddSlider`, `AddSideSlider` and `Ui.InputField` require a non-null `OptionEntry<T>`. Window and grid bindings follow changes in visibility and editability and disconnect on control destruction or window release. Both dropdowns update the displayed label after `WithIndex`, `WithItems` or a language change. Only user selections fire `OnSelChanged`.

Pass localization keys to `WithLabelText` on `UiCheckBox`, `UiCheckButton` and `UiFlatButton`, or to a button's `WithTip`. Language and translation updates refresh labels and tips while preserving checked state. `WithItems` on `UiComboBox` and `UiCornerComboBox` copies the original keys and preserves selection on language changes without writing back to bound options.

Control boundary contract:

- `UiSlider`: `WithMinMaxValue` rejects NaN, Infinity, and `min > max`; rejected calls leave the previous range and label unchanged. After applying a new range, the current value clamps into that range without raising `OnValueChanged`. `Value` rejects non-finite values and clamps finite values into the current range; programmatic writes are silent and do not raise `OnValueChanged`, while user drags raise the callback. Callbacks may reenter value updates. Keep Unity control operations on the main thread. `WithLabelFormat` validates the format before mutating state; null or empty falls back to `G`, and an invalid format keeps the previous format and label.
- `UiCheckBox` / `UiCheckButton`: `Unbind()` releases the previous source. While bound, external option changes synchronize `Checked` and the check image (`UiCheckButton` also refreshes its colors); clicking or setting `Checked` in code writes back to the bound source, but only clicks raise `OnChecked`. Synchronizing writes do not recursively trigger themselves, destroy automatically unsubscribes, and rebinding detaches old delegates so the old source no longer affects the control.
- `UiSideSlider`, `UiProgressBar`, `UiComboBox` / `UiCornerComboBox`: side sliders share `UiSlider` range, value, and format validation, silent programmatic writes, and callback dispatch outside the lock, validating width, text width, range, and value before creation; `UiProgressBar.Progress` rejects NaN and Infinity so the fill `anchorMax.x` is never corrupted; dropdowns accept `WithItems()` and `Unbind()`, clamp the selected index to the last item on shrink, and reset to 0 when emptied.
- `UiFlatButton` / `UiCheckButton`: missing `LabelText` no longer throws during width/height calculation or `UpdateSize`; `UiCheckButton` still measures from `RectTrans`.
- `UiImageButtonGroup`: null, non-member, and destroyed buttons are ignored or pruned; duplicate adds do not create duplicate members, and removing a member clears its `Group`.
- To set state, assign `button.Selected`, `toggle.Checked`, `slider.Value` or `bar.Progress`. Selecting an image button still updates its group. Use `WithSize` and `WithLabelFormat` for styling. Assigning a slider value refreshes its formatted label. `SetLabelText` overrides the label until the next refresh.

## Item slots, icons and clicks

After game UI initialization, use `Ui.ItemSlot(parent, left, top, item, count, inc)` to create a `UiItemSlot`. Coordinates start at the parent's top left. The default size is 40 pixels. `SetStack` updates the icon, lower-right count, upper-left `+total spray points` badge and vanilla item tooltip together. Omit the count to hide it or pass `0` to show zero. Spray points must be nonnegative and positive points require a positive item count. Your mod handles inventory transfers and persistence.

`Ui.IconSlot` returns a `UiIconSlot`. Call `Bind(proto, count)` to switch among positive-ID `ItemProto`, `RecipeProto` and standalone `SignalProto` objects. Recipes use vanilla recipe tooltips. Signals show their name in a vanilla text tooltip. Resolve encoded signals to their underlying proto first. `Bind(null)` clears the icon, tooltip and badges. Both slots report left and right clicks through `OnClick` and `OnRightClick`. Their `UiClickModifiers` flags can combine `Shift`, `Control` and `Alt`. Subscribe once at creation. Rebinding retains listeners.

## Input, scrolling and confirmation

- `Ui.InputField` and `Ui.NumberField` return `UiInputField`. `Field.text` holds live edits and `Number` holds the last committed number. Numeric input accepts a decimal point and scientific notation within inclusive bounds. Cancellation, invalid syntax, nonfinite values and out-of-range edits restore the committed value. `OnEndEdit` fires on valid submissions. Calling `SetText` or `SetNumber` leaves the callback silent.
- Use `Ui.InputField(parent, left, top, width, nameOption, onChanged)` with an `OptionEntry<string>` from `mod.OptionsSection("Preview").BindString("name", "")`. The field is 30 px tall. To preserve the previous default window field width, pass `width: 210`. For a row centered at `y`, pass `top: y - 15`. A window tracks the field for automatic sizing. Set `input.Root.gameObject.name` and `input.Field.textComponent.fontSize` to customize it. Use `input.Field.onValueChanged` for live edits, `input.OnEndEdit` for accepted submissions and `onChanged` for option changes, including external writes. Cancellation leaves the option untouched.
- `Ui.ScrollView` returns a clipped `UiScrollView` with an auto-hiding scrollbar. Add children to `Content` and pass the measured total height to `SetContentHeight` after layout. Heights must be finite and nonnegative. Short content fills the viewport. Shrinking the content keeps the current offset within the new range. `ScrollToTop()` stops inertia and returns to the top.
- `UiDialogs.Confirm(title, message, onConfirm, onCancel)` uses the shared dialog. Closing or replacing a request cancels it once. Confirming skips cancellation. `UiTips.Popup(message)` displays a vanilla notification in the current language. Use localization keys to refresh signal tips, placeholders, open dialogs and paged content when the language changes. Edits and callbacks survive the refresh.

See the [scenario](Examples/StandardControls.md) and [example code](Examples/StandardControlsExample.cs).

## Capability: Declarative Grid Layout

Each child needs `.At(row, col)` with zero-based indices. `.Span(rowSpan, colSpan)` defaults to one cell. `.Margin(...)` and `.Padding(...)` take a uniform value or `GridDsl.Inset(...)` for individual edges. Repeated settings use the last value. `.Name(...)` sets the node name. `.OnBuilt(...)` adds a handler each time. Grids pass their container before building children. Control nodes pass the typed control after creation.

```csharp
var root = GridDsl.Grid(
    rows: [GridDsl.Px(72f), GridDsl.Fr(1f)],
    cols: [GridDsl.Fr(1f)],
    rowGap: 16f,
    children:
    [
        GridDsl.Header("Title", "Summary").At(0, 0),
        GridDsl.ContentCard().At(1, 0).Span(1, 1).Margin(4f).Padding(8f).Name("body")
    ]);
```

`GridDsl.BuildLayout(window, parent, root)` builds the layout nodes into a `RectTransform` hierarchy.

`GridDsl` card factories reject null form rows, list items, or detail descriptors with `ArgumentNullException`, clamp long-label combo and slider widths to finite non-negative values, and make negative `labelWidth` values collapse to zero in `LabeledValueNode`. `LayoutTrack`, `LayoutInsets`, and `LayoutRect` accept only finite non-negative values; negative, `NaN`, or infinite values throw `ArgumentOutOfRangeException`. `GridDsl.BuildLayout` treats negative or non-finite `rowGap` / `columnGap` as 0 and rejects negative or out-of-range `row` / `col`, non-positive `rowSpan` / `colSpan`, and spans beyond remaining tracks before indexing track arrays instead of silently clamping invalid spans to 1.

## Capability: Form, List, And Detail Scaffolds

Common tool pages can use the standard card helpers directly:

```csharp
GridDsl.FormCard("Status", rows).At(1, 0);
GridDsl.ListCard("Items", items, item => SelectItem(item)).At(1, 0);
GridDsl.DetailCard(detail).At(1, 1);
GridDsl.StatusFooter("Ready", "Close", Close).At(2, 0);
```

These helpers only generate layout nodes. Form rows use `UiFormRowDescriptor`, list items use `UiListItemDescriptor`, and detail panels use `UiDetailDescriptor`. Selection callbacks and concrete business state remain owned by the caller.

## Capability: Vanilla-Style Layout & Divider Primitives (`UiPageLayout`)

Rectangle helpers take `parent, left, top, width, height` followed by required content and an optional `objectName`. For example, `UiPageLayout.CreateContentCard(parent, 8, 12, 320, 180)` uses the default name. `CreateScrollableArea` and `CreateScrollableContentCard` take `contentHeight` before the name.

- **Hairline dividers**: `AddHorizontalDivider` and `AddVerticalDivider` (1px horizontal/vertical rules).
- **Flat surfaces & section headers**: `CreateFlatPanel` (sharp rectilinear translucent pane with optional 1px frame) and `CreateSectionHeader` (title + optional count + 1px underline).
- **Flat sidebar nav rows**: `CreateNavRow` (transparent idle fill, subtle cyan active fill, sharp 3px cyan left indicator bar matching vanilla tutorial/options sidebars).
- **Borderless scroll areas**: `CreateScrollableArea` (with auto-hiding slim 5px scrollbar and `RectMask2D` clipping).
- **Page scaffolds**: `CreatePageHeader` (frameless header band + 1px cyan bottom rule), `CreateFooterCard` (frameless footer band + 1px top rule), `CreateContentCard` / `CreateScrollableContentCard` (sharp 1px hairline surfaces), `AddEmptyStateHint`, and `SetCardState`.

`UiPageLayout.Apply(text, UiTextTone.Body)` applies the default text material and semantic color. `UiTextMaterialMode.VanillaGlow5x` uses a calibrated palette to prevent overexposure.

Set `bar.Progress` to a finite ratio. Values clamp to 0–1. NaN and either infinity throw `ArgumentOutOfRangeException` and leave the fill unchanged. `AddCardHeader` prefers the parent's resolved `rect.width` (falling back to `sizeDelta.x`) for its separator width so horizontally stretched scroll containers do not collapse. A nav row hover tint restores its normal color when disabled.

## Cloning a vanilla button

The template must have both `UIButton` and `UnityEngine.UI.Button` components.

```csharp
var button = template.Clone(parent, "example.copy", "example.title", Copy, "example.tooltip");
button.SetText("example.copy.label");
```

`Clone` removes copied click listeners, event receivers, data and localizers while preserving the template. The two keys set the tooltip title and body. The label keeps its original text. `SetText(textKey)` translates the label, updates an existing `Localizer` and falls back to the original text. The clone has no localizer, so the caller refreshes the label, positions the button and destroys it with the panel.

`button.BindTooltip(refresh, richTitle: true)` refreshes only that button on binding and pointer entry. Update `tips.tipTitle` and `tips.tipText` in the callback. Rebinding replaces the callback only after a successful initial refresh. Rich titles take effect before measurement. Reusing a tooltip for a plain title restores the previous setting. The binding lives as long as the button.


## Capability: Paging Controls (`Ui.Pager` / `Ui.PagedList<T>` / `Ui.CardBrowser<T>`)

The three entries share one paging state so pages no longer hand-roll page labels, slot rebuilds, and detail scroll resets:

- `Ui.Pager(parent, left, top, width, pageSize, objectName)`: previous and next buttons plus a page label. Read `PageIndex`, `PageCount` and `PageSize` directly. `SetCount(count)` writes the item count and clamps an out-of-range page; `Step(delta)`, `SetPage(page)`, `Previous()`, and `Next()` turn pages and raise `PageChanged`; `AttachWheel(area)` binds wheel paging to any rectangle.
- Previous and next buttons default to the `DSPCore.UI.Pager.Previous` / `DSPCore.UI.Pager.Next` localization keys (`zh-CN`: “上一页”/“下一页”, `en-US`: “Previous”/“Next”); `PreviousLabel` / `NextLabel` accept either keys or literal text, custom text refreshes on the existing controls when the language or localization revision changes, and a null or empty value clears that button label.

The optional final `configure` callback sets `ObjectName`, `PageSize` and `EmptyText`. Card browsers also accept `ListWidth`, `HeaderHeight` and `FooterHeight`. Both fixed areas default to zero height.

- `Ui.PagedList<T>(parent, left, top, width, height, keySelector, bind, configure)`: creates a fixed number of slots and renders only the current page. `bind(index, item, slot)` writes an item into a `UiPagedSlot` (`Title`, `Subtitle`, `Status`, `Icon`, `Progress`). `Refresh(items)` pushes a snapshot and returns `UiPagingChange` flags.
- `Ui.CardBrowser<T>(parent, left, top, width, height, keySelector, bindList, bindDetail, configure)`: paged list on the left plus scrolling detail on the right; `bindDetail(item, detail)` writes `detail.Title` and `detail.Body`, and the detail remeasures and scrolls back to top when the selected key changes.

Runtime behavior:

- Stable-key selection: selection records the key returned by `keySelector`. After a refresh the selection follows its item through reordering; when the key disappears or goes out of range the selection returns to the first item on the first page; an empty list clears the selection and shows the empty state.
- Widget callbacks and validation: automatic selection changes during `UiPagedList<T>.Refresh` (empty-to-non-empty, removed selection, becoming empty) and cross-page `Select` / `SelectIndex` / `SelectSlot` all raise `SelectionChanged` after rendering; created lists require finite positive `width` and `height`, `RefreshInterval` rejects NaN and Infinity, and a zero or negative interval only stops automatic pulling without affecting manual refresh.
- When the list shrinks, the control clamps the page to the last available one and hides surplus slots.
- Slot reuse: slot nodes are built once and page turns only rebind visible slots; a hidden slot rebinds by full index when it reappears.
- Optional incremental refresh: setting `Source` and `RefreshInterval` (seconds) makes the control pull snapshots on that interval; with `VersionSelector` provided, slots and detail whose key and version are unchanged skip binding. Without a version selector every refresh rebinds conservatively, while text writes still deduplicate by string comparison.
- Only the frontmost hit receives wheel input. Overlays must accept raycasts. Nested `ScrollRect` controls scroll first. Wheel paging pauses during text entry. Disable it with `WheelPaging` on lists or `DetachWheel()` on a standalone pager.
- Detail scroll-to-top: `UiCardBrowser<T>` calls `ScrollToTop` when the selected key changes; a version update of the same selection only remeasures height and keeps the reading position.
- Card browser boundary: `Ui.CardBrowser<T>` requires finite `left`, `top`, `width`, `height`, and `listWidth`, positive sizes, and `listWidth + 16 < width`; the detail card starts at `listWidth + 16` with width `width - listWidth - 16`. `Invalidate` or replacing `VersionSelector` forces detail rebinding while keeping the scroll position for the same selected key; a same-key version update also only remeasures height. When `bindDetail` throws, this detail commit is not recorded and the next refresh retries at the same version; reentrant selection changes inside `bindDetail` win, and the outer bind does not overwrite the newer state or scroll to top twice. Changing `EmptyText` while empty immediately remeasures the empty body height. Built-in detail binding is driven by the list's post-render `AfterRender` hook and is verified separately from the external `SelectionChanged` callback.
- Hot path: per-frame checks read `Time.unscaledTime`, `Input.mouseScrollDelta`, and booleans without string concatenation, LINQ, or new collections; page labels, button state, text content, and borders are written only when values change.

Subscribe with `pager.PageChanged += current => ...` and `browser.SelectionChanged += key => ...`. See [the card browser example](Examples/PagedCardBrowser.md).

## What This Block Does Not Own

- It does not register concrete pages.
- It does not decide which game entry point opens a page.
- It does not own item, recipe, icon, or picker content.
- It does not save business window state.
- It does not handle a mod's own unlock conditions, categories, tasks, markets, or other business navigation.
- It does not replace capabilities that already have clear ownership, such as `Tabs`, `PickerSurfaces`, and `ErrorWindow`.
