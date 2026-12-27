# Recipe and item categories

## Give an assembler several recipe categories

Register a local key once after binding. Pass the returned `RecipeType` to both the building and the recipe. This example uses the numeric vanilla IDs for Assembling Machine Mk.III, iron ingots and gears.

```csharp
var casting = mod.RegisterRecipeType("casting");
mod.CreateProtos(data =>
{
    data.CloneBuilding("press", 2305)
        .AssemblerRecipeType(ERecipeType.Assemble, ERecipeType.Smelt, casting)
        .BuildBar(4);
    data.CreateRecipe("cast-gear", casting, 2.0, [new(1101, 2)], [new(1201)])
        .Handcraft(false);
});
```

Each recipe belongs to one category. Native `ERecipeType` values convert directly. `None`, an uninitialized category and the raw marker 20 cannot create a recipe. `CreateRecipe` also requires seconds, inputs and outputs. Handcrafting and productivity default to enabled. Disable either with `.Handcraft(false)` or `.Productive(false)`. The example limits the new recipe to machine production. Use an assembler model with a working speed.

`CloneBuilding` inherits its source categories. The first `AssemblerRecipeType` call replaces them. Further calls append distinct entries in order. Calling it on a regular item builder throws. One native category keeps its game value. Mixed machines and ordinary custom categories use 20 to request a lookup by item and recipe ID. The picker, assignment, blueprint preview and paste, and production estimates share this check. Paste checks both entities and prebuilds before writing. Recipe ID zero clears a selection.

## Queries and cooperation between mods

Repeated registrations of a local key return the same category. Different mods may reuse the same local key. Once a dependency has registered its category, call `mod.GetRecipeType("other.mod:casting")` to retrieve it. An unknown key throws. Use `OnProtosLoaded` or later to inspect final projections.

| Task | Call |
| --- | --- |
| Read a recipe's category | `GameEnums.TryGetRecipeType(recipeId, out var type)` |
| Read declared machine categories | `GameEnums.TryGetAssemblerRecipeTypes(itemId, out var types)` |
| Check a machine item | `GameEnums.CanMachineUseRecipe(itemId, recipeId)` |
| Check a local planet entity | `GameEnums.CanAssemblerUseRecipe(entityId, recipeId)` |

`type.Id` gives a custom category's qualified key. `type.Native` gives a native category. Persist qualified keys across saves and peers, and resolve proto IDs against the current mapping. `GetOrAssignRecipeTypeRuntimeId` and `GetOrAssignItemTypeRuntimeId` are local to one run. Install and register the same content on both peers.

`mod.RegisterRecipeTypeMatcher(machineType, accepts)` supports existing dedicated enum slots. Callbacks run in registration order until one accepts. Exceptions are reported and evaluation continues. Disposing a handle removes only that registration. `GameEnums.CanMachineTypeUseRecipeType` checks unambiguous enum values. Two markers of 20 cannot establish compatibility. New content needs no manually allocated slot. DSPCore does not create CLR enum names at runtime.

## Item categories

`mod.RegisterItemType("alloys", "Alloys", o => o.ItemIds = [9501, 9502])` assigns existing items to a category owned by the bound mod. Re-registering the same key replaces the declaration. DSPCore copies the IDs. Several owners can share the default marker 100. For legacy dedicated values, set `CustomEnumValue` to 12–255. Each value except 100 belongs to a single category.

`GameEnums.TryGetItemTypeId(itemId, out var id)` returns the qualified key for a registered item. `item.SetCustomItemType()` writes only the marker. `item.IsCustomItemType()` recognizes that marker or a registered dedicated value. Item categories are separate from machine capabilities and do not create UI tabs.

See the [compilable example](Examples/RecipeTypeRegistrationExample.cs) and [scenario notes](Examples/RecipeTypeRegistration.md).
