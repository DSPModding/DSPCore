# Data Phases

For existing saves, call `data.AddItem`, `AddRecipe` and `AddTech` in `Data` with original IDs from 1 to 11999 and localization keys. The two colors set the cargo face and side. Leave the recipe icon empty to inherit the first product icon. Batch insertion reports ID collisions.

DataPhases owns the author-facing three-phase lifecycle: `Data`, `DataUpdates`, and `DataFinalFixes`.

- `Data`: initial declarations, usually for a mod's own item, recipe, tech, tutorial, and other protos.
- `DataUpdates`: cross-mod adjustments, where authors can inspect and modify data registered by earlier phases through `ProtoPhaseContext.FindItem(...)` / `FindRecipe(...)` or `data.Access`.
- `DataFinalFixes`: final fixes before system insertion and cache rebuilds.

`ProtoPhaseContext.RegisterItem(ItemProto)`, `RegisterRecipe(RecipeProto)`, `RegisterTech(TechProto)`, and `RegisterTutorial(TutorialProto)` return the original object, so phase callbacks can keep chaining icon, build-bar, or other author metadata calls. The `object` overloads remain as low-level compatibility entries.

For specific proto type registration, prefer Items, Recipes, Techs, and Tutorials. For cross-mod inspection/modification, use ProtoAccess. The low-level compatibility and aggregate entries remain under ProtoRegistration.
