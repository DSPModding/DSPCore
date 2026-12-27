# DSPCore Layout Editor

**Game import** — Use “模组内容 JSON” to export all changes and original file declarations as `content.json`. Put it in your mod’s asset directory and call `mod.ImportContentFile("content.json")` once after binding. For embedded JSON use `mod.ImportEmbeddedContent(name, assembly)`. JSON uses numeric IDs directly. If you prefer names in C#, copy one [Vanilla template](../../Templates/Vanilla/) into your mod project. Other export modes remain independent. [Schema and example](../../DSPCore/Authoring/Content/DataPhases/README-EN.md).

[简体中文](README.md) | **English**

**DSPCore Layout Editor** is a standalone, zero-install visual layout and tech-tree editor for Dyson Sphere Program mod authors. It requires no Node.js, no build step, and no local web server—simply double-click `index.html` in Chrome or Edge (`file://` works out of the box).

---

## Editor language and content errors

Select **English** to open English navigation, toolbars and export controls in a new tab. Your original edits stay in the previous tab. Some dynamic messages remain in Chinese. **载入快照 JSON** opens a snapshot or content file, **导出代码 / JSON** opens Export, and **模组内容 JSON** selects importable content. The UI designer's **翻译预览** changes the panel preview using translations from the snapshot. It leaves the editor controls and JSON keys unchanged.

When export fails, the preview shows the offending field and disables copying and downloading. Close the dialog, correct the value and reopen it. For a field the inspector cannot edit, repair the source JSON and reload it. An invalid declaration raises `InvalidDataException` during import. Check the reported row ID, key and field. Missing referenced tabs or rejected declarations during Data prevent this file's layout updates.

| Field | What to check |
| --- | --- |
| `tabs`, `gridIndex` | Slots 1 and 2 are vanilla. Declare other slots locally with a title, or reference another mod with e.g. `{"slot":7,"id":"other:line"}` without a title. `7103` means row 1, column 3 on file slot 7. |
| Item `type`, `buildIndex` | Use an integer from the game's `EItemType`, e.g. 5 for Logistics. A building with `prefabPath` defaults to Production. Build indices range from 0 to 1599. |
| `iconPath`, `iconTag` | Only a hidden ordinary item (`gridIndex = 0`) may omit both. A hidden building still needs both. Tags use 1–6 ASCII letters or digits. Omit a recipe tag to inherit the first product's tag. |
| Recipe `type` | Use native `ERecipeType` integers 1–8 or 15 (4 for Assemble, 8 for Fractionate), or a registered `recipeType` key alone. `assemblerRecipeTypes` accepts names such as `Assemble` and registered keys. Supply either positive seconds or 1–21474 ticks in `timeSpend`. |
| Tech `page`, `hashNeeded`, `itemPoints` | Page 0 means technology and 1 means upgrade. New techs need positive total hashes and one positive integer per research item in points per hash. 3600 hashes at 10 points per hash cost 10 items. The editor requires safe JavaScript integers and a signed 64-bit total per item. |

## Features

1. **Recipe Grid Editor (`RecipeProto.GridIndex`)**:
   - Displays vanilla tabs (`1 Items`, `2 Buildings`), all custom tabs from your snapshot, and `+ New Custom Tab` (`mod.RegisterTab(...)`).
   - Switches cleanly between `14×8` standard and `17×8` expanded grid layouts.
   - Drag cells to swap positions (hold `Alt` while dropping to stack), drag back to the left sidebar to unplace (`GridIndex = 0`), or drop onto any tab button to move across tabs.
   - Highlights `GridIndex` collisions with red warning borders and `×N` badges, with one-click conflict cycling and auto-relocation in the right inspector.
2. **Item Grid Editor (`ItemProto.GridIndex`)**:
   - Same visual grid UX for items, including `BuildIndex` badges and inline editing, collision highlighting, mod/unplaced/buildable filters, and clickable jumps to producing recipes.
