# UI Common Framework

[Building windows and inspectors](Examples/BuildingWindow.md) · [Slots, text input, scrolling and dialogs](Examples/StandardControls.md)

Use `mod.CreateWindow<T>(name, title)` to create a window after the game UI is ready. Build controls with `Ui` and pass the parent rectangle first. For example, `Ui.Button(root, 8, 24, "Apply", Apply)` creates a localized button. Your mod decides when to open the window and what each action does.

## What This Block Gives You

- Shared window creation, initialization, update, close, and destroy flow, so each mod does not need to patch `UIRoot` again.
- Reusable controls such as check boxes, combo boxes, sliders, flat buttons, and image buttons.
- `GridDsl`, `LayoutGrid`, `LayoutTrack`, and `Margin` / `Padding` for fixed-size UI layout without hand-written coordinate math in every page.
- `GridDsl.ContentCard`, `ScrollableContentCard` and `StatusFooter` for common tool pages.
- Use `button.Clone(parent, id, titleKey, onClick, tooltipKey)` for an independent copy of a vanilla button.

Bind a vanilla building with `mod.BindBuildingWindow<T>(itemId, bind)` or pass a local key or `"other.mod:key"` for mod buildings. The caller owns the window. Dispose the handle to detach it. See [building windows](Examples/BuildingWindow.md).

After the player closes a building window, the next tick releases the instance. Inspecting the same entity again reopens only closed bindings, even within the same frame. Other mods keep their open windows and mounted inspector panels.

## Shared mod HUD button

At plugin startup, keep the handle returned by `var entry = mod.AddHudEntry("settings", "FactoryTools.OpenSettings", Options.OpenWindow);`. DSPCore lists actions from every mod by ascending `Order`, mod GUID and local ID under one **MOD** button. Each mod can use it without reserving screen space or patching game input. The button appears when the game UI is ready. Players can drag it, click to expand or collapse the list, and toggle **Show mod HUD button** on the DSPCore settings page. Visibility defaults to on. With no registrations, the button and its hit area are absent.

- Supply a nonblank `localId` and `titleKey`. The default is text only with order 0. After the click handler you can pass `o => { o.IconPath = "icons/settings.png"; o.Order = 10; o.VisibleWhen = () => enabled; }`. Avoid allocations in the per-frame predicate. An exception hides that entry. When no entries are visible the button disappears. Different mods may use the same local ID. Reusing a live ID within one mod throws `InvalidOperationException`. Call `entry.Dispose()` to release the ID. Repeated disposal is safe. Adding or removing entries collapses the list.
- Titles follow language changes. Icons accept virtual paths, vanilla resource paths and PNG paths relative to the mod's asset root. Missing icons leave the title clickable. The list scrolls beyond eight entries.
- Dragging suppresses clicks. The button ignores actions during text entry. An unclaimed Esc collapses the list when no vanilla window has priority. Selecting an entry collapses the list before calling `onClick`. Callbacks can remove and register entries. `Errors.BuildDiagnosticText()` attributes exceptions to the owning mod.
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
- Open windows receive updates after `UIRoot._OnUpdate`, including while paused and in the main menu.
- Vanilla message boxes and text input have first priority. An unhandled Esc closes the top mod dialog before the main menu, settings or load window can consume it. During play, if no vanilla function window, pause menu or fullscreen UI has priority, Esc next tries to collapse the HUD list and then to close the top functional window.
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

The parent rectangle determines the containing window, including through nested panels. Controls can also live in a vanilla inspector. Text, buttons, checkboxes, dropdowns and sliders use the left midpoint at `(x, y)` measured from the parent’s top left. They contribute to `window.AutoFitWindowSize()`. Use `window.DestroyWindow()` for permanent removal.

| Task | Call | Behavior |
| --- | --- | --- |
| Label or hint | `Ui.Text(root, 8, 20, title)`, `Ui.TipsButton(root, 200, 20, title, body)` | Labels size to their translated text. |
| Action | `Ui.Button(root, 8, 56, title, Apply)`, `Ui.FlatButton(root, 8, 56, title, Apply)` | Pass a localized title and a click callback. |
| Equal columns | `Ui.ColumnButton(root, 0, 2, 56, title, Apply)` | Columns start at zero across the 1082 px design width. |
| Proto button | `Ui.ImageButton(root, 8, 96, item)` | Set `Selected`, call `SetCount` or subscribe to `OnClick`. |
| Boolean option | `Ui.CheckBox(root, 8, 140, enabled)`, `Ui.CheckButton(root, 8, 140, enabled)` | Pass an initial bool or a reactive option. The bound checkbox defaults to the option display name. |
| Dropdown | `Ui.ComboBox(root, 8, 180, corner: true).WithItems("A", "B").BindOption(mode)` | Omit `corner` for the standard style capped at eight visible rows. Read translated choices via `Items` and the zero-based selection via `Index`. |
| Slider | `Ui.Slider(root, 8, 220, multiplier, new[] { 1, 2, 5 }, sideLabelWidth: 48)` | Omit the side width for a handle label. Positive widths align right, zero or negative widths align left. |
| Progress | `Ui.ProgressBar(root, 8, 250, 200, 10)` | Uses the top-left corner. Assign a finite `Progress` value, clamped to 0–1. |

