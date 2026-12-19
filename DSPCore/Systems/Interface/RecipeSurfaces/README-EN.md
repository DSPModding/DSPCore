# Multi-Product Recipe UI Adaptation

`MultiProductRuntime` lets the vanilla assembler window, replicator window, and recipe entry rows display recipes with more than two results. Mods register `Results` and `ResultCounts` on `RecipeProto` as usual and do not need their own UI patches for multi-product recipes.

The runtime only expands product slots and container sizes in vanilla UI. It does not change recipe data, production simulation, saves, or network sync.

## Covered Surfaces

| Surface | Expansion |
|---|---|
| `UIAssemblerWindow` | Third and later product icons, count text, main progress, extra product progress, item tooltips, and click take-out; `productGroup`, `speedGroup`, and `servingGroup` follow the product count |
| `UIReplicatorWindow` | Third and later product icons, count text, and tooltips in the product tree; the first two product icons and count texts are repositioned and `treeMainBox` grows with the product count |
| `UIRecipeEntry` | Result and input icons, count texts, and arrow position beyond the vanilla seven-icon limit in recipe tooltips |

## What DSPCore Does After Installation

- Recipes with one or two results keep the vanilla layout and create no extra slots.
- Recipes with more than two results clone the vanilla slot templates on demand and fill each product's icon, count, tooltip, and progress.
- When a replicator extra slot clones the vanilla button template and the original count text sits under that button template, the slot reuses the count text inside the cloned button instead of cloning a second copy under the original button.
- Assembler extra slots reuse the vanilla progress ratios: main progress is `time / timeSpend`, extra progress is `extraTime / extraTimeSpend`, both clamped to zero through one.
- Assembler extra slots are clickable only while stored items exist. A click first checks the hand item; a non-empty hand shows the vanilla "cannot place items manually" popup and stops.
- A take-out click calls the vanilla `Player.TryAddItemToPackage(itemId, count, 0, false, 0, false)`. Vanilla moves overflow that does not fit the package into the delivery package or hand, and the return value only reports how much reached the package. The slot stack is therefore cleared as a whole, and the return value only decides whether `UIItemup.Up` is called.
- Switching to a recipe with one or two results, clearing the recipe, switching the assembler, or closing the window hides extra slots and restores assembler and replicator container sizes and main slot positions to the vanilla layout.
- When a recipe entry needs more than the vanilla seven icons, the runtime clones icon and count text templates and grows the arrays on demand; smaller recipes hide the surplus icons.
- Steady-state refreshes compare icons, tooltips, count text, interactable state, and progress values before writing. Unchanged values skip assignments, string allocation, and closure creation.

## Out of Scope

- It does not register or rewrite `RecipeProto`, `RecipeExecuteData`, or building recipe slots; mods still provide multi-product recipes through proto registration.
- It does not change production, inventory settlement beyond take-out, save format, or multiplayer sync.
- It does not take over third-party recipe windows rebuilt outside vanilla `UIAssemblerWindow`, `UIReplicatorWindow`, and `UIRecipeEntry`; fully custom recipe windows need their own adapters.
- It does not expand package, delivery package, or hand capacity; vanilla `TryAddItemToPackage` keeps handling that.

## Patch Targets

The runtime installs these Harmony postfixes through `MultiProductRuntimePatches`:

- `UIAssemblerWindow._OnUpdate`, `UIAssemblerWindow._OnDestroy`
- `UIReplicatorWindow.OnSelectedRecipeChange`, `UIReplicatorWindow._OnDestroy`
- `UIRecipeEntry.SetRecipe`

Pure layout and take-out algorithms live in `MultiProductLayout` and are verified directly by `tests/DSPCore.LogicTests/MultiProductTests.cs`.
