# DSPCore

[简体中文](README.md) | **English**

<!-- thunderstore:start -->

**DSPCore** is a modding framework for *Dyson Sphere Program*. Mods can use it to add items and recipes, extend the build bar, save data, and integrate settings and shortcuts into the game’s menus.

[Quick start for mod authors](#quick-start-for-mod-authors) · [Module documentation and examples](#capability-map--documentation)

## [Open the layout editor](https://dspmodding.github.io/DSPCore/)

In **Settings → Mod Settings → DSPCore**, click **Export layout snapshot**. Drag `dspcore-layout-snapshot.json` and `layout-iconset.png` from the folder that opens into the editor to view recipe and item grids, the tech tree and signals. No configuration change or restart is needed.

Select **English** or append `?lang=en` to the editor URL for English navigation, toolbars and export controls. Add a local project or public GitHub repository in **Projects** to trace proto ownership. To edit a window, open its page in the game before exporting, then load `dspcore-ui-snapshot.json`. See the [UI framework](DSPCore/Authoring/Interface/UI/README-EN.md) for integration.

After manual installation, open `BepInEx/plugins/DSPCore/LayoutEditor/index.html` offline. With a mod manager, find `DSPCore.dll` under your profile’s `BepInEx/plugins` and open the adjacent `LayoutEditor/index.html`. See the [editor guide](tools/DSPCore.LayoutEditor/README-EN.md).

## For Players

### Installation and compatibility

Install `DSPModding-DSPCore` and its dependencies through r2modman or Thunderstore, then restart the game. For a manual install, merge the `patchers` and `plugins` folders into your profile’s `BepInEx` directory, keeping the subfolders intact.

After a manual install, check for `BepInEx/patchers/DSPCore.Preloader.dll` and `BepInEx/plugins/DSPCore/DSPCore.dll`. Keep `DSPCore.xml`, `LayoutEditor/` and `bridges/DSPCore.NebulaAdapter.bridge` next to the main DLL.

- Keep CommonAPI, LDBTool, DSPModSave and BuildBarTool enabled if other mods require them.
- For multiplayer, install Nebula separately. DSPCore loads its bundled adapter when it detects Nebula.

### Common questions

- **Where are the settings?** Open **Options → Mod Settings** and select a mod to see the options its author has made available. Change shortcuts under **Controls**.
- **How do I customize the build bar?** By default, hold Left Ctrl and click to choose an item. To clear a slot, point to it first and press Left Alt. Hold both keys and click to restore the default binding.
- **Which save files should I transfer?** Copy the `.dsv` file and the matching `.dspcore` file together. The latter contains mod data.
- **How do I report an error?** Click **Copy** in the error window. Send the report to the mod author along with your mod versions and steps to reproduce the error.

<!-- thunderstore:end -->

### More player features

- **Dedicated Mod New-Game Settings Sub-Page**: When installed mods register new-game options, galaxy creation adds a single **Mod Start Options → Mod Options >>** entry row below sandbox mode; clicking it opens a scrollable full-screen sub-page grouped by mod display name, with `Esc` returning cleanly to galaxy creation.
- **Dynamic Icon Atlas Expansion**: When combined mods exceed the vanilla `25×25` (625-slot) `IconSet` limit, DSPCore dynamically expands the atlas to `32×32` / `40×40` / `50×50` / `64×64` (up to 4,096 slots) and patches 3D world shaders at runtime to eliminate atlas overflow warnings.
- **Multi-row build bar** supports additional rows. When no DSPCore BuildBar save exists yet, row-1 slots are imported once from `RebindBuildBar`'s `CustomBarBind.cfg`.
- **Vanilla achievements** are enabled by default. Mods can disable them locally and on the platform together. Locked entries show the source and reason. Milky Way and leaderboard uploads have a separate switch.
- Choose how installed mods' stack and proliferator bonuses combine in the vanilla Options window's DSPCore tab. The choice applies immediately.
- **Player-Sortable Translation Fallback Order & Overrides**: Reorder missing-key fallback priority live inside **Mod Settings → DSPCore** (current game language always comes first; freely reorder `Mod Native Language`, all 8 official languages, and `Raw Key (Stop Fallback)` with Up/Down buttons). You can also override any translation key via `BepInEx/config/DSPCore/Locales/locale-<language>.tsv` (`key<Tab>text` per line).

### Config & Save Files

| Path | Purpose |
| --- | --- |
| `<SaveFolder>/<SaveName>.dspcore` | Per-world mod data, including entity components and registered progress |
| `BepInEx/config/DSPCore/StableProtoIds.tsv` | Persistent mapping from string stable keys to runtime integer IDs |
| `BepInEx/config/DSPCore/GlobalData/<guid>.dspcore` | Cross-save global storage (not rotated or deleted with individual game saves) |
| `BepInEx/config/DSPCore/keybinds.dat` | Player overrides for extended mod key bindings |
| `BepInEx/config/DSPCore/Locales/locale-*.tsv` | Optional player localization override files |

> **Sharing saves and blueprints across profiles** — Copy both the `.dsv` and its matching `.dspcore`. With managed protos active, `.dsv` includes their identities and player build bar overrides. DSPCore translates vanilla save references when IDs differ between computers. Private mod data stays in `.dspcore`. Missing or incompatible identities, a failed checksum or an unsupported conversion stop the load. Check the log for the affected mods and versions. Vanilla can read the retained buildings in shared blueprints. DSPCore restores mod content from a compressed delta. Vanilla-only data gets no extension.

---

## Quick Start for Mod Authors

Create a BepInEx class library targeting `net472`. The examples use C# 12 collection expressions. Use a compatible compiler and set `<LangVersion>12.0</LangVersion>`. Reference your profile’s `BepInEx/core/BepInEx.dll`, the game’s `Assembly-CSharp.dll`, the Unity assemblies you use and the installed `DSPCore.dll` with `<Private>false</Private>`. Keep the matching `DSPCore.xml` beside the DLL for IDE help.

The player ZIP includes the runtime, XML and offline editor. The `plugins/DSPCore/Developer/` folder includes the starter project, manuals, [Vanilla templates](Templates/Vanilla/), [module examples](DSPCore/Authoring/) and [AI integration guide](DSPCore/Authoring/AI.md). Copy your built DLL and assets into the active profile’s `BepInEx/plugins/<mod-name>/`, restart the game and check `BepInEx/LogOutput.log`.

### Unlock a set of items with one technology

[Precision assembly](DSPCore/Authoring/Content/Builders/Examples/PrecisionAssemblyExample.cs) adds two components, an assembler and three recipes on the first page. The building is the third item and has one model. The example reuses vanilla icons and a prefab.

To build this example, copy [zh-CN/Vanilla.cs](Templates/Vanilla/zh-CN/Vanilla.cs) alongside it. For your own mod, pick one of the [eight localized templates](Templates/Vanilla/). Each contains the same item, recipe and tech IDs. For example, English uses `Vanilla.Item.IronOre` and `Vanilla.Tech.MechaCore_1`. The suffix identifies the starting level. These constants are internal to your project.

| Task | Call inside `mod.Data` | Defaults and overrides |
| --- | --- | --- |
| Add an item | `data.CreateItem(key, type, stackSize, iconPath, iconTag, gridIndex)` | The stable key doubles as the name key. Use `.Name(...)` to override it. Text icons use 1–6 ASCII letters or digits. |
| Add an internal item | `data.CreateHiddenItem(key, type, stackSize)` | Hidden from the grid. The icon and text tag are optional. |
| Reuse a building | `data.CloneBuilding(key, sourceItemId)` | Clones its item and model. Override the cell and tag on the returned builder. |
| Add a building | `data.CreateBuilding(key, prefabPath, stackSize, iconPath, iconTag, gridIndex)` | Links one model. Use `.BuildBar(4)` for automatic placement in category 4. |
| Add a recipe | `data.CreateRecipe("core", ERecipeType.Assemble, 2, [new(plate, 2)], [new(core)])` | Inputs precede outputs. The recipe key supplies its name. The first product supplies the tag and grid cell. The game handles the icon. |
| Unlock a recipe | `data.CreateTech(key, cost).UnlockRecipe(recipe.Id)` | Chain more unlocks as needed. Use `ResearchCost.Seconds` for base duration and total quantities or `ResearchCost.Hash` for total hashes and points per hash. |

Get a page with `TabSlot.Vanilla(1)`, `TabSlot.Vanilla(2)` or `mod.RegisterTab(id, titleKey, iconPath)`. `tab.GridIndex(row, index)` accepts rows 1–9 and columns 1–99. Cell 0 hides the item. Use `CreateHiddenItem` to omit the icon and tag. Text tags match case-insensitively. See [Builders](DSPCore/Authoring/Content/Builders/README-EN.md).

Supply positive finite seconds at 60 ticks per second, with a result of 1–21474 ticks. Both arrays require at least one item and all counts must be positive. Handcrafting and proliferation default to enabled. Disable them with `.Handcraft(false)` and `.Productive(false)`. Research uses 60 hashes per second and 3600 points per item. `ResearchCost.Seconds(300, new ItemAmount(6001, 200))` equals `ResearchCost.Hash(18000, new ItemAmount(6001, 40))`. Totals must convert to whole points per hash.

### 1. New Mod Starter Template (Required vs. Recommended vs. Optional)

DSPCore separates **required conventions** from **opt-in capabilities** so new mods only write what they actually use:

| Level | Item | Purpose |
| --- | --- | --- |
| **Required** | `[BepInPlugin]` + `[BepInDependency(DSPCorePlugin.PluginGuid)]` | Declares your unique GUID and guarantees loading after `DSPCore` |
| **Required** | `var mod = DspCore.Bind(this);` | Binds your scoped `ModContext` (GUID, asset root, assembly, `.cfg`) in `Awake()`. All DSPCore registrations attach to `mod`—no `using (StartModLoad(...))` scope block is needed |
| **Recommended** | `mod.SetDisplayName(key)` + `xxx.Resource.dll` | Prefer localization keys for player-facing text. Individual APIs document when literal text is accepted. Pack per-language JSON files (`Locale/zh-CN.json` … `ru-RU.json`) and PNG icons into a companion resource DLL (`MyMod.Resource.dll`) so your main DLL stays code-only and lightweight for other mods to reference. Falls back to plugin name / GUID if omitted |
| **Recommended (JSON)** | Reuse game-bundled `Newtonsoft.Json.dll` | DSP already ships `Newtonsoft.Json.dll` `13.0.2` (`AssemblyVersion=13.0.0.0`) under `DSPGAME_Data\Managed\`. Reference it with `<Private>false</Private>` or `ExcludeAssets="runtime"` and **never ship `Newtonsoft.Json.dll` in your Thunderstore ZIP**. Translation JSON loading uses DSPCore's built-in zero-dependency parser |
| **Recommended (by mod type)** | `mod.SetCompetitiveUploadBlocked()` | Recommended for gameplay/balance/content mods: blocks Milky Way / leaderboard uploads while **keeping local and Steam achievements enabled**. Pure UI / utility mods can omit it |
| **Optional** | `mod.Exclusive(ExclusiveDomain.TechTreeOverhaul)` | Declare additional exclusive domains at binding. Total conversions call `mod.AsVanillaOverhaul()`. Unresolved conflicts block new games, continuation and loading. |
| **Optional** | `mod.OptionsSection(...)` | Call `.ShowInSettings()` on a section or entry to make it visible in Mod Settings. Other entries stay in the configuration file. |

This plugin adds a numeric option to Mod Settings without a companion resource DLL. Replace the sample GUID with your own.

```csharp
using BepInEx;
using DSPCore;

[BepInPlugin("com.example.quantum", "QuantumMod", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumModPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        var mod = DspCore.Bind(this);
        var settings = mod.OptionsSection("General").ShowInSettings();
        var speedMul = settings.BindIntRange("SpeedMultiplier", 4, (1, 10), "Speed multiplier");
        Logger.LogInfo(speedMul.Value);
    }
}
```

Add the following calls to `Awake()` as needed. The `Assets/quantum/` icons in the next section use this mount and require a companion `QuantumMod.Resource.dll`. See the [new game example](DSPCore/Authoring/Interface/NewGame/Examples/NewGameOptionsExample.cs) for start options.

```csharp
mod.UseResourceAssembly("QuantumMod.Resource.dll");
mod.Resources.MountResourceAssembly("QuantumMod.Resource.Sprites", "Assets/quantum/");
mod.Localization.SetDefaultLanguage("en-US");
mod.Localization.Load("QuantumMod.Resource.Locale");
mod.SetDisplayName("mod.quantum.title");
```

### 2. Adding Items, Buildings, Recipes & Techs with Fluent Builders

Register these callbacks in `Awake()`. Declare new content in `Data`. After initialization, edit existing protos in `DataUpdates` and finish corrections in `DataFinalFixes`. Read the rebuilt results in `DataPostLoad`. Within each phase, `After` and `Before` determine eligibility. Ready callbacks run in ascending `Priority` order, with ties in registration order. Finish writes inside the active callback.

```csharp
// Custom tab (title key + virtual icon path or file)
TabSlot tab = mod.RegisterTab("quantum", "tab.quantum.title", "Assets/quantum/tab");

// Data phase: string stable keys, automatic safe IDs (< 12000), model cloning, and symbolic refs
mod.Data(data =>
{
    var chip = data.CreateItem("quantum-chip", EItemType.Component, 200,
        "Assets/quantum/chip", "qchip", tab.GridIndex(1, 1))
        .Description("item.quantum_chip.desc");

    var assembler = data.CloneBuilding("quantum-assembler", sourceItemId: 2305)
        .Grid(tab, row: 1, index: 2)
        .IconTag("qasm").BuildBar(4)
        .Icon("Assets/quantum/assembler")
        .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMul.Value);

    var chipRecipe = data.CreateRecipe("quantum-chip", ERecipeType.Assemble, 2, [new(1305)], [new(chip)]);
    var machineRecipe = data.CreateRecipe("quantum-assembler", ERecipeType.Assemble, 3,
        [new(2305), new(chip, 2)], [new(assembler)]);

    data.CreateTech("quantum-tech", ResearchCost.Seconds(60, new ItemAmount(6004, 10)))
        .Description("tech.quantum_crafting.desc", "tech.quantum_crafting.conclusion")
        .Page(TechPage.Technology).Icon(data.GetTech(1312).IconPath).Position(45, -12)
        .PreTech(1312)
        .UnlockRecipe(chipRecipe.Id).UnlockRecipe(machineRecipe.Id);
});
```

### 3. Zero-Reference Cross-Mod Integration

For optional integration, look up the other mod’s item in `DataUpdates`. A loaded plugin does not guarantee the item exists. Required lookups use `GetItem`, which throws on a missing reference.

```csharp
mod.DataUpdates(data =>
{
    if (data.TryGetItem("com.example.quantum:quantum-chip", out var chip))
        chip.StackSize = 300;
}, o => o.After("com.example.quantum"));
```

For a required ingredient, use `new ItemAmount("com.example.quantum:quantum-chip", 2)` in your own `Data` recipe. For shared commands and events, see [Interop](DSPCore/Authoring/Foundation/Interop/README-EN.md). Keep subscription handles and dispose them on unload.

### 4. Game Saves, Entity Components & Blueprint Blocks

```csharp
int charges = 0;
mod.Save.Register(reader => charges = reader?.ReadInt32() ?? 0,
    writer => writer.Write(charges));