3. **Interactive Tech Tree Canvas**:
   - Switches between **Technology (`page = 0`)** and **Upgrades (`page = 1`)**.
   - Smooth pan & zoom canvas using authentic DSP coordinates (`X` right, `Y` up) with configurable snap-to-grid steps (`1.0 / 0.5 / 2.0 / Off`).
   - Supports single drag, `Ctrl/Shift + Click` multi-select, `Shift + Drag` box marquee selection, and full `Ctrl+Z` / `Ctrl+Y` Undo/Redo.
   - **Visual Prerequisite Wiring**: drag from a node's right output port to another node to add an explicit `PreTechs` edge (solid cyan); toggle wiring mode or hold `Shift` while wiring to add an implicit `PreTechsImplicit` edge (dashed amber). Click any edge and press `Delete` to remove it.
   - Uncheck **显示隐式连线** (Show implicit links) to hide dashed lines. Implicit prerequisites remain editable in the inspector and are still validated and exported.
   - **Live Graph Validator Bar**: detects **circular dependencies**, **same-page coordinate overlaps**, **missing prerequisite IDs**, and **modified vanilla techs** in real time; click any issue to jump straight to the node.
4. **Signal Icons Preview**:
   - Displays a read-only preview of loaded `signals` entries and reserves the workspace for Stage 4 signal grid editing.
5. **Code & JSON Export**:
   - **DSPCore C# Code**: ready-to-paste `mod.RegisterTab(...)` and `mod.ModifyProtos(...)` / `mod.FinalizeProtos(...)` snippets using `tab.GridIndex(row, index)`, `Position`, `PreTechs`, `SetPreTechsImplicit`, `SetHidden`, and `SetPage`.
   - **Incremental JSON Patch (`layout-overrides.json`)**: minimal diff JSON ideal for data-driven overhaul mods.
   - **Full Revised Tables JSON**: exports complete updated `tabs`, `items`, `recipes`, and `techs` filtered by modified entries, all entries, or a specific `sourceModGuid`.

---

## Quick Start

### 1. Export a Snapshot from DSPCore (or use the built-in Demo)

In **Settings → Mod Settings → DSPCore**, click **Export layout snapshot**. DSPCore writes the files immediately and opens the current profile’s `BepInEx/config/DSPCore/` folder. Repeated exports overwrite files of the same name.

To export automatically on startup, set `ExportLayoutSnapshot = true` under `[Developer]` in `BepInEx/config/org.dspmodding.dspcore.cfg`. This defaults to `false` and does not affect manual exports.

Exported files:
   - `dspcore-layout-snapshot.json` (required)
   - `layout-iconset.png` (optional real sprite atlas; without it, the editor renders crisp ID/name badges)

> **Atlas Y-Axis Note**: Unity `Texture2D` images default to a bottom-left origin (`originBottomLeft: true`). If icons appear vertically inverted for a custom atlas, click **`Y翻转: 开/关`** in the top bar to flip immediately.

### 2. Open & Load

