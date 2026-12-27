# Tech Registration

Configure an existing `TechProto` with object extensions, then call `data.RegisterTech`. For new techs, use the [CreateTech builder](../Builders/README-EN.md).

## What This Module Provides

- Use `data.RegisterTech("key", proto)` for stable allocation or `data.RegisterTech(proto)` to keep a prepared ID. Both return the same object.
- Common tech fields have chainable entries: `SetIconTag(...)`, `SetHidden(...)`, `SetPreTechsImplicit(...)`, `AddPreTechsImplicit(...)`, `GrantItems(...)`, and `SetPropertyOverrideItems(...)`.

## Capability: Object-Centric Registration

Supply a new tech with a name key, icon, position and research cost. Register it in `mod.CreateProtos`. The stable key and the text icon tag serve different purposes. Tags accept 1–6 ASCII letters or digits and match case-insensitively. The example grants one iron ingot (1101). Pair each item ID with one count.

```csharp
mod.CreateProtos(data =>
{
    techProto.PreTechs = new[] { 1001 };
    data.RegisterTech("example.tech", techProto
        .SetIconTag("extech")
        .SetPage(TechPage.Technology)
        .VisibleWhen(history => history.TechUnlocked(1001))
        .GrantItems(new[] { 1101 }, new[] { 1 })
        .SetPropertyOverrideItems(new[] { 6001 }, new[] { 200 }));
});
```

`SetHidden(...)` writes vanilla `TechProto.IsHiddenTech`. `SetPreTechsImplicit(...)` replaces the implicit prerequisite array, while `AddPreTechsImplicit(...)` appends to it. `GrantItems(...)` writes `AddItems` / `AddItemCounts`, and `SetPropertyOverrideItems(...)` writes `PropertyOverrideItems` / `PropertyItemCounts`. `data.RegisterTech(...)` only registers the current tech with DSPCore's ProtoPipeline; fields that are not covered by helpers can still be set directly by the author.

## Tech tree pages and connections

Call `SetPage(TechPage.Technology)` for technology (0) or `SetPage(TechPage.Upgrade)` for upgrades (1) during the data phases. The last choice wins. The choice follows the proto across ID changes in the tech tree, signal pickers and upgrade goal. Vanilla, LDBTool and directly registered protos without a choice use the upgrade page for IDs of 2000 or higher.

Setting the page does not throw while the tech database is absent or temporarily empty; the choice is tracked by proto object and projected to the ID table after the database is ready and rebuilt.

Edit `PreTechs` on existing techs in `ModifyProtos` or `FinalizeProtos`. Once the phases finish, DSPCore refreshes parent and child connections, removes stale links and recalculates cumulative unlock costs through both explicit and implicit prerequisites. Implicit prerequisites have no line. Refreshing existing dependencies preserves custom icons.

## Dynamic visibility

`VisibleWhen(history => history.TechUnlocked(1001))` reads the current save when the tree checks visibility. Returning `true` opens the node and `false` closes it. This replaces vanilla visibility checks. The game still manages research eligibility, publication status and unlock progress. The last predicate wins. If it throws, DSPCore reports the error and restores vanilla checks for that node.

The same predicate controls the explicit arrows from prerequisites to this node, including their layout and the shared line when all branches are hidden. A visible sibling keeps the shared line. Implicit prerequisites have no arrow. Visibility leaves the research requirements intact. The predicate may run more than once per frame, so keep it free of side effects.

The active page checks visibility every frame. Keep the callback cheap and avoid allocations. DSPCore skips the visibility patch when no mod registers a predicate.

## Prerequisite Overrides And Node UI Decoration

`tech.WithoutPrerequisite()` disables the extra node check, including the production requirement on 2701–2706. The last call to this method or `PrerequisiteWhen` wins. Both hide the vanilla production panel and leave tech dependencies intact.

`mod.OnTechNodeUpdate((node, step) => ...)` receives `Info`, `Layout` or `Connections` after each respective update. `mod.OnTechUnlocked((id, level, direct) => ...)` follows game history notifications even with the tree closed. Callbacks run in registration order, skip over failures and defer new subscriptions until the next notification.

- `tech.PrerequisiteWhen(history => ...)`: return `false` to mark the requirement as unmet for the node’s research and metadata purchase buttons. Custom techs do not show the vanilla metadata production panel. This check affects the node UI only.
- `tech.OnNodeRefresh(node => ...)` and `mod.OnTechNodeRefresh(node => ...)`: lazily hooks `UITechNode.UpdateInfoDynamic`, `UITechTree.OnPageChanged`, and `UITechTree.OnTechUnlocked` so mods can decorate tech tree nodes without writing Harmony patches.

`mod.OnTechNodeRefresh`, `mod.OnTechNodeUpdate` and `mod.OnTechUnlocked` return `IDisposable`. Keep each handle and call `Dispose()` on unload. Each handle removes one registration, even when the same callback is registered twice. Dispatch uses a snapshot, so changes take effect on the next notification. For an individual tech, `tech.OnNodeRefresh` also returns a disposable handle.

## Custom tech unlock effects

Supply a callback, text provider or both in one call. `mod.RegisterTechUnlockEffect(effectKey, callback, text)` registers a post-`GameHistoryData.UnlockTechFunction` callback for a custom effect key of at least 100, receiving the game history, the `UnlockValues` number, and the tech level. `mod.RegisterTechUnlockEffect(effectKey, text: text)` registers the tech panel text for the same key: after `TechProto.UnlockFunctionText` runs, vanilla text stays in front and custom lines append in `UnlockFunctions` order, or become the whole result when vanilla text is empty.

When another mod already owns the effect key, the first registration stays and the later call returns `false` with a `tech.unlockEffect.conflict` diagnostic; the same mod re-registering replaces its own callback or text. A throwing callback or text provider is reported and that unlock step or line is skipped. Neither patch installs until a mod registers something, and callbacks and providers run only from those entry points rather than on a per-frame path.

## Boundaries

- This module does not create `TechProto` objects automatically.
- Items, recipes, tutorials, and UI pages belong to Items, Recipes, Tutorials, and UI.
- Cross-mod tech lookup or mutation belongs in ModifyProtos / FinalizeProtos through `ProtoPhaseContext`.

## Examples

- `Examples/TechAuthoring.md`
- `Examples/TechAuthoringExample.cs`
- `Examples/TechUnlockEffect.md`
- `Examples/TechUnlockEffectExample.cs`