// Attach a managed component by item string key (zero EntityData bloat, lock-free O(1) lookup)
mod.RegisterComponentForItem<QuantumAssemblerComponent>("assembler", "quantum-assembler");

// QuantumAssemblerComponent derives from CoreFactoryComponent and exposes an int Mode.
mod.RegisterBlueprint("mode",
    (factory, id) => mod.TryGetComponent<QuantumAssemblerComponent>(factory, id, "assembler", out var part)
        ? new[] { part.Mode } : null,
    Apply, options =>
    {
        options.CanPaste = (factory, id, values) => values.Length == 1 && values[0] is 0 or 1
            && mod.TryGetComponent<QuantumAssemblerComponent>(factory, id, "assembler", out _);
        options.ApplyPrebuild = Apply;
    });

void Apply(PlanetFactory factory, int id, int[] values)
{
    if (values.Length == 1 && values[0] is 0 or 1 &&
        mod.TryGetComponent<QuantumAssemblerComponent>(factory, id, "assembler", out var part))
        part.Mode = values[0];
}
```

A new game or confirmed missing block passes a null reader. Reset world defaults on every load. Use `mod.OnNewGame` for new-game actions, Config for player settings and explicit `mod.GlobalData.Load` and `mod.GlobalData.Save` calls for cross-save preferences.

This example accepts a paste only on an entity with the component. Direct paste to a negative prebuild ID needs separate target validation. `ApplyPrebuild` receives the new entity ID after blueprint construction. For large machine groups, use `mod.OnFactoryTick` and keep per-factory data in your mod.

---

## Capability Map & Documentation

Overhaul mods can declare [research matrices](DSPCore/Authoring/Content/Matrices/README-EN.md), [recipe power and overflow](DSPCore/Authoring/Content/Recipes/README-EN.md), [custom veins](DSPCore/Authoring/Content/Veins/README-EN.md), and [new-game options](DSPCore/Authoring/Interface/NewGame/README-EN.md). [Multi-product recipe views](DSPCore/Systems/Interface/RecipeSurfaces/README-EN.md) expand automatically. When a power node exceeds the original 2,048 connection slots, DSPCore grows and reuses the scratch array.

For shared mod infrastructure, see [embedded translations](DSPCore/Authoring/Foundation/Resources/README-EN.md), [named save blocks](DSPCore/Authoring/Simulation/Saves/README-EN.md), [pickers](DSPCore/Authoring/Interface/Pickers/README-EN.md), [paging and cards](DSPCore/Authoring/Interface/UI/README-EN.md), and [option metadata](DSPCore/Authoring/Interface/Options/README-EN.md).

All author-facing APIs live in `namespace DSPCore;`. Every capability directory includes a detailed `README-EN.md` / `README.md` and paired `Examples/` scenarios (`.cs` examples are documentation artifacts excluded from compilation).

### Foundation

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Core & Lifecycle | `DspCore.Bind(this)` / `mod.DataPostLoad` / `Lifecycle` / `mod.Patch` | Scoped `ModContext`, setup after prototype loading, lifecycle/save hooks, conditional patch platform | [Core](DSPCore/Authoring/Foundation/Core/README-EN.md) |
| Cross-Mod Interop | `mod.RegisterCommand` / `Interop.TryInvoke` / `mod.Subscribe` / `mod.Publish` / `mod.PublishService` | Zero-DLL-reference service registry, named RPC commands, and lock-free isolated event bus | [Interop](DSPCore/Authoring/Foundation/Interop/README-EN.md) |
| Resources & Localization | `mod.Resources` / `mod.Localization` / `ModResources.Translate` | Resource roots, virtual icon mounts, bilingual localization, and player TSV overrides | [Resources](DSPCore/Authoring/Foundation/Resources/README-EN.md) |
| Diagnostics | `mod.Warn(...)` / `mod.Error(...)` | Post-`VFPreload` author declaration checks (IDs, GridIndex, tab icons, options, language pairs) | [Diagnostics](DSPCore/Authoring/Foundation/Diagnostics/README-EN.md) |
| Mod conflicts | `mod.Exclusive(...)`, `Errors.BuildDiagnosticText()` | Main menu alerts for exclusive claims, diagnostic reports for vanilla field writes and Harmony collisions | [Conflict governance](DSPCore/Authoring/Foundation/Diagnostics/README-EN.md#conflict-governance) |
| Errors & Reports | `mod.ReportException(...)`, `Errors.BuildDiagnosticText(...)` | Fatal error Copy/Close buttons, planet/entity context reports, and Harmony patch map | [Errors](DSPCore/Authoring/Foundation/Errors/README-EN.md) |
| Achievements | `mod.SetVanillaAchievementsEnabled(false)`, `mod.SetCompetitiveUploadBlocked()` | Controls local and platform vanilla achievements together, independently of competitive uploads | [Achievements](DSPCore/Authoring/Foundation/Achievements/README-EN.md) |

### Content

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Fluent Builders | `data.CreateItem` / `CloneItem` / `CloneBuilding` / `CreateRecipe` / `CreateTech` | String stable IDs, deferred symbolic resolution, building+model cloning, automatic derived cache rebuilds | [Builders](DSPCore/Authoring/Content/Builders/README-EN.md) |
| Data phases | `mod.Data` / `mod.DataUpdates` / `mod.DataFinalFixes` / `mod.DataPostLoad` | Declare, edit, finalize and read | [DataPhases](DSPCore/Authoring/Content/DataPhases/README-EN.md) |
| Content files | `mod.ImportContentFile` / `mod.ImportEmbeddedContent` | Load editor JSON from the mod directory or assembly | [Content](DSPCore/Authoring/Content/DataPhases/README-EN.md) |
| Custom Veins & Planet Themes | `mod.CreateVein` / `mod.ModifyPlanetTheme` / `theme.SetVeinDistribution` | Stable IDs in 15..63, required normal or rare category, automatic tinting and independent distributions | [Veins](DSPCore/Authoring/Content/Veins/README-EN.md) / [PlanetThemes](DSPCore/Authoring/Content/PlanetThemes/README-EN.md) |
| Proto Access | `data.GetItem` / `GetRecipe` / `GetTech` / `TryGetItemId` | Phase-aware lookup and mutation by integer ID or cross-mod `"modGuid:key"` | [ProtoAccess](DSPCore/Authoring/Content/ProtoAccess/README-EN.md) |
| Proto Registration | `data.RegisterItem` / `ProtoStableId` / `ProtoIds` | Low-level registration, `< 12000` safe ID allocation, and alias migration | [ProtoRegistration](DSPCore/Authoring/Content/ProtoRegistration/README-EN.md) |
| Items / Recipes / Techs / Tutorials | `ItemProto` / `RecipeProto` / `TechProto` extensions, `data.RegisterTutorial` / `data.CreateTutorial` | Configure protos fluently, register an existing tutorial or create one by stable key | [Items](DSPCore/Authoring/Content/Items/README-EN.md) · [Recipes](DSPCore/Authoring/Content/Recipes/README-EN.md) · [Techs](DSPCore/Authoring/Content/Techs/README-EN.md) · [Tutorials](DSPCore/Authoring/Content/Tutorials/README-EN.md) |
| Research matrices | `mod.RegisterMatrix(itemId, color)` / `Matrices.TryGetIndex` | Register an existing item as a lab matrix. Keep registration order stable for saved inventories. | [Matrices](DSPCore/Authoring/Content/Matrices/README-EN.md) |
| Game Enums | `mod.RegisterRecipeType` / `mod.RegisterItemType`, `SetCustomItemType` | Cross-planet-safe custom recipe type filtering and reserved custom item type slot | [GameEnums](DSPCore/Authoring/Content/GameEnums/README-EN.md) |
| Models & Prefabs | `data.CloneModel(...)`, `data.RecolorModel(...)`, `data.ImportModel(...)` | Deep-cloned `ModelProto`/`PrefabDesc` array fields with `modelArray` and `PrefabDescByModelIndex` rebuild | [Models](DSPCore/Authoring/Content/Models/README-EN.md) |
| Icons | `mod.Resources.MountResourceAssembly` / `mod.Resources.MountAssetBundle` / `mod.Resources.MountIconDirectory` | Virtual paths for resource DLLs, AssetBundles, and PNG directories, plus direct icon binding from builders | [Icons](DSPCore/Authoring/Content/Icons/README-EN.md) |

### Simulation

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Entity Components | `mod.RegisterComponent<T>` / `mod.RegisterComponentForItem<T>` / `factory.TryGetComponent<T>` | Entity lifecycle hooks, lock-free `O(1)` sparse lookup, zero `EntityData` bloat, and `.dspcore` saves | [Components](DSPCore/Authoring/Simulation/Components/README-EN.md) |
| Planet Systems | `mod.OnFactoryTick` / `mod.OnPowerTick` | Factory production, power and drawing | [Planets](DSPCore/Authoring/Simulation/Planets/README-EN.md) |
| Star & Galaxy Systems | `mod.OnStarTick` / `mod.OnGalaxyTick` | Simulation callbacks | [Galaxy](DSPCore/Authoring/Simulation/Galaxy/README-EN.md) |
| Blueprint Parameters | `mod.RegisterBlueprint` | Appended tagged parameter blocks preserved across copy, blueprints, paste, and prebuild apply | [Blueprints](DSPCore/Authoring/Simulation/Blueprints/README-EN.md) |
| Stack Modifiers | `mod.RegisterStackModifier` / `mod.RefreshStacks` | Separate slot capacity for player inventory, storage boxes, and delivery package | [Stacks](DSPCore/Authoring/Simulation/Stacks/README-EN.md) |
| Proliferator Modifiers | `mod.RegisterProliferatorModifier` | Extra product, speed, and power modifiers by spray level | [Proliferators](DSPCore/Authoring/Simulation/Proliferators/README-EN.md) |
| Production rates | `mod.RegisterProductionProvider(...)`, `Production.GetProcesses()`, `process.EvaluateSafe(...)` | Net flows, power and optional controls per machine for calculators and exporters across vanilla and custom processes | [Production](DSPCore/Authoring/Simulation/Production/README-EN.md) |
| Combat hooks | `mod.RegisterCombatHooks` / `hooks.Dispose` | Host-side damage, zero HP and reload callbacks | [Combat](DSPCore/Authoring/Simulation/Combat/README-EN.md) |
| Stellar megastructures | `mod.CreateMegaStructure` / `mod.RequestMegaStructureAssignment` | Assign types per star and share receiver, editor, save and multiplayer handling | [MegaStructures](DSPCore/Authoring/Simulation/MegaStructures/README-EN.md) |
| Stellar rendering | `StellarVirtualMapping`, `VirtualMappedMesh.Draw(...)` | Map vertices relative to the camera to preserve depth ordering with Dyson shells | [Per-vertex mapping](DSPCore/Authoring/Simulation/MegaStructures/README-EN.md#per-vertex-mapping) |
| Virtual factory statistics | `mod.RegisterVirtualStatSource(key, starIndex, titleKey)` / `mod.TryGetVirtualFactoryStat` / `mod.TryGetVirtualTrafficStat` | Include orbital production and research in vanilla statistics, charts and tips | [Statistics](DSPCore/Authoring/Simulation/Statistics/README-EN.md) |
| Logistics ships | `mod.RegisterLogisticsShipModifier` / `mod.RegisterLogisticsTripEnergyModifier` | Compose per-ship sail and warp speeds and adjust trip energy costs | [Logistics](DSPCore/Authoring/Simulation/Logistics/README-EN.md) |
| Saves | `mod.Save.Register(Load, Save)` / `mod.GlobalData.Load` / `mod.GlobalData.Save` / `SaveBlockFormat` | Per-world progress and explicit cross-save storage | [Saves](DSPCore/Authoring/Simulation/Saves/README-EN.md) |

### Interface

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Custom Tabs | `mod.RegisterTab` / `TabSlot.TryGet` | Allocates `TabSlot` and projects tabs to item, recipe, replicator, signal, and tag-icon pickers | [Tabs](DSPCore/Authoring/Interface/Tabs/README-EN.md) |
| HUD | `mod.AddHudEntry(id, titleKey, onClick)` | Shared draggable launcher | [HUD](DSPCore/Authoring/Interface/UI/README-EN.md) |
| Picker Surfaces | `mod.PickItem()` / `mod.PickRecipe()` / `mod.PickSignal()` | Live filtering, duplicate `GridIndex` fallback, and dynamic row/column expansion | [Pickers](DSPCore/Authoring/Interface/Pickers/README-EN.md) |
| Multi-Row Build Bar | `mod.RegisterBuildBarItem` / `ItemProtoBuilder.BuildBar` | Explicit conflict policies, row 2+ buttons, player hotkey overrides, and `RebindBuildBar` import | [BuildBar](DSPCore/Authoring/Interface/BuildBar/README-EN.md) |
| Key Binds | `mod.BindKey` | Modifier key polling, vanilla `BuiltinKey` Controls-page injection, and `keybinds.dat` persistence | [KeyBinds](DSPCore/Authoring/Interface/KeyBinds/README-EN.md) |
| Options | `mod.OptionsSection` / `OptionSection.ShowInSettings` / `OptionEntry<T>` / `BindBool` / `BindIntRange` | Reactive config entries, per-mod `.cfg`, opt-in vanilla Options Mod Settings tab, and snapshot import/export | [Options](DSPCore/Authoring/Interface/Options/README-EN.md) |
| New Game Options | `mod.NewGameOptions.Toggle / Choice / IntRange / FloatRange`, `mod.OnNewGame(...)` | Single galaxy-select entry button + scrollable per-mod sub-page, toggles, dropdowns, sliders, and new-game callbacks | [NewGame](DSPCore/Authoring/Interface/NewGame/README-EN.md) |
| Common UI Framework | `mod.CreateWindow<T>`, `UiWindow`, controls, grid & card scaffolds | Reusable window lifecycle, controls, declarative grid layout, and scaffolds (no business panels) | [UI](DSPCore/Authoring/Interface/UI/README-EN.md) |

### Multiplayer

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Optional Multiplayer Bridge | `mod.RegisterPacket` / `mod.RegisterHostRelay` / `mod.RegisterPlanetData` | Zero Nebula reference in main package; DSPCore loads the bundled adapter when it detects Nebula | [Multiplayer](DSPCore/Authoring/Multiplayer/README-EN.md) |

---

## Coexistence & Legacy Migration

During the transition period, players can keep legacy libraries enabled alongside DSPCore; new and migrated mods should target DSPCore's native API directly:

| Legacy Library | Runtime Coexistence | Recommended DSPCore API |
| --- | --- | --- |
| `CommonAPI` | [Routes supported tabs, keys and translations](DSPCore/Compatibility/Takeover/README-EN.md) while keeping original IDs and objects | `ModContext`, `Builders`, `Tabs`, `KeyBinds`, `GameEnums`, `Components`, `mod.OnFactoryTick` |
| `LDBTool` | Routes eligible prototype groups and edits, leaving conflicting groups to LDBTool | `mod.Data` / `mod.DataUpdates` / `mod.DataFinalFixes` & fluent builders |
| `DSPModSave` | Separate `.dspcore` sidecar plus bridging for legacy `.moddsv` migration imports | `mod.Save.Register(Load, Save)` |
| `BuildBarTool` | `UIBuildMenu.StaticLoad` patch runs after `BuildBarTool` while preserving author defaults and player overrides | `mod.RegisterBuildBarItem` / `ItemProtoBuilder.BuildBar` |
| `RebindBuildBar` | Imports row-1 `BuildBarBinds` from `CustomBarBind.cfg` when no DSPCore BuildBar save exists; does not take over its UI | Players can use DSPCore's built-in build-bar hotkeys directly |

> [Legacy routing](DSPCore/Compatibility/Takeover/README-EN.md) covers selected translation, build bar and save callbacks. Diagnostics show which calls were routed and which stayed with the original plugin.

---

## Architecture & Scope Boundaries

```text
DSPCore.sln
├── DSPCore/
│   ├── Authoring/         # Public author APIs, descriptors, registries, and Examples/ (5 domains)
│   ├── Systems/           # Internal runtime bridges, projections, and Harmony patches
│   │   ├── Content/IconProjection/            # Icon loading, proto bindings, and virtual prefixes
│   │   ├── Simulation/{Stacks,Proliferators}/ # Slot capacities and Cargo tables
│   │   ├── Simulation/{MegaStructures,Statistics,Logistics}/ # Stellar structures, virtual factories and ship modifiers
│   │   └── Simulation/Production/             # Steady-state rates for LDB recipes and machines
│   ├── Compatibility/     # Coexistence/ (runtime coordination), Takeover/ (policies)
│   └── Internal/          # net472 compiler polyfills
├── DSPCore.Preloader/     # BepInEx patcher: injects PrefabDesc.customData, PlanetData birth points, enum extensions (never touches EntityData)
├── DSPCore.NebulaAdapter/ # Optional Nebula transport adapter (the only project hard-referencing NebulaAPI)
├── DSPCore.Packaging/     # Thunderstore packaging helper
└── tests/
    ├── DSPCore.LogicTests/ # Offline unit tests (no game launch needed)
    └── DSPCore.SmokeMod/   # Manual in-game & Nebula two-client verification plugin (excluded from release zips)