For an unbound slider, pass `value, minValue, maxValue`. Bound sliders accept a nonempty discrete array (sorted on a copy) or a `UiWindow.ValueMapper<T>`, including `new UiWindow.RangeValueMapper<int>(1, 10)`. The option overloads require a non-null entry. A bound slider uses the option’s format, step and editability. Dropdowns bind to integer indices, enums or string choices. String choices supply their own localized labels and write raw values. `WithItems` copies keys and preserves selection on language changes. Only user selections fire `OnSelChanged`.

Rebinding with `BindOption` releases the old source on toggles and dropdowns. `Unbind()` disconnects it explicitly. Window release or control destruction disconnects option listeners. Subscribe once at creation. `OnChecked` reports a bool, `OnValueChanged` a float and `OnSelChanged` a zero-based index. `WithLabelText` and `WithTip` accept localization keys on controls that support them.

### Control behavior

- `UiSlider`: `WithMinMaxValue` rejects NaN, Infinity, and `min > max`; rejected calls leave the previous range and label unchanged. After applying a new range, the current value clamps into that range without raising `OnValueChanged`. `Value` rejects non-finite values and clamps finite values into the current range; programmatic writes are silent and do not raise `OnValueChanged`, while user drags raise the callback. Callbacks may reenter value updates. Keep Unity control operations on the main thread. `WithLabelFormat` validates the format before mutating state; null or empty falls back to `G`, and an invalid format keeps the previous format and label.
- `UiCheckBox` / `UiCheckButton`: `Unbind()` releases the previous source. While bound, external option changes synchronize `Checked` and the check image (`UiCheckButton` also refreshes its colors); clicking or setting `Checked` in code writes back to the bound source, but only clicks raise `OnChecked`. Synchronizing writes do not recursively trigger themselves, destroy automatically unsubscribes, and rebinding detaches old delegates so the old source no longer affects the control.
- Side labels require a finite width and a finite nonnegative track width. `combo.WithIndex(i)` updates `combo.Index` silently. When `WithItems(...)` shortens the list, an out-of-range selection moves to the last item. Clearing the list resets the index to zero. These updates leave `OnSelChanged` for user selections.
- `UiFlatButton` / `UiCheckButton`: missing `LabelText` no longer throws during width/height calculation or `UpdateSize`; `UiCheckButton` still measures from `RectTrans`.
- To set state, assign `button.Selected`, `toggle.Checked`, `slider.Value` or `bar.Progress`. Use `WithSize` and `WithLabelFormat` for styling. Assigning a slider value refreshes its formatted label. `SetLabelText` overrides the label until the next refresh.

## Item slots, icons and clicks

After game UI initialization, use `Ui.ItemSlot(parent, left, top, item, count, inc)` to create a `UiIconSlot`. Coordinates start at the parent's top left. The default size is 40 pixels. `SetStack` updates the icon, lower-right count, upper-left `+total spray points` badge and vanilla item tooltip together. Omit the count to hide it or pass `0` to show zero. Spray points must be nonnegative and positive points require a positive item count. Your mod handles inventory transfers and persistence.

`Ui.IconSlot` returns a `UiIconSlot`. Call `Bind(proto, count)` to switch among positive-ID `ItemProto`, `RecipeProto` and standalone `SignalProto` objects. Recipes use vanilla recipe tooltips. Signals show their name in a vanilla text tooltip. Resolve encoded signals to their underlying proto first. `Bind(null)` clears the icon, tooltip and badges. Both slots report left and right clicks through `OnClick` and `OnRightClick`. The callback receives a tuple of booleans. Use `keys.Shift`, `keys.Control` and `keys.Alt` to check the modifiers held together at click time. Subscribe once at creation. Rebinding retains listeners.

## Input, scrolling and confirmation

