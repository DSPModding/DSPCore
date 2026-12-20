# Item Registration

Use Items to register item protos, customize cargo colors and supply dynamic tooltip properties.

Use `item.SetCargoColors(face, side)` to set cargo face and side colors. The method returns the same item and works before ID allocation. Atlas creation uses the final ID and the last colors assigned to the item.

Call `item.AsStorageFighter()` during a data phase to allow the item in fighter slots. You may call it repeatedly or before ID allocation. DSPCore sets `StorageComponent.itemIsFighter` only for the object that reaches the item database. Your mod supplies flight and combat behavior. If storage initialized early, DSPCore refreshes registered items’ stack sizes and fuel, ammo, bomb and fighter flags after proto loading.

## What This Block Gives You

- When you already have an `ItemProto`, configure `GridIndex`, bind an icon, and register it directly on the object instead of jumping through registry-style calls.
- Common vanilla fields have semantic entries: `SetIconTag(...)`, `UnlockAlways()`, `UnlockByEnemyDrop()`, `UnlockLike(...)`, `UnlockByRecipe()`, `SetPreTechOverride(...)`, and `SetProductive(...)`.
- Icon binding can use `ModResourcePack`, reusing owner and resource root metadata; normal paths, embedded PNGs, and AssetBundle icons all have object-centric entries.
- `Items.Register(...)` remains available as the lower-level entry for batch registration or code that does not use extension methods.

## Capability: Object-Centric Registration

```csharp
var mod = DspCore.Bind(this, ModKind.Standard, "assets/icons");
var pack = mod.Resources;

itemProto
    .SetIconTag("example-machine")
    .UnlockAlways()
    .SetProductive()
    .SetGridIndex(tab, row: 1, index: 5)
    .BindIcon(pack, "example-machine", "example-machine.png");
mod.RegisterItem(itemProto, purpose: "Declare example machine");

itemProto.SetBuildBar(category: 3, row: 2, index: 5);
```

`SetIconTag(...)` writes the newer DSP `ItemProto.IconTag` field. `UnlockAlways()` and related unlock helpers write the vanilla `UnlockKey`: `-1` means always unlocked, `-2` means enemy-drop unlock, and a positive value follows another item; `SetUnlockKey(...)` remains available when the raw value is needed. `SetGridIndex(...)` writes the native `ItemProto.GridIndex`; rows must be in 1..9 and cell indexes in 1..99, and out-of-range values throw `ArgumentOutOfRangeException` instead of carrying into an adjacent row or category. `GridIndexes.From(...)` uses the same validation. `BindIcon(...)`, `BindEmbeddedIcon(...)`, and `BindAssetBundleIcon(...)` only register icon descriptors; the Icons runtime still applies them during cache rebuilds. `RegisterItem(...)` sends the current item to DSPCore's ProtoPipeline.

## Custom item property display

`mod.SetPropertyDisplay(item, descField, name, value)` binds the `ItemProto` object and reads its current `item.ID` when the tooltip is resolved, so it can be called before ID assignment and follows the ID after stable allocation or load remapping; `mod.SetPropertyDisplay(itemId, descField, name, value)` registers only against the numeric runtime item ID passed at call time, for callers that only have an ID. Both require property keys of at least 80 and leave vanilla 0..73 unchanged. Passing `null` for `name` or `value` keeps the vanilla name or value. After `ItemProto.GetPropName` and `ItemProto.GetPropValue` run, DSPCore replaces the result only when the item object or item ID and property key are registered; other items and vanilla property keys keep the vanilla output.

When another mod already owns the same item and property key, the first registration stays and records an `item.propertyDisplay.conflict` diagnostic; the numeric-ID entry returns `false`, while the object entry records the same diagnostic and keeps the first owner. An object entry and an ID entry that currently point at the same item and key count as the same slot. The same mod re-registering replaces its own providers. A throwing provider is reported and falls back to the vanilla display. Neither patch installs until a mod registers something.

## Capability: Low-Level Registration

```csharp
mod.RegisterItem(itemProto, CoreDataPhase.Data, "Declare example machine");
```

Pass a local `ProtoStableId` as the second argument to `mod.RegisterItem` for stable allocation. Inside a data callback use `data.RegisterItem(proto)`. Both return the original object. `Items.Register(...)` remains a thin entry over `ProtoRegistration.RegisterItem(...)` so item registration is no longer hidden inside the broad ProtoRegistration bucket. Existing `ProtoRegistration.RegisterItem(...)` remains available.

## What This Block Does Not Own

- It does not create `ItemProto` automatically; authors still prepare item fields according to DSP semantics.
- It does not own recipes, techs, or unlock chains; those belong to Recipes, Techs, or the owning mod.
- It does not replace BuildBar; build bar placement still uses `ItemProto.SetBuildBar(...)` or `BuildBar.BindQuickBar(...)`.

## Examples

- `Examples/ItemAuthoringChain.md`
- `Examples/ItemAuthoringChainExample.cs`
- `Examples/ItemPropertyDisplay.md`
- `Examples/ItemPropertyDisplayExample.cs`