```

**Explicit Boundaries**:
- **Common UI scaffolding only**: `UI` provides reusable windows, controls, layouts, and cards—not mod-specific panels or player-convenience tools (such as RecipeFinder or FreeMechaCustom).
- **Soft multiplayer separation with conditional lazy loading**: The main `DSPCore.dll` assembly stays free of Nebula references; Nebula transport is isolated in `bridges/DSPCore.NebulaAdapter.bridge` inside the single `DSPModding-DSPCore` package and loaded only when Nebula is installed.
- **Zero `EntityData` field injection**: Keeps vanilla `entityPool[]` free of extra per-entity bytes and pointer-free for GC.
- **Automatic picker sizing**: Picker row/column counts are derived at runtime from registered `GridIndex` values rather than declared by mods. Fully rebuilt third-party picker surfaces that do not reuse vanilla pickers require dedicated adapters.

---

## Building, Testing & Packaging

### 1. Local Path Setup

Copy `DefaultPath.props.example` to `DefaultPath.props` (Git-ignored) and set your local game directory and BepInEx profile path.

### 2. Build & Offline Verification

```bash
# Build the full solution (expected: 0 Warning(s), 0 Error(s))
dotnet build DSPCore.sln

# Run the offline logic tests (on Windows PowerShell you can run dotnet run directly)
tests/run-logic-tests.sh
# dotnet run --project tests/DSPCore.LogicTests/DSPCore.LogicTests.csproj