- `Ui.InputField` and `Ui.NumberField` return `UiInputField`. `Field.text` holds live edits and `Number` holds the last committed number. Numeric input accepts a decimal point and scientific notation within inclusive bounds. Cancellation, invalid syntax, nonfinite values and out-of-range edits restore the committed value. `OnEndEdit` fires on valid submissions. Calling `SetText` or `SetNumber` leaves the callback silent.
- Enter submits the edit and Esc cancels it. Both release that field’s selection. Closing the window releases only its own input field. Switching to another mod’s field or a vanilla field keeps the new selection during cleanup.
- Use `Ui.InputField(parent, left, top, width, nameOption, onChanged)` with an `OptionEntry<string>` from `mod.OptionsSection("Preview").BindString("name", "")`. The field is 30 px tall. To preserve the previous default window field width, pass `width: 210`. For a row centered at `y`, pass `top: y - 15`. A window tracks the field for automatic sizing. Set `input.Root.gameObject.name` and `input.Field.textComponent.fontSize` to customize it. Use `input.Field.onValueChanged` for live edits, `input.OnEndEdit` for accepted submissions and `onChanged` for option changes, including external writes. Cancellation leaves the option untouched.
- `Ui.ScrollView` returns a clipped `UiScrollView` with an auto-hiding scrollbar. Add children to `Content` and pass the measured total height to `SetContentHeight` after layout. Heights must be finite and nonnegative. Short content fills the viewport. Shrinking the content keeps the current offset within the new range. `ScrollToTop()` stops inertia and returns to the top.
- `UiDialogs.Confirm(title, message, onConfirm, onCancel)` uses the shared dialog. Closing or replacing a request cancels it once. Confirming skips cancellation. `UiTips.Popup(message)` displays a vanilla notification in the current language. Use localization keys to refresh signal tips, placeholders, open dialogs and paged content when the language changes. Edits and callbacks survive the refresh.

See the [scenario](Examples/StandardControls.md) and [example code](Examples/StandardControlsExample.cs).

## Capability: Declarative Grid Layout

Each child needs `.At(row, col)` with zero-based indices. `.Span(rowSpan, colSpan)` defaults to one cell. `.Margin(...)` and `.Padding(...)` take one value, a horizontal and vertical pair, or four values in left, top, right, bottom order. Repeated settings use the last value. `.Name(...)` sets the node name. `.OnBuilt(...)` adds a handler each time. Grids pass their container before building children. Control nodes pass the typed control after creation.

```csharp
var root = GridDsl.Grid(
    rows: [GridDsl.Px(72f), GridDsl.Fr(1f)],
    cols: [GridDsl.Fr(1f)],
    rowGap: 16f,
    children:
    [
        GridDsl.TextNode("Title", fontSize: 20).At(0, 0),
        GridDsl.ContentCard().At(1, 0).Span(1, 1).Margin(4f).Padding(8f).Name("body")
    ]);
```

Use `window.Content` for controls and grids in a regular window. It reserves 48 pixels for the title and 24 pixels on the left, right and bottom. `GridDsl.BuildLayout(window, parent, root)` uses that area when given the window itself. A nested parent keeps its own dimensions. `Ui.ColumnButton` divides the actual parent width.

For forms use `GridDsl.CheckBoxNode(option, label)`, `SliderNode(option, values)`, `LabeledSliderNode(option, label, mapper)` or `LabeledComboBoxNode(option, label, items)`. `InputFieldNode(option)` writes back a string on submission. Use `OnBuilt` to subscribe to `OnEndEdit` on `NumberFieldNode(value, min, max)`. Allow at least 30 pixels for the fixed-height input fields. Buttons and dropdowns use the assigned cell height.

Use `GridDsl.Px` and `GridDsl.Fr` to size tracks. Track values and insets must be finite and nonnegative. Invalid gaps become zero. Missing positions, out-of-bounds cells and nonpositive or overflowing spans are rejected before indexing. Use `TextNode` or `ButtonNode` for single cells. For other controls, pass a builder such as `GridDsl.Node((_, row) => Ui.CheckBox(row, 0, 20, enabled)).At(0, 0)`. See the [window example](Examples/WindowScaffoldExample.cs).

## Cloning a vanilla button

The template must have both `UIButton` and `UnityEngine.UI.Button` components.

```csharp
var button = template.Clone(parent, "example.copy", "example.title", Copy, "example.tooltip");
button.SetText("example.copy.label");
```

`Clone` removes copied click listeners, event receivers, data and localizers while preserving the template. The two keys set the tooltip title and body. The label keeps its original text. `SetText(textKey)` translates the label, updates an existing `Localizer` and falls back to the original text. The clone has no localizer, so the caller refreshes the label, positions the button and destroys it with the panel.

