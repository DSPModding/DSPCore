# Tab Slots

The Tabs block lets a mod declare custom pages and receive a `TabSlot` that can be used when assigning item or recipe `GridIndex` values. DSPCore projects those pages to currently supported vanilla UI surfaces.

## What This Block Gives You

- You do not need to allocate custom tab values yourself or coordinate page-number conflicts across mods.
- You do not need to clone vanilla category buttons, calculate button positions, or hook each window creation flow yourself.
- Multiple mods can send tab declarations to one registry; tab identity is the pair of `OwnerModGuid` and `Id`, so different mods using the same `Id` receive separate slots, while a repeated declaration from the same mod and `Id` replaces the descriptor and keeps its `TabSlot`.
- Tab icons can reference Icons by icon id, and tab titles can use DSP localization keys.
- DSPCore routes tab clicks back through the vanilla `OnTypeButtonClick` flow so button state and vanilla category behavior stay aligned.

## Capability: Declare Custom Pages

```csharp
TabSlot machinesTab = mod.RegisterTab(
    id: "example-machines",
    titleKey: "ExampleMachines",
    iconIdOrAssetPath: "Assets/Example/machines",
    order: 100);
```

Keep `Id` stable. `mod` supplies `OwnerModGuid`. `Title` is normally a localization key. Use a mounted virtual path for the icon. `Order` expresses button display ordering. The returned `TabSlot` is a page slot, not an item or recipe `GridIndex`.

`TabSlot.TryGet(id, out var slot)` resolves a unique short ID or another mod’s qualified ID.

## Capability: Register A Tab Through ModContext

To reuse a vanilla tech icon, read its `IconPath` during `mod.Data`. This example uses the `en-US` Vanilla template. It copies the path at registration time. If the tech is missing, the tab still registers without a custom icon.

```csharp
mod.Data(data =>
{
    var tech = data.GetTech(Vanilla.Tech.DeuteriumFractionation);
    mod.RegisterTab("FE.Tab", "Fractionation", tech?.IconPath ?? "");
});
```

The optional third argument also accepts a registered icon ID, a mounted path or a local PNG. DSPCore checks mounts first, then requests a Unity `Sprite` or `Texture2D` using the original path. Local files resolve relative to the mod resource root. DSPCore corrects swapped title and icon arguments when it recognizes the icon reference. A blank `id`, null title or null icon argument throws an argument exception.

## Capability: Put Items Or Recipe Proto Objects Into Page Cells

`GridIndex` is the native game cell field on `ItemProto` and `RecipeProto`. When creating an item or recipe, generate the `GridIndex` from a `TabSlot`, row, and cell index:

```csharp
itemProto.GridIndex = TabSlot.GridIndex(machinesTab, row: 1, index: 5);
recipeProto.GridIndex = TabSlot.GridIndex(machinesTab, row: 1, index: 5);
```

If you do not register a new page, you can still generate a `GridIndex` from one of the game's vanilla tab category values:

```csharp
itemProto.GridIndex = TabSlot.GridIndex(tab: 1, row: 2, index: 3);
```

## What DSPCore Does After The Call

- Registration stores descriptors by `OwnerModGuid` + `Id`; a later declaration from the same mod and `Id` replaces the earlier descriptor while keeping its `TabSlot`, and different mods may reuse the same `Id` with separate slots. Invalid descriptors (null, blank `Id`, or blank owner GUID) throw an argument exception at the registry entry without changing the existing snapshot.
- A new `OwnerModGuid` + `Id` receives the next DSPCore custom `TabSlot`. A short `TabSlot.TryGet` id succeeds only when unique; keep the returned slot for your own tab and use `ownerModGuid:id` for another mod’s matching tab.
- When creating buttons, DSPCore orders tabs by `Order`, `Id`, and owner mod GUID; display order does not change the assigned `TabSlot` value.
- When `UIItemPicker`, `UIRecipePicker`, `UIReplicatorWindow`, `UISignalPicker`, or `UISignalTagPicker` is created, DSPCore clones the vanilla type button and creates one extra button for each declaration.
- The tab registry exposes a version; already created pickers refresh their buttons, titles, and icons on the next frame after a late tab registration or replacement, without reopening the window.
- The button title uses `.Translate()`. If `IconId` resolves through Icons, DSPCore applies the resolved sprite to the button image.
- When a custom tab is clicked, DSPCore calls the window's vanilla `OnTypeButtonClick` and refreshes button interactability when selection changes.

## What This Block Does Not Own

- It does not register items or recipes directly. Items and recipes still go through `mod.Data(...)` and use their own `GridIndex` to point at a cell inside a page.
- It does not support every DSP UI surface. Current coverage is vanilla item picker, recipe picker, replicator window, signal picker, and tag-icon picker.
- Blueprint icons, description icons, smart-input icons, and other vanilla surfaces that reuse signal/tag pickers benefit from this. DSPCore does not skip tab-button injection based on GenesisBook, OrbitalRing, FE, or similar plugin GUIDs. Truly rebuilt third-party picker surfaces that do not reuse vanilla pickers need dedicated adapters.
- It does not create icons or localization; use Icons and Resources for those.

## Examples

- `Examples/TabRegistration.md`
- `Examples/TabRegistrationExample.cs`

## Loot filter

`UILootFilter` uses `-slot.Value` for custom pick pages. Selecting a page, selecting all and clearing all use the same `GridIndex` page. Drop-only mode hides the extra buttons.