# Runtime wiring and SmokeMod boundary guards
tests/verify-runtime-wiring.sh
tests/verify-smoke-mod.sh
powershell -NoProfile -File tests/verify-public-api.ps1
```

### 3. Thunderstore Packaging & Boundary Checks

Build Release first. The packager reads existing outputs and defaults to Release when the application argument is omitted.

```bash
dotnet build DSPCore.sln -c Release
dotnet run --project DSPCore.Packaging/DSPCore.Packaging.csproj -c Release -- Release
tests/verify-thunderstore-packages.sh
tests/verify-multiplayer-adapter-boundaries.sh
```

`DSPCore.Packaging` combines the text between `<!-- thunderstore:start -->` and `<!-- thunderstore:end -->` in each root README into a bilingual `README.md` for the package. Keep one pair of markers per file. Section links and relative document links in these excerpts point to the `main` branch on GitHub.

Outputs under `artifacts/thunderstore/`:
- `DSPModding-DSPCore-<version>.zip` (bundles `Preloader`, `DSPCore.dll`, and lazy-loaded `bridges/DSPCore.NebulaAdapter.bridge`; excludes `SmokeMod`)

### 4. In-Game & Two-Client Nebula Verification

For live UI checks or Nebula host/client packet verification, see [tests/DSPCore.SmokeMod/README.md](tests/DSPCore.SmokeMod/README.md) and the helper scripts (`tests/install-smoke-mod.sh`, `tests/verify-smoke-evidence.sh`, and `tests/*nebula*.sh`).