`button.BindTooltip(refresh, richTitle: true)` refreshes only that button on binding and pointer entry. Update `tips.tipTitle` and `tips.tipText` in the callback. Rebinding replaces the callback only after a successful initial refresh. Rich titles take effect before measurement. Reusing a tooltip for a plain title restores the previous setting. The binding lives as long as the button.


## Paged lists and card browsers

Lists and browsers include localized page controls. Read `list.PageIndex` and `list.PageCount` or use `browser.List`. Configure the page label with `PageFormat` as shown in the [paging guide](Paging/README-EN.md).

The optional final `configure` callback sets `ObjectName`, `PageSize` and `EmptyText`. Card browsers also accept `ListWidth`, `HeaderHeight` and `FooterHeight`. Both fixed areas default to zero height.

- `Ui.PagedList<T>(parent, left, top, width, height, keySelector, bind, configure)`: creates a fixed number of slots and renders only the current page. `bind(index, item, slot)` writes an item into a `UiPagedSlot` (`Title`, `Subtitle`, `Status`, `Icon`, `Progress`). `Refresh(items)` renders the snapshot. Read `SelectedKey`, `SelectedIndex` and `IsEmpty` after refresh.
- `Ui.CardBrowser<T>(parent, left, top, width, height, keySelector, bindList, bindDetail, configure)`: paged list on the left plus scrolling detail on the right; `bindDetail(item, detail)` writes `detail.Title` and `detail.Body`, and the detail remeasures and scrolls back to top when the selected key changes.

Runtime behavior:

- Stable-key selection: selection records the key returned by `keySelector`. After a refresh the selection follows its item through reordering; when the key disappears or goes out of range the selection returns to the first item on the first page; an empty list clears the selection and shows the empty state.
- Widget callbacks and validation: automatic selection changes during `UiPagedList<T>.Refresh` (empty-to-non-empty, removed selection, becoming empty) and cross-page `Select` / `SelectIndex` / `SelectSlot` all raise `SelectionChanged` after rendering; created lists require finite positive `width` and `height`, `RefreshInterval` rejects NaN and Infinity, and a zero or negative interval only stops automatic pulling without affecting manual refresh.
- When the list shrinks, the control clamps the page to the last available one and hides surplus slots.
- Slot reuse: slot nodes are built once and page turns only rebind visible slots; a hidden slot rebinds by full index when it reappears.
- Optional incremental refresh: setting `Source` and `RefreshInterval` (seconds) makes the control pull snapshots on that interval; with `VersionSelector` provided, slots and detail whose key and version are unchanged skip binding. Without a version selector every refresh rebinds conservatively, while text writes still deduplicate by string comparison.
- Only the frontmost hit receives wheel input. Overlays must accept raycasts. Nested `ScrollRect` controls scroll first. Wheel paging pauses during text entry. Disable it with `WheelPaging` on lists.
- Detail scroll-to-top: `UiCardBrowser<T>` calls `ScrollToTop` when the selected key changes; a version update of the same selection only remeasures height and keeps the reading position.
- Card browser boundary: `Ui.CardBrowser<T>` requires finite `left`, `top`, `width`, `height`, and `listWidth`, positive sizes, and `listWidth + 16 < width`; the detail card starts at `listWidth + 16` with width `width - listWidth - 16`. `Invalidate` or replacing `VersionSelector` forces detail rebinding while keeping the scroll position for the same selected key; a same-key version update also only remeasures height. When `bindDetail` throws, this detail commit is not recorded and the next refresh retries at the same version; reentrant selection changes inside `bindDetail` win, and the outer bind does not overwrite the newer state or scroll to top twice. Changing `EmptyText` while empty immediately remeasures the empty body height. Built-in detail binding is driven by the list's post-render `AfterRender` hook and is verified separately from the external `SelectionChanged` callback.
- Hot path: per-frame checks read `Time.unscaledTime`, `Input.mouseScrollDelta`, and booleans without string concatenation, LINQ, or new collections; page labels, button state, text content, and borders are written only when values change.

Subscribe with `browser.SelectionChanged += key => ...`. See [the card browser example](Examples/PagedCardBrowser.md).

## What This Block Does Not Own

- It does not register concrete pages.
- It does not decide which game entry point opens a page.
- It does not own item, recipe, icon, or picker content.
- It does not save business window state.
- It does not handle a mod's own unlock conditions, categories, tasks, markets, or other business navigation.
- It does not replace capabilities that already have clear ownership, such as `Tabs`, `PickerSurfaces`, and `ErrorWindow`.
