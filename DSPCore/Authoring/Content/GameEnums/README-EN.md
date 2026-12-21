# Game Enum Extensions

GameEnums owns the author-facing capability of extending vanilla game enum-like domains, such as new recipe types or item types. The current implementation covers custom recipe type guards, custom item type declarations, and runtime mapping through DSPCore-reserved enum slots.

On a recipe builder, `RecipeType("forge")` adds the recipe to an existing type at deferred resolution, including types supplied by other mods. Use the exact registered ID. The owner, name, enum value and machine restrictions stay intact. `RecipeType("forge", "Forge", "kiln", "other.mod:machine")` declares your own type and resolves machine item keys, including forward references. A missing type or machine produces a warning and skips the entire binding.

## What This Block Gives You

- You do not need every mod to patch assembler recipe-setting logic itself.
- A set of custom recipes can declare one type id, display name, recipe ids, and allowed machines.
- A set of custom items can declare one type id, display name, and item ids.
- DSPCore marks target recipes as `CustomEnumValue` (default `20`) after proto cache rebuilds.
- DSPCore Preloader injects `ERecipeType.Custom = 20` and `EItemType.Custom = 100` when they are missing. Runtime code should use `GameEnums.CustomRecipeTypeValue` / `CustomItemTypeValue` instead of compiling directly against injected enum members.
- Items can be declared in batches through `mod.RegisterItemType(...)`, or marked one by one through `ItemProto.SetCustomItemType()`.
- When an assembler opens or refreshes the recipe picker, DSPCore hides custom recipes that the current machine cannot use.
- The `SetRecipe` stage still keeps a final guard, reducing bad assignments if external patches or non-standard UI bypass picker filtering.

## Current Capability: Declare Custom Recipe Types

```csharp
mod.RegisterRecipeType("example-smelting", "ExampleSmelting", type =>
{
    type.RecipeIds = new[] { 9501, 9502 };
    type.AssemblerItemIds = new[] { 2303 };
});
```

`RecipeIds` selects existing recipes. The default value 20 retains the existing union of allowed assembler IDs. With an empty list and a distinct value the machine type must match. A registered matcher can also admit a machine.

Recipe type `Id` is required and cannot be blank. One `Id` can only be declared by one mod; another mod reusing the same `Id` throws `InvalidOperationException` and keeps the original declaration. Distinct non-reserved `CustomEnumValue` values (9 through 14, 16 through 255) cannot be shared by other records, while the reserved default value 20 may be shared across mods.

Register through the `ModContext` returned by `DspCore.Bind(this, ModKind.Standard)`. Queries return read-only descriptions.

## Current Capability: Mark Custom Item Type

```csharp
mod.RegisterItemType("example-items", "Example Items", type => type.ItemIds = new[] { 9501, 9502 });
```

`ItemIds` points to existing items in this type. During derived-cache rebuild, DSPCore sets those items' `ItemProto.Type` to `CustomEnumValue` (or `GameEnums.CustomItemTypeValue`, which is `100`, when omitted) and keeps an item id -> descriptor lookup. This stable id / runtime id is a DSPCore author-layer type, not a CLR enum literal name.

When a record needs to stay distinct from other item types, give it its own `EItemType` value. Vanilla occupies 0 through 11, so 12 through 255 are free slots; the example below uses 12 and 14:

```csharp
mod.RegisterItemType("example-star-ring-items", "Star Ring Items", type =>
{
    type.ItemIds = new[] { 9601 };
    type.CustomEnumValue = 12;
});
```

Records without a distinct value keep using the reserved value `100`, staying compatible with other mods' default declarations.

Item type `Id` is likewise required and cannot be blank. Another mod cannot reuse the same `Id`, and another record cannot occupy a distinct non-reserved `CustomEnumValue` (12 through 255). Records that omit the value or explicitly use the reserved value 100 may coexist across mods, and lookup by value returns the last registered record.

When you already have an `ItemProto`, you can also mark it directly:

```csharp
itemProto.SetCustomItemType();
bool isCustom = itemProto.IsCustomItemType();
```

The direct marker only sets `ItemProto.Type`; it does not register an item id -> descriptor mapping.

## What DSPCore Does After The Call

