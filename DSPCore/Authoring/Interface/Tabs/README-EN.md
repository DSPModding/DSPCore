# Tab Slots

The Tabs block lets a mod declare custom pages and receive a `TabSlot` that can be used when assigning item or recipe `GridIndex` values. DSPCore projects those pages to currently supported vanilla UI surfaces.

## What This Block Gives You

- You do not need to allocate custom tab values yourself or coordinate page-number conflicts across mods.
- You do not need to clone vanilla category buttons, calculate button positions, or hook each window creation flow yourself.
- Multiple mods can send tab declarations to one registry; tab identity is the pair of `OwnerModGuid` and `Id`, so different mods using the same `Id` receive separate slots, while a repeated declaration from the same mod and `Id` replaces the descriptor and keeps its `TabSlot`.
- Supply a title translation key and optionally a mounted path, a vanilla icon path or a PNG relative to your resource root.
- DSPCore routes tab clicks back through the vanilla `OnTypeButtonClick` flow so button state and vanilla category behavior stay aligned.

## Capability: Declare Custom Pages

```csharp
TabSlot machinesTab = mod.RegisterTab(
    id: "example-machines",
    titleKey: "ExampleMachines",
    iconPath: "Assets/Example/machines");
```

Use a stable local `id` without a colon. The bound `mod` supplies the owner. Keep the returned `TabSlot` and read `machinesTab.Value` for the game category number. To find another mod’s page, use `TabSlot.TryGet("other.mod:machines", out var tab)`. This matches only the specified owner. A short ID must be globally unique.

`Value` is a runtime number. Save a stable page identity and the row and column, then resolve the slot again on load. Another mod may register a page after yours. For optional integration, check the qualified key in `ModifyProtos` before moving an existing item. The item owner and tab owner can differ.

```csharp
mod.ModifyProtos(data =>
{
    if (TabSlot.TryGet("other.mod:machines", out var page))
        data.GetItem(2303).SetGridIndex(page, 1, 5);
});
```

## Reuse a technology icon

To reuse a vanilla tech icon, read its `IconPath` during `mod.CreateProtos`. This example uses the `en-US` Vanilla template. It copies the path at registration time.

```csharp
mod.CreateProtos(data =>
{
    mod.RegisterTab("FE.Tab", "Fractionation", data.GetTech(Vanilla.Tech.DeuteriumFractionation).IconPath);
});
```

Omit the third argument for a title without a custom icon. Local files resolve relative to the mod resource root. The title always comes second and the icon third. A blank `id`, an `id` containing a colon, a null title or a null icon argument throws an argument exception.

## Capability: Put Items Or Recipe Proto Objects Into Page Cells

`GridIndex` is the native game cell field on `ItemProto` and `RecipeProto`. When creating an item or recipe, generate the `GridIndex` from a `TabSlot`, row, and cell index:

```csharp
itemProto.GridIndex = machinesTab.GridIndex(row: 1, index: 5);
recipeProto.GridIndex = machinesTab.GridIndex(row: 1, index: 5);
```

Vanilla pages are 1 and 2. All pages use rows 1–9 and columns 1–99.

```csharp
itemProto.GridIndex = TabSlot.Vanilla(1).GridIndex(row: 2, index: 3);
```

## What DSPCore Does After The Call

- Registration stores descriptors by `OwnerModGuid` + `Id`; a later declaration from the same mod and `Id` replaces the earlier descriptor while keeping its `TabSlot`, and different mods may reuse the same `Id` with separate slots. Invalid descriptors (null, blank `Id`, or blank owner GUID) throw an argument exception at the registry entry without changing the existing snapshot.
- A new `OwnerModGuid` + `Id` receives the next DSPCore custom `TabSlot`. A short `TabSlot.TryGet` id succeeds only when unique; keep the returned slot for your own tab and use `ownerModGuid:id` for another mod’s matching tab.
- Buttons follow first registration order. Updates preserve the original position. Tabs adopted from legacy libraries retain their original slots.
- When `UIItemPicker`, `UIRecipePicker`, `UIReplicatorWindow`, `UISignalPicker`, or `UISignalTagPicker` is created, DSPCore clones the vanilla type button and creates one extra button for each declaration.
- The tab registry exposes a version; already created pickers refresh their buttons, titles, and icons on the next frame after a late tab registration or replacement, without reopening the window.
- The button translates `titleKey` and displays the resolved icon when available.
- When a custom tab is clicked, DSPCore calls the window's vanilla `OnTypeButtonClick` and refreshes button interactability when selection changes.

## What This Block Does Not Own

- It does not register items or recipes directly. Items and recipes still go through `mod.CreateProtos(...)` and use their own `GridIndex` to point at a cell inside a page.
- It does not support every DSP UI surface. Current coverage is vanilla item picker, recipe picker, replicator window, signal picker, and tag-icon picker.
- Blueprint icons, description icons, smart-input icons, and other vanilla surfaces that reuse signal/tag pickers benefit from this. DSPCore does not skip tab-button injection based on GenesisBook, OrbitalRing, FE, or similar plugin GUIDs. Truly rebuilt third-party picker surfaces that do not reuse vanilla pickers need dedicated adapters.
- It does not create icons or localization; use Icons and Resources for those.

## Examples

- `Examples/TabRegistration.md`
- `Examples/TabRegistrationExample.cs`

## Loot filter

`UILootFilter` uses `-slot.Value` for custom pick pages. Selecting a page, selecting all and clearing all use the same `GridIndex` page. Drop-only mode hides the extra buttons.
