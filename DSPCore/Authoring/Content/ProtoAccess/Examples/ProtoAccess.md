# ProtoAccess Example

Use this when a mod needs to inspect or adjust protos declared by the game, by DSPCore, or by another mod in an earlier data phase.

Register the adjustment in `ModifyProtos` when it depends on normal data declarations. Use `FinalizeProtos` only for final cross-mod cleanup before derived caches are rebuilt.

Common lookups use `data.GetItem(...)`, `data.GetRecipe(...)`, `data.GetTech(...)`, and `data.GetTutorial(...)`. Full enumeration is available through `data.Items` and the matching recipe, tech and tutorial properties.

Returned objects are live proto references. Mutating them changes the object DSPCore will write into LDB or the object that is already in LDB, so keep changes narrow and explain why they belong in that phase.
