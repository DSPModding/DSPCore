# Item Registration

Use Items to register item protos, customize cargo colors and supply dynamic tooltip properties.

Use `item.SetCargoColors(face, side)` to set cargo face and side colors. The method returns the same item and works before ID allocation. Atlas creation uses the final ID and the last colors assigned to the item.

## What This Block Gives You

- When you already have an `ItemProto`, configure `GridIndex`, bind an icon, and register it directly on the object instead of jumping through registry-style calls.
- Common vanilla fields have semantic entries: `SetIconTag(...)`, `UnlockAlways()`, `UnlockByEnemyDrop()`, `UnlockLike(...)`, `UnlockByRecipe()`, `SetPreTechOverride(...)`, and `SetProductive(...)`.
- Icon binding can use `ModResourcePack`, reusing owner and resource root metadata; normal paths, embedded PNGs, and AssetBundle icons all have object-centric entries.
- `Items.Register(...)` remains available as the lower-level entry for batch registration or code that does not use extension methods.

## Capability: Object-Centric Registration

```csharp
var pack = ModResources.Pack("com.example.my-mod", "assets/icons", typeof(MyPlugin).Assembly);

itemProto
    .SetIconTag("example-machine")
    .UnlockAlways()
    .SetProductive()
    .SetGridIndex(tab, row: 1, index: 5)
    .BindIcon(pack, "example-machine", "example-machine.png")
    .RegisterItem("com.example.my-mod", purpose: "Declare example machine");

itemProto.SetBuildBar(category: 3, row: 2, index: 5);
```

`SetIconTag(...)` writes the newer DSP `ItemProto.IconTag` field. `UnlockAlways()` and related unlock helpers write the vanilla `UnlockKey`: `-1` means always unlocked, `-2` means enemy-drop unlock, and a positive value follows another item; `SetUnlockKey(...)` remains available when the raw value is needed. `SetGridIndex(...)` writes the native `ItemProto.GridIndex`. `BindIcon(...)`, `BindEmbeddedIcon(...)`, and `BindAssetBundleIcon(...)` only register icon descriptors; the Icons runtime still applies them during cache rebuilds. `RegisterItem(...)` sends the current item to DSPCore's ProtoPipeline.

## Custom item property display

`item.SetPropertyDisplay(descField, ownerModGuid, name, value)` and `Items.SetPropertyDisplay(itemId, descField, ownerModGuid, name, value)` register the item tip name and value for a custom `DescFields` property key of one item; keys must be at least 80 and vanilla 0..73 keeps its original display. Passing `null` for `name` or `value` keeps the vanilla name or value. After `ItemProto.GetPropName` and `ItemProto.GetPropValue` run, DSPCore replaces the result only when the item ID and property key are registered; other items and vanilla property keys keep the vanilla output.

When another mod already owns the same item and property key, the first registration stays and the later call returns `false` with an `item.propertyDisplay.conflict` diagnostic; the same mod re-registering replaces its own providers. A throwing provider is reported and falls back to the vanilla display. The object extension registers with the current `item.ID`, so call it after the ID is final, such as in `DataFinalFixes`. Neither patch installs until a mod registers something.

## Capability: Low-Level Registration

```csharp
Items.Register(itemProto, "com.example.my-mod", CoreDataPhase.Data, "Declare example machine");
```

`Items.Register(...)` remains a thin entry over `ProtoRegistration.RegisterItem(...)` so item registration is no longer hidden inside the broad ProtoRegistration bucket. Existing `ProtoRegistration.RegisterItem(...)` remains available.

## What This Block Does Not Own

- It does not create `ItemProto` automatically; authors still prepare item fields according to DSP semantics.
- It does not own recipes, techs, or unlock chains; those belong to Recipes, Techs, or the owning mod.
- It does not replace BuildBar; build bar placement still uses `ItemProto.SetBuildBar(...)` or `BuildBar.BindQuickBar(...)`.

## Examples

- `Examples/ItemAuthoringChain.md`
- `Examples/ItemAuthoringChainExample.cs`
- `Examples/ItemPropertyDisplay.md`
- `Examples/ItemPropertyDisplayExample.cs`
