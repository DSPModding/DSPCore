# UI Common Framework

The UI block provides common Unity UI scaffolding for DSPCore: window lifecycle helpers, tabbed windows, base controls, declarative grid layout, themed cards, and small descriptor objects.

It does not provide concrete business pages. A mod's own pages, navigation, unlock rules, save state, and business buttons remain owned by that mod or by the relevant authoring capability.

## What This Block Gives You

- Shared window creation, initialization, update, close, and destroy flow, so each mod does not need to patch `UIRoot` again.
- Reusable controls such as check boxes, combo boxes, sliders, flat buttons, image buttons, and image button groups.
- `GridDsl`, `LayoutGrid`, `LayoutTrack`, and `LayoutInsets` for fixed-size UI layout without hand-written coordinate math in every page.
- `GridDsl.FormCard(...)`, `ListCard(...)`, `DetailCard(...)`, and `StatusFooter(...)` for common tool-page scaffolds.
- `UiPageLayout` and `UiRoundedSpriteFactory` for consistent rounded cards, headers, footers, scroll cards, and state borders.
- Lightweight descriptor objects such as `UiButtonDescriptor` and `UiNodeFactory` for sharing UI metadata across capabilities.

## Capability: Window Lifecycle

`UiWindow` is the common window base class. It reuses a vanilla window template and provides title, fixed window size, and common control creation helpers.

`UiWindowManager.CreateWindow<T>(name, title)` creates and registers a window. At runtime, DSPCore wires `UiWindowRuntimePatches` into `UIRoot`:

- After `UIRoot._OnOpen`, registered windows are initialized.
- After `UIRoot._OnUpdate`, window updates are forwarded.
- After `UIGame.ShutAllFunctionWindow`, functional windows are closed.
- After `UIRoot._OnDestroy`, windows are freed and destroyed.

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

- `Show(heading, conclusion, items, windowTitle)`: body heading, conclusion, and optional item icon row; an empty `windowTitle` keeps the current window title.
- `ShowSprite(windowTitle, sprite, conclusion)`: window title, a single large sprite centered in the icon row, and an optional conclusion.

Runtime behavior:

- It drives the vanilla window instance directly: after writing icons, item tooltips, body text, and window height it calls the window's own `_Open()`, so the vanilla expand delay and fade-in stay in effect.
- The window title comes from the caller; after the dialog closes, the title returns to the vanilla title captured before opening, so later vanilla tech unlock results keep their original title.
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
- `UiProgressBar` (rounded horizontal progress bar with `GridDsl.ProgressBarNode` and `UiPageLayout.CreateProgressBar`)
- `UiSideSlider`
- `UiSlider`

`UiWindow` and `GridDsl` include direct `OptionEntry<T>` binding overloads (`CheckBoxNode`, `SliderNode`, `LabeledSliderNode`, `LabeledComboBoxNode`, `AddInputField`) with automatic unsubscription on `OnFree`. `UiTextStyle` provides semantic palettes (`UiTextTone`) and non-multiplied vs vanilla 5x HDR material calibration (`UiTextMaterialMode`). `UiPageLayout.CreateScrollableArea` / `GridDsl.ScrollableArea` provide borderless scroll regions with auto-hiding scrollbars, and `UiRoundedSpriteFactory` is public for direct 9-sliced sprite reuse.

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

## Capability: Form, List, And Detail Scaffolds

Common tool pages can use the standard card helpers directly:

```csharp
GridDsl.FormCard("Status", rows, row: 1, col: 0);
GridDsl.ListCard("Items", items, item => SelectItem(item), row: 1, col: 0);
GridDsl.DetailCard(detail, row: 1, col: 1);
GridDsl.StatusFooter("Ready", "Close", Close, row: 2, col: 0);
```

These helpers only generate layout nodes. Form rows use `UiFormRowDescriptor`, list items use `UiListItemDescriptor`, and detail panels use `UiDetailDescriptor`. Selection callbacks and concrete business state remain owned by the caller.

## Capability: Theme Cards

`UiPageLayout` owns common page structure:

- Page headers.
- Content cards.
- Strong cards.
- Footers.
- Scrollable content cards.
- Empty-state hints.
- Selected, hover, and normal card borders.

`UiRoundedSpriteFactory` creates rounded fill and border sprites so pages do not need to generate those textures repeatedly.

## Capability: Descriptors

`UiNodeFactory` can still create lightweight descriptor objects:

```csharp
var button = new UiNodeFactory().Button(
    id: "example.copy",
    title: "Copy",
    tooltip: "Copy error text");
```

Pass this descriptor to `UiNodeFactory.CloneButton(template, parent, button, onClick)` to clone a GameObject with both `Button` and `UIButton`. The clone gets a new click event, tooltip title and body. The caller sets the label, position and visibility and destroys the clone with its panel.

`button.BindTooltip(refresh, richTitle: true)` refreshes only that button on binding and pointer entry. Update `tips.tipTitle` and `tips.tipText` in the callback. Rebinding replaces the callback. Its lifetime follows the button.

## What This Block Does Not Own

- It does not register concrete pages.
- It does not decide which game entry point opens a page.
- It does not own item, recipe, icon, or picker content.
- It does not save business window state.
- It does not handle a mod's own unlock conditions, categories, tasks, markets, or other business navigation.
- It does not replace capabilities that already have clear ownership, such as `Tabs`, `PickerSurfaces`, and `ErrorWindow`.
