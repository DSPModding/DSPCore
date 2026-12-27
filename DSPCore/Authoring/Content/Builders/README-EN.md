# Builders (Fluent Proto Builders & String Stable-ID Linking)

`Builders` adds a Factorio-inspired, **string-ID-first** fluent authoring layer on `ProtoPhaseContext` so mods can create items, clone buildings (together with independent `ModelProto` and `PrefabDesc`), define recipes, and wire techs with minimal boilerplate.

`data.CreateItem("chip", EItemType.Component, 100, "Assets/quantum/chip", "chip", TabSlot.Vanilla(1).GridIndex(8, 1)).CargoColors(face, side)` configures cargo colors for a stable-ID item; `.CargoIconDesc(material)` accepts full `IconToolNew.IconDesc` material parameters. Both return the same builder and share their settings with `ItemProto.SetCargoColors` and `ItemProto.SetCargoIconDesc` respectively.

Use `ResearchCost.Seconds(300, new ItemAmount(6001, 200))` for 200 blue matrices over five minutes at 60 hashes/s. The raw equivalent is `ResearchCost.Hash(18000, new ItemAmount(6001, 40))`. Non-integral points per hash are rejected. Actual speed varies with power, labs and upgrades.

Items, recipes and technologies use their stable keys as default name keys. The first product supplies the recipe description, tag and cell. Leave the recipe icon empty to use vanilla fallback. Inline icon tags use 1–6 ASCII letters or digits and ignore case.

`ItemProto token = data.CreateHiddenItem("token", EItemType.Material, 100)` creates an internal item without a grid cell. Supply a valid type and a positive stack size. By default the icon path and tag are empty and no icon is registered. Add `.Icon("token.png")` and `.IconTag("token")` independently as needed. `CreateItem` and `CreateBuilding` require both even at grid index zero.

## Icons, duration and build bar slots

Mount icons in `Awake` with `mod.Resources.FromDirectory(".").Mount("icons", "Assets/Example/")`. All three builders take `.Icon("Assets/Example/chip")`. Set `IconPath` directly on existing prototypes during the data phases.

`TimeSeconds(0.125)` gives 8 ticks at 60 ticks per second. Half ticks round up with a one-tick minimum. Nonpositive or nonfinite durations and results above 21474 ticks (extra progress uses ticks × 100000) throw and leave the previous value intact. `ShowAsExplicit(false)` clears the Explicit flag enabled on new recipes. `Handcraft` and `Productive` control their respective flags independently. See [recipe types and machine keys](../GameEnums/README-EN.md).

Fixed `BuildBar(category, row, index)` slots report `builder.buildbar.failed` with the item key, coordinates and IDs for invalid slots or occupied slots kept by policy. Deferred conflicts report once when the ID resolves. Rebinding the same item and successful explicit replacements produce no warning.

## What It Solves

- **Ends hardcoded integer ID collisions**: Declare items, recipes, and techs with string keys (`"key"` locally, `"modGuid:key"` across mods). DSPCore automatically assigns safe runtime IDs strictly below DSP's `12000` vanilla array cap and records active mappings inside `.dspcore` saves.
- **One-call building cloning**: `data.CloneBuilding(...)` clones the source `ItemProto`, allocates a free `ModelIndex`, deep-clones `ModelProto` and `PrefabDesc` arrays, and exposes `.ConfigurePrefab(...)` and `.ConfigureModel(...)` directly on the chain.
- **Forward & cross-mod symbolic references**: `RecipeProtoBuilder` (`.Input(...)`, `.Output(...)`, `.UnlockByTech(...)`) and `TechProtoBuilder` (`.PreTech(...)`, `.UnlockRecipe(...)`) as well as research costs such as `new ItemAmount("com.other.mod:matrix", 10)` accept string keys and defer resolution until declarations finish in `CreateProtos`.
- **Safe defaults & vanilla `Preload`**: Populates non-null arrays/strings, sets `TechProto.Published = true`, and runs vanilla `Preload`/`Preload2` automatically.

## Public APIs

Declare new content in `mod.CreateProtos(data => ...)`.

- `data.CreateItem("chip", EItemType.Component, 100, "Assets/quantum/chip", "chip", TabSlot.Vanilla(1).GridIndex(8, 1)).Name("chip.name")`
- `data.CreateBuilding("mill", prefabPath, 50, "Assets/quantum/mill", "mill", TabSlot.Vanilla(2).GridIndex(8, 1)).Configure(item => item.DescFields = new[] { 1, 40 })`
- `data.CloneItem("new-chip", "chip")`
- `data.CloneBuilding("fast-mill", "mill", modelIndex: 1100)`
- `data.CreateRecipe("make-chip", ERecipeType.Assemble, 2, [new(1101)], [new("chip")])`
- `data.CreateTech(new ProtoStableId("research", preferredId: 1201), ResearchCost.Hash(7200, new ItemAmount(6001, 10)))`