- Direct registration from the same mod for the same `Id` replaces the entire descriptor and clears recipe IDs collected by builders. When one mod uses the recipe builder's `.RecipeType(...)` for several recipes of the same type, DSPCore merges both recipe IDs and `AssemblerItemIds` with de-duplication; the last display name wins, and a later call that omits the machine list does not clear machines listed earlier. Registration or builder appends from another mod for the same `Id` are rejected and keep the original declaration. Use separate type IDs for different machine restrictions.
- Failed validation, cross-mod conflicts, or invalid machine types throw before any write and leave existing declarations, matcher slots, and runtime ID allocations unchanged; runtime ID allocation stays stable and unique under concurrent calls.
- Registration and builder merges copy `RecipeIds`, `ItemIds`, and `AssemblerItemIds` into read-only snapshots; mutating the caller's original list/array or a returned collection later does not change validation indexes, derived caches, or machine matching.
- During derived-cache rebuild, DSPCore assigns runtime ids for recipe types and item types, then looks up protos listed in `RecipeIds` / `ItemIds`.
- Found recipes are marked `CustomEnumValue` (default `20`), and DSPCore maps recipe id to descriptor.
- Found items are marked with that record's `CustomEnumValue` (`100` when omitted), and DSPCore maps item id to descriptor.
- `ItemProto.SetCustomItemType()` directly changes the target item's `Type` field, which fits temporary or manual markers in `DataUpdates` or `DataFinalFixes`.
- `GameEnums.CanAssemblerUseRecipe(assemblerEntityId, recipeId)` reuses the same restriction check.
- `GameEnums.TryGetRecipeTypeForRecipe(...)` and `TryGetItemTypeForItem(...)` query runtime mappings.
- `GameEnums.TryGetItemType(id, out ...)` looks up an item type descriptor by registered record ID, and `GameEnums.TryGetItemTypeByValue(enumValue, out ...)` looks up the last registered record for a game item type value; both allocate nothing and do not depend on the derived-cache rebuild.
- When an assembler window opens or refreshes the recipe picker, DSPCore records the current assembler entity and hides unsupported custom recipes during `UIRecipePicker.RefreshIcons`.
- When `AssemblerComponent.SetRecipe` is called, DSPCore still checks whether a custom recipe's current assembler entity `protoId` appears in `AssemblerItemIds`.
- For an existing assembler, `BuildingParameters.PasteToFactoryObject` and `CanPasteToFactoryObject` check `AssemblerItemIds` before vanilla clears assembler items or writes `forceAccMode`; a restricted machine reports paste unavailable or failed.
- Unsupported machines do not see those recipes in the picker; if external UI or another patch bypasses the picker, the recipe is still blocked at assignment time.

## What This Block Does Not Own

- It does not create `RecipeProto`; recipe creation belongs to ProtoRegistration.
- It does not create `ItemProto`; item creation belongs to ProtoRegistration / Items.
- It does not handle save migration for changed recipe ids; stable ids remain the mod author's responsibility.
- Custom item types provide stable descriptors, runtime ids, reserved enum-slot mapping, and lookup; they do not provide a complete item category UI or filtering model.
- It does not create arbitrary CLR enum literals at runtime. New literals can only be injected by the Preloader before the game assembly loads, and DSPCore currently reserves fixed values.
- It does not define a full UI category model; display and tab behavior should be handled with Tabs or concrete UI features.

## Distinct values and composite machines

Choose a free byte value in 9–14 or 16–255; distinct non-reserved values are exclusive among registered records, so conflicting registrations are rejected. Coordinate values across mods. This assigns a numeric value to existing recipes without adding a named CLR member. Type 12 below accepts its own type plus Assemble, 9 and 10.

```csharp
mod.RegisterRecipeType("casting", "Casting", type =>
{
    type.RecipeIds = new[] { 9554 };
    type.CustomEnumValue = 9;
});
var registration = mod.RegisterRecipeTypeMatcher((ERecipeType)12,
    type => type == ERecipeType.Assemble || (int)type == 9 || (int)type == 10);
```

The picker, production calculations, and vanilla blueprint copy/paste/prebuild parameter checks (all 5 `BuildingParameters` recipe-type comparisons) use the same matcher. Multiple matchers for one machine type combine in registration order, and any accepting matcher admits the recipe; when one matcher throws, DSPCore reports it and keeps evaluating the remaining matchers. Machine types must be a valid byte value from 1 through 255; `None`, negative, or out-of-range values throw `ArgumentOutOfRangeException` before registration and never fall into another slot. Keep each handle until unload, then call `Dispose()`. Disposing a handle removes only that registration while other matchers stay active.

Call `mod.GetRecipeTypeRuntimeId(id)` or `mod.GetItemTypeRuntimeId(id)` for a runtime index. The first call assigns the index and later calls return it for the same type.

## Examples

- `Examples/RecipeTypeRegistration.md`
- `Examples/RecipeTypeRegistrationExample.cs`