1. [Open the online editor](https://dspmodding.github.io/DSPCore/) or double-click `BepInEx/plugins/DSPCore/LayoutEditor/index.html` to work offline.
2. Click **`载入快照 JSON`** / **`载入图集 PNG`**, or **drag and drop both files directly onto the browser window**.
3. You can also toggle **`演示冲突`** in the top bar to inspect sample grid collisions, tech cycles, overlaps, and broken prerequisites on the built-in demo dataset.

### 3. Edit & Export

1. Arrange recipes, items, and tech-tree nodes visually.
2. Click **`导出代码 / JSON`** in the top-right corner (the badge tracks your live dirty change count).
3. Copy or download:
   - **C# Mods**: add `LayoutOverrides.cs` to the project and call `LayoutOverrides.ApplyLayoutOverrides(mod);` from the plugin’s `Awake()`.
   - **Data-Driven Mods**: download `layout-overrides.json` or `layout-revised-tables.json` and merge into your mod data files.

---

## Shortcuts & Interactions

| Scope | Input / Shortcut | Action |
| --- | --- | --- |
| Global | `Ctrl + Z` / `Ctrl + Y` (or `Ctrl + Shift + Z`) | Undo / Redo |
| Global | `Esc` | Close active modal |
| Global | Drop `.json` / `.png` onto window | Load snapshot and/or icon atlas |
| Recipe / Item Grids | Drag cell onto occupied cell | Swap both entries' `GridIndex` |
| Recipe / Item Grids | `Alt` + Drop onto cell | Stack onto cell without swapping |
| Recipe / Item Grids | Drag cell/item onto a tab button | Move entry to that tab and switch to it |
| Recipe / Item Grids | Drag cell back to left sidebar | Unplace entry (`GridIndex = 0`) |
| Tech Tree Canvas | Drag background / Middle-drag / `Space + Drag` | Pan canvas |
| Tech Tree Canvas | Mouse Wheel | Zoom centered on cursor |
| Tech Tree Canvas | `Shift + Drag` on empty space | Box-select multiple tech nodes |
| Tech Tree Canvas | Drag right port → another node | Wire prerequisite (hold `Shift` for implicit) |
| Tech Tree Canvas | Select wire + `Delete` / `Backspace` | Delete selected prerequisite link |

## Projects and tech focus

Open 工程管理 to select one or more local project folders or public GitHub repositories (optional branch). Confirm each plugin GUID, then rescan or remove projects as needed. Local files stay in the browser. GitHub requires a connection. Reselect folders to rescan where directory handles are unavailable.

DSPCore registrations take priority. Unregistered items, recipes and technologies with known vanilla template IDs export as `vanilla`. Other unconfirmed entries export as `unknown`. Load a snapshot from the same game version with only DSPCore installed as the vanilla reference. The editor compares IDs within each proto type, including legacy snapshots marked vanilla. Simple C# registrations, literal constants and `items_mod.json` provide creation hints. `items_vanilla.json` records edits; mixed tables like `recipes.json` and `techs.json` require a vanilla reference. Check source locations for dynamic IDs or conflicts. Runtime writers cover audited fields and phases only. Click an owner to correct it, or clear the value to restore inference. Projects last for this page session; loading a snapshot clears manual corrections. Export all revised tables to retain resolved owners separately from layout undo.

Filter techs by owner. Selection highlights direct neighbors by default. Choose 聚焦完整依赖链 to follow visible upstream and downstream links separately, click the background to clear selection or choose 全部显示 to disable fading. Jumping to a filtered tech clears the owner filter.

## UI designer

1. Open the target window and any lazy pages before exporting. Drop `dspcore-ui-snapshot.json` into the online or offline editor. Alternatively, create a window with a plugin GUID and panel ID.
2. Select a control in the tree, drag to move, or resize from its lower right corner. Coordinates start at the parent's top left. Ctrl/Shift selects multiple controls for moving, left alignment or vertical spacing. Adjust parent spacing and cells for layout-driven children.
3. Select a text child to edit its caption, translation key, size and alignment. Add or clone labels, buttons, inputs and panels. Hide existing controls or delete new ones. Each window has its own undo history.
4. Export the selected window as `ui-layout.json` or `ApplyUiLayout.cs`. Add the C# file to your mod project and call `var controls = UiLayoutOverrides.ApplyUiLayout(window);` after creating the window to bind events by control ID. For development, set `PreviewUiLayout = true` under `[Developer]` before startup. Put the JSON in `BepInEx/config/DSPCore/`, create the matching window, then use Settings → Mod Settings → DSPCore → Reload UI preview. Exactly one live owner and window ID must match. See the [UI framework](../../DSPCore/Authoring/Interface/UI/README-EN.md) for integration.

Review snapshots before sharing. Standard input values are excluded but ordinary text may contain live data. Browser previews use up to 128 thumbnails and registered translations for design keys. Fonts, materials, dynamic content and automatic layout may differ in game. Each imported design supports one panel up to 8 MiB, 4096 nodes and 64 child levels.