Phase queries see declarations immediately. Recipes and technologies enter the game database after validation. A string supplies the local key. Use `new ProtoStableId(key, preferredId, aliases)` to request an ID or migrate renamed keys. New protos and clones use the new stable key for their name. `.Name(...)` sets only `Name`. The game fills `name` during translation. Cloning accepts a visible ID or local or qualified key and rejects missing sources. Only `CloneBuilding` copies models. Each recipe requires a native or registered category, a positive finite duration in seconds and two nonempty arrays. Quantities default to one. New recipes allow handcraft and productivity. Use `.Handcraft(false)` or `.Productive(false)` to opt out. Existing recipes keep their settings.

## Item fields and placement

Use `.BuildBar(category)` during loading for grouped placement in categories 1–9. Use `.AsStorageFighter()` to allow fighter storage. `.UnlockByEnemyDrop()` sets the unlock key to −2. `.UnlockKey(value)` sets it directly and `.PreTechOverride(0)` clears a prerequisite override. `.IconTag(tag)` sets the icon tag. Include a custom field of at least 80 in `DescFields` before using `.PropertyDisplay(field, name, value)`. See [tooltip conflicts](../Items/README-EN.md#custom-item-property-display).

## Tech pages, costs and prerequisites

`data.CreateTech("quantum-tech", ResearchCost.Seconds(300, new ItemAmount(6001, 200)))` automatically allocates an ID in `9000..11999` and defaults to the technology page. A `preferredId >= 2000` selects upgrades even if a conflict changes the assigned ID. Override the default with `.Page(TechPage.Technology)` or `.Page(TechPage.Upgrade)`. The last choice wins.

| Method | Game behavior |
| --- | --- |
| `.LabTech(false)` | Switch from lab research (the default) to item unlocks. |
| `ResearchCost.Hash(hashes, new ItemAmount(item, points))` | Supply all costs when creating the tech. DSPCore fills `Items` and `ItemPoints` in order. Base quantity is `HashNeeded * ItemPoints / 3600`. For example, 7200 hashes at 10 points cost 20 items. |
| `.PreTech(tech)`, `.PreTechImplicit(tech)` | Append explicit or implicit prerequisites. Only explicit ones draw lines. `.RequirePreTechsMax()` sets `PreTechsMax` to require the maximum prerequisite level. |
| `.Hidden().PreItem(item)` | Vanilla shows a hidden node once every listed item or the tech itself is unlocked. With no items it checks explicit prerequisites. |
| `.Published(false)` | Marks a published tech as under development. `.Published()` restores the default. |
| `.PrerequisiteWhen(predicate)`, `.WithoutPrerequisite()` | Replace or disable the extra node check. The last call wins and prerequisite links remain. |
| `.Proto.OnNodeRefresh(callback)` | Decorate this node before global refresh subscribers run. |
| `.GrantItems(ids, counts)`, `.PropertyOverrideItems(ids, counts)` | Replace rewards or metadata costs. Both methods copy equal-length arrays. |
| `.VisibleWhen(predicate)` | Controls visibility using the current save. See [dynamic visibility](../Techs/README-EN.md#dynamic-visibility). |

Item and tech references accept integer IDs, local keys and `modGuid:key`. DSPCore retries unresolved keys after the data phases and rejects the complete declaration if a required target remains missing.

## Defaults, Conflicts, and Boundaries

- **Local vs cross-mod keys**: Keys without `:` resolve under the current mod GUID; keys with `:` resolve as `modGuid:key`.
- `CreateBuilding(key, prefabPath, stackSize, iconPath, iconTag, gridIndex)` creates a building. `CloneBuilding(key, sourceItemKey)` clones every model variant from a visible source. `CreateSignal(stableId, iconPath, gridIndex)` and `CreateTutorial(stableId, layoutFileName, determinatorName)` accept a local key or `ProtoStableId` with a preferred ID and aliases. Both return native protos. See [stable identities](../ProtoRegistration/README-EN.md) for allocation ranges.
- **Optional integrations**: Check `data.TryGetItem` before declaring a recipe that requires another mod’s item.
- **Declaration validation**: `.StackSize(...)` must be positive; integer IDs, counts, and points passed to `.Input(...)`, `.Output(...)`, and `ItemAmount` must be positive, and string keys cannot be blank; `.UnlockLike(sourceItemId)` requires a positive source item ID. Invalid arguments throw `ArgumentException` or `ArgumentOutOfRangeException` immediately instead of entering deferred resolution.
- **Virtual icon order**: Calling `.Icon(...)` with a virtual path before that virtual icon is mounted queues the pending `IconPath`; mounting the matching virtual icon writes the path back to `Proto.IconPath`, so mount order does not lose the final path.
- Item, recipe and tech builders implicitly convert to their corresponding native proto in one direction. The result is the same instance as `.Proto`. A null builder converts to null. Edit fields inline with `.Configure(...)`.

## Examples

- [FluentBuilders.md](Examples/FluentBuilders.md)
- [FluentBuildersExample.cs](Examples/FluentBuildersExample.cs)

Forward references are resolved at the end of `CreateProtos`. A missing ingredient or product rejects the whole recipe. A missing required research item, prerequisite or unlock rejects the technology and its dependents. Use `data.CloneBuilding` for an existing building and `data.CreateBuilding` for a new prefab.
