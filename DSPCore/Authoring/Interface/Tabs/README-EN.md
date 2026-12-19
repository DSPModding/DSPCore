# Tab Slots

The Tabs block lets a mod declare custom pages and receive a `TabSlot` that can be used when assigning item or recipe `GridIndex` values. DSPCore projects those pages to currently supported vanilla UI surfaces.

## What This Block Gives You

- You do not need to allocate custom tab values yourself or coordinate page-number conflicts across mods.
- You do not need to clone vanilla category buttons, calculate button positions, or hook each window creation flow yourself.
- Multiple mods can send tab declarations to one `TabRegistry`; tab identity is the pair of `OwnerModGuid` and `Id`, so different mods using the same `Id` receive separate slots, while a repeated declaration from the same mod and `Id` replaces the descriptor and keeps its `TabSlot`.
- Tab icons can reference Icons by icon id, and tab titles can use DSP localization keys.
- DSPCore routes tab clicks back through the vanilla `OnTypeButtonClick` flow so button state and vanilla category behavior stay aligned.

## Capability: Declare Custom Pages

```csharp
TabSlot machinesTab = Tabs.AddTab(
    id: "example-machines",
    ownerModGuid: "com.example.my-mod",
    title: "ExampleMachines",
    iconId: "example-machines-icon",
    order: 100);
```

Keep `Id` stable. `OwnerModGuid` identifies ownership. `Title` is normally a localization key. `IconId` points to an icon registered in Icons. `Order` expresses button display ordering. The returned `TabSlot` is a page slot, not an item or recipe `GridIndex`.

`CoreTabDescriptor` can still be passed directly to `Tabs.AddTab(...)` for batch construction, configuration-driven registration, or advanced flows that need to keep descriptor objects.

## Capability: Register A Tab Through ModContext

`ModContext.AddTab(id, titleKey, iconIdOrAssetPath, order)` uses the context `Guid` as the tab owner. The third argument may be a registered icon id, a virtual asset path such as `Assets/...`, or a local image file path; swapped title and icon arguments are corrected when one side is an icon reference. Virtual asset paths register an icon with `VirtualPath` directly and are not resolved as local PNG files; only local image paths use the resource pack file-icon entry. A blank `id`, null title, or null icon argument throws an argument exception instead of causing a runtime null reference.

```csharp
mod.AddTab("example-machines", "ExampleMachines", "Assets/Icons/example-machines.png", order: 100);
```

## Capability: Put Items Or Recipe Proto Objects Into Page Cells

`GridIndex` is the native game cell field on `ItemProto` and `RecipeProto`. When creating an item or recipe, generate the `GridIndex` from a `TabSlot`, row, and cell index:

```csharp
itemProto.GridIndex = ProtoRegistration.GetGridIndex(machinesTab, row: 1, index: 5);
recipeProto.GridIndex = ProtoRegistration.GetGridIndex(machinesTab, row: 1, index: 5);
```

If you do not register a new page, you can still generate a `GridIndex` from one of the game's vanilla tab category values:

```csharp
itemProto.GridIndex = ProtoRegistration.GetGridIndex(tab: 1, row: 2, index: 3);
```

## What DSPCore Does After The Call

- Registration stores descriptors by `OwnerModGuid` + `Id`; a later declaration from the same mod and `Id` replaces the earlier descriptor while keeping its `TabSlot`, and different mods may reuse the same `Id` with separate slots. Invalid descriptors (null, blank `Id`, or blank owner GUID) throw an argument exception at the registry entry without changing the existing snapshot.
- A new `OwnerModGuid` + `Id` receives the next DSPCore custom `TabSlot`. A short `TryGetSlot` id succeeds only when unique; when mods share a short id, query it with the `ownerModGuid:id` unique identifier.
- When creating buttons, DSPCore orders tabs by `Order`, `Id`, and owner mod GUID; display order does not change the assigned `TabSlot` value.
- When `UIItemPicker`, `UIRecipePicker`, `UIReplicatorWindow`, `UISignalPicker`, or `UISignalTagPicker` is created, DSPCore clones the vanilla type button and creates one extra button for each declaration.
- The tab registry exposes a version; already created pickers refresh their buttons, titles, and icons on the next frame after a late tab registration or replacement, without reopening the window.
- The button title uses `.Translate()`. If `IconId` resolves through Icons, DSPCore applies the resolved sprite to the button image.
- When a custom tab is clicked, DSPCore calls the window's vanilla `OnTypeButtonClick` and refreshes button interactability when selection changes.

## What This Block Does Not Own

- It does not register items or recipes directly. Items and recipes still go through ProtoRegistration and use their own `GridIndex` to point at a cell inside a page.
- It does not support every DSP UI surface. Current coverage is vanilla item picker, recipe picker, replicator window, signal picker, and tag-icon picker.
- Blueprint icons, description icons, smart-input icons, and other vanilla surfaces that reuse signal/tag pickers benefit from this. DSPCore does not skip tab-button injection based on GenesisBook, OrbitalRing, FE, or similar plugin GUIDs. Truly rebuilt third-party picker surfaces that do not reuse vanilla pickers need dedicated adapters.
- It does not create icons or localization; use Icons and Resources for those.

## Examples

- `Examples/TabRegistration.md`
- `Examples/TabRegistrationExample.cs`

## Loot filter

`UILootFilter` uses `-slot.Value` for custom pick pages. Selecting a page, selecting all and clearing all use the same `GridIndex` page. Drop-only mode hides the extra buttons.
