# Item Registration

Use Items to register item protos, customize cargo colors and supply dynamic tooltip properties.

Use `item.SetCargoColors(face, side)` to set cargo face and side colors. The method returns the same item and works before ID allocation. Atlas creation uses the final ID and the last colors assigned to the item.

Call `item.AsStorageFighter()` during a data phase to allow the item in fighter slots. You may call it repeatedly or before ID allocation. DSPCore sets `StorageComponent.itemIsFighter` only for the object that reaches the item database. Your mod supplies flight and combat behavior. If storage initialized early, DSPCore refreshes registered items’ stack sizes and fuel, ammo, bomb and fighter flags after proto loading.

## What This Block Gives You

- Configure the grid and icon on an existing `ItemProto` before calling `data.RegisterItem`.
- Common vanilla fields have semantic entries: `SetIconTag(...)`, `UnlockAlways()`, `UnlockByEnemyDrop()`, `UnlockLike(...)`, `UnlockByRecipe()`, `SetPreTechOverride(...)`, and `SetProductive(...)`.
- Mount PNGs, embedded assets or AssetBundles through `mod.Resources` and assign the mounted path to `IconPath`. See [Resources](../../Foundation/Resources/README-EN.md).

## Capability: Object-Centric Registration

Use the bound `mod` and a registered or vanilla `tab`. Supply a new building item with a name key, type, positive stack size and valid model. Place `icons/example-machine.png` under the resource root. For new content without a prepared object use [CreateItem or CloneBuilding](../Builders/README-EN.md).

```csharp
mod.Resources.FromDirectory(".").Mount("icons", "Assets/ExampleItems/");
mod.CreateProtos(data =>
{
    itemProto.IconPath = "Assets/ExampleItems/example-machine";
    itemProto.SetIconTag("exmach")
        .UnlockAlways()
        .SetProductive()
        .SetGridIndex(tab, row: 1, index: 5);
    data.RegisterItem("machine", itemProto);
    mod.RegisterBuildBarItem(4, itemProto);
});
```

Use 1–6 ASCII letters or digits for `SetIconTag`. Tags match case-insensitively. The grid cell and the build bar slot are independent. Register new items in `mod.CreateProtos`. In `ModifyProtos` or `FinalizeProtos`, look up existing items and edit them in place.

`SetIconTag(...)` writes the newer DSP `ItemProto.IconTag` field. `UnlockAlways()` and related unlock helpers write the vanilla `UnlockKey`: `-1` means always unlocked, `-2` means enemy-drop unlock, and a positive value follows another item; `SetUnlockKey(...)` remains available when the raw value is needed. `SetGridIndex(...)` writes the native `ItemProto.GridIndex`; rows must be in 1..9 and cell indexes in 1..99, and out-of-range values throw `ArgumentOutOfRangeException` instead of carrying into an adjacent row or category. `tab.GridIndex(row, index)` uses the same validation. `RegisterItem(...)` sends the current item to DSPCore's ProtoPipeline.

## Custom item property display

`mod.SetPropertyDisplay(item, descField, name, value)` binds the `ItemProto` object and reads its current `item.ID` when the tooltip is resolved, so it can be called before ID assignment and follows the ID after stable allocation or load remapping; `mod.SetPropertyDisplay(itemId, descField, name, value)` registers only against the numeric runtime item ID passed at call time, for callers that only have an ID. Both require property keys of at least 80 and leave vanilla 0..73 unchanged. Supply at least one callback. Omitting `name` or `value` retains the existing provider or the vanilla result if none is registered. After `ItemProto.GetPropName` and `ItemProto.GetPropValue` run, DSPCore replaces the result only when the item object or item ID and property key are registered; other items and vanilla property keys keep the vanilla output.

When another mod already owns the same item and property key, the first registration stays and records an `item.propertyDisplay.conflict` diagnostic; the numeric-ID entry returns `false`, while the object entry records the same diagnostic and keeps the first owner. An object entry and an ID entry that currently point at the same item and key count as the same slot. The same mod re-registering replaces its own providers. A throwing provider is reported and falls back to the vanilla display. Neither patch installs until a mod registers something.

## Stable and fixed IDs

Use `data.RegisterItem("key", proto)` to allocate a stable ID or `data.RegisterItem(proto)` to keep the prepared ID. Both return the original object.

## What This Block Does Not Own

- It does not create `ItemProto` automatically; authors still prepare item fields according to DSP semantics.
- It does not own recipes, techs, or unlock chains; those belong to Recipes, Techs, or the owning mod.
- Use `mod.RegisterBuildBarItem(category, item)` to group buildings by mod during loading.

## Examples

- `Examples/ItemAuthoringChain.md`
- `Examples/ItemAuthoringChainExample.cs`
- `Examples/ItemPropertyDisplay.md`
- `Examples/ItemPropertyDisplayExample.cs`
