# DSPCore

[简体中文](README.md) | **English**

**DSPCore** is a unified foundational framework for *Dyson Sphere Program* mods.  
Its core goal is to be **simpler, safer, and lighter than CommonAPI**—providing one cohesive standard for proto registration, build bars, UI/keybinds/options, saves, simulation lifecycles, and large-mod interoperability while coexisting cleanly with legacy libraries during the ecosystem transition.

| Item | Value |
| --- | --- |
| Thunderstore Package | `DSPModding-DSPCore` (single package containing `patchers/DSPCore.Preloader.dll`, `plugins/DSPCore/DSPCore.dll`, and lazy-loaded `plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge`) |
| Root Namespace | `DSPCore` |
| Target Framework | `.NET Framework 4.7.2` (`net472`) |

---

## Why DSPCore

- **One Dependency Instead of Five**: Consolidates proto registration, custom tabs/pickers, multi-row build bars, per-save & cross-save storage, keybinds/options UI, achievement policies, fatal error diagnostics, entity/planet/galaxy simulation, and optional multiplayer—eliminating scattered dependencies on CommonAPI, LDBTool, DSPModSave, and BuildBarTool.
- **Stable string IDs and three loading phases**. Items, recipes, technologies, tutorials, signals and models accept `modGuid:key`. `Data`, `DataUpdates` and `DataFinalFixes` support dependency ordering. New keys use hashing and linear probing. Later runs prefer valid assignments from `DSPCore/StableProtoIds.tsv`.
- **Low-Boilerplate Author Ergonomics**: Call `DspCore.Bind(this)` once in `Awake()` to reuse plugin GUID, asset root, assembly, and dedicated `.cfg`. Fluent builders (`CreateItem`, `CloneBuilding`, `CreateRecipe`, `CreateTech`) deep-clone models/prefabs, resolve cross-mod symbolic references, and invoke vanilla `Preload`/`Preload2` automatically.
- **Zero-DLL-Reference Cross-Mod Interop**: Services, named commands (RPC), and a lock-free, error-isolated topic event bus (`DspCore.Interop`) let large mods collaborate without hard assembly references.
- **Smooth Transition-Period Coexistence**: Players can run `CommonAPI`, `LDBTool`, `DSPModSave`, and `BuildBarTool` alongside DSPCore. Runtime coordination avoids tab/keybind/patch conflicts and defers overlapping fields when `CommonAPIPreloader.dll` is present.
- **Zero-Bloat Performance Architecture**: `DSPCore.Preloader` injects **zero fields into `EntityData`** (keeping vanilla `entityPool[]` zero-bloat and pointer-free for GC across 1M+ entities). Entity component lookup uses lock-free `O(1)` sparse per-planet tables allocated only on planets that have custom components, and per-frame UI/input/simulation hot paths are zero-allocation.

---

## For Players

### Installation

1. Install `DSPModding-DSPCore` via r2modman / Thunderstore.
2. For multiplayer, simply install Nebula as well; DSPCore automatically lazy-loads its bundled `DSPCore.NebulaAdapter.bridge` only when Nebula is present (zero load and zero dependency in single-player).

### Built-In Player Features

- **Native Options & Controls Integration**: Options explicitly opted in by mod authors appear in the dedicated **Mod Settings** tab inside the vanilla Options window (per-mod sidebar, checkboxes, text, numbers, dropdown enums, sliders, reset); rebindable mod hotkeys appear directly in the vanilla Controls page.
- **Dedicated Mod New-Game Settings Sub-Page**: When installed mods register new-game toggles, galaxy creation adds a single **Mod Start Options → Mod Options >>** entry row below sandbox mode; clicking it opens a scrollable full-screen sub-page grouped by mod display name, with `Esc` returning cleanly to galaxy creation.
- **Dynamic Icon Atlas Expansion**: When combined mods exceed the vanilla `25×25` (625-slot) `IconSet` limit, DSPCore dynamically expands the atlas to `32×32` / `40×40` / `50×50` / `64×64` (up to 4,096 slots) and patches 3D world shaders at runtime to eliminate atlas overflow warnings.
- **Multi-Row Build Bar & Hotkey Rebinding**: Supports row 2+ build bar slots. Hold the reassign key (default `LeftControl`) and click any slot to bind an item via the item picker; hold the clear key (default `LeftAlt`) while hovering a slot to clear it (both keys are rebindable in Controls). When no DSPCore BuildBar save exists yet, row-1 slots are imported once from `RebindBuildBar`'s `CustomBarBind.cfg`.
- **Achievements Preserved**: Vanilla abnormality checks are blocked so local and platform achievements stay available. Milky Way and leaderboard uploads are blocked only when an installed mod explicitly requests competitive-upload blocking.
- Choose how installed mods' stack and proliferator bonuses combine in the vanilla Options window's DSPCore tab. The choice applies immediately.
- **Player-Sortable Translation Fallback Order & Overrides**: Reorder missing-key fallback priority live inside **Mod Settings → DSPCore** (current game language always comes first; freely reorder `Mod Native Language`, all 8 official languages, and `Raw Key (Stop Fallback)` with Up/Down buttons). You can also override any translation key via `BepInEx/config/DSPCore/Locales/locale-<language>.tsv` (`key<Tab>text` per line).
- **Fatal Error Diagnostics**: Adds **Copy** and **Close** buttons to the vanilla fatal error window to copy a complete report (game state, recent exceptions, candidate mod matches, DSPCore declarations, and Harmony patch map).
- **Legacy Mod Compatibility**: Runs safely alongside `CommonAPI`, `LDBTool`, `DSPModSave`, and `BuildBarTool`.

### Config & Save Files

| Path | Purpose |
| --- | --- |
| `<SaveFolder>/<SaveName>.dspcore` | Per-save sidecar storing entity components, planet/galaxy systems, build-bar overrides, stable ID snapshot, and mod save data |
| `BepInEx/config/DSPCore/StableProtoIds.tsv` | Persistent mapping from string stable keys to runtime integer IDs |
| `BepInEx/config/DSPCore/GlobalSaves.dspcore` | Cross-save global storage (not rotated or deleted with individual game saves) |
| `BepInEx/config/DSPCore/keybinds.dat` | Player overrides for extended mod key bindings |
| `BepInEx/config/DSPCore/Locales/locale-*.tsv` | Optional player localization override files |

> **Sharing saves and blueprints across profiles** — Copy both the `.dsv` and its matching `.dspcore`. With managed protos active, `.dsv` includes their identities and player build bar overrides. DSPCore translates vanilla save references when IDs differ between computers. Private mod data stays in `.dspcore`. Missing or incompatible identities, a failed checksum or an unsupported conversion stop the load. Check the log for the affected mods and versions. Vanilla can read the retained buildings in shared blueprints. DSPCore restores mod content from a compressed delta. Vanilla-only data gets no extension.

---

## Quick Start for Mod Authors

### 1. New Mod Starter Template (Required vs. Recommended vs. Optional)

DSPCore separates **required conventions** from **opt-in capabilities** so new mods only write what they actually use:

| Level | Item | Purpose |
| --- | --- | --- |
| **Required** | `[BepInPlugin]` + `[BepInDependency(DSPCorePlugin.PluginGuid)]` | Declares your unique GUID and guarantees loading after `DSPCore` |
| **Required** | `var mod = DspCore.Bind(this);` | Binds your scoped `ModContext` (GUID, asset root, assembly, `.cfg`) in `Awake()`. All DSPCore registrations attach to `mod`—no `using (StartModLoad(...))` scope block is needed |
| **Recommended** | `mod.SetDisplayName(key)` + `xxx.Resource.dll` | All author APIs take **localization keys only**. Pack per-language JSON files (`Locale/zh-CN.json` … `ru-RU.json`) and PNG icons into a companion resource DLL (`MyMod.Resource.dll`) so your main DLL stays code-only and lightweight for other mods to reference. Falls back to plugin name / GUID if omitted |
| **Recommended (JSON)** | Reuse game-bundled `Newtonsoft.Json.dll` | DSP already ships `Newtonsoft.Json.dll` `13.0.2` (`AssemblyVersion=13.0.0.0`) under `DSPGAME_Data\Managed\`. Reference it with `<Private>false</Private>` or `ExcludeAssets="runtime"` and **never ship `Newtonsoft.Json.dll` in your Thunderstore ZIP**. Translation JSON loading uses DSPCore's built-in zero-dependency parser |
| **Recommended (by mod type)** | `mod.BlockCompetitiveUpload()` | Recommended for gameplay/balance/content mods: blocks Milky Way / leaderboard uploads while **keeping local and Steam achievements enabled**. Pure UI / utility mods can omit it |
| **Optional** | `mod.ClaimExclusiveDomain(...)` | For total-overhaul mods that conflict with other overhauls; surfaces a main-menu conflict alert |
| **Optional** | `OptionsSection` / `NewGameOptions` / `Data` / `SaveAuto` / `KeyBind` / `Multiplayer` | Enable only what you need; config entries write to `.cfg` silently by default and only appear in vanilla Mod Settings when opted in via `.ForSettingsPage()` or `.ShowInSettingsPage()` |

Minimal starter template (required items + recommended defaults; delete any optional block you do not need):

```csharp
using BepInEx;
using DSPCore;

// [Required] Declare plugin metadata and DSPCore dependency
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumModPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.example.quantum";
    public const string PluginName = "QuantumMod";
    public const string PluginVersion = "1.0.0";

    private void Awake()
    {
        // [Required] Bind scoped ModContext (perform all DSPCore registrations in Awake)
        var mod = DspCore.Bind(this);

        // [Recommended] Load 8-language flat JSON translations & PNG icons from companion QuantumMod.Resource.dll
        // Keeping the main DLL code-only makes cross-mod references minimal and clean
        var res = mod.LoadResourceAssembly("QuantumMod.Resource.dll");
        mod.Localization.LoadEmbeddedByLanguage("QuantumMod.Resource.Locale.", res, defaultLanguage: "en-US");
        mod.MountResourceAssembly(res, "QuantumMod.Resource.Sprites.", "Assets/quantum/");

        // [Recommended] Set display name localization key (falls back to PluginName / PluginGuid if omitted)
        mod.SetDisplayName("mod.quantum.title");

        // [Recommended for gameplay/content mods] Block Milky Way/leaderboard uploads while keeping achievements
        // Pure UI/helper mods can omit this call
        mod.BlockCompetitiveUpload();

        // [Optional] Config entries: saved to your mod's .cfg; add .ForSettingsPage() to show in vanilla Mod Settings
        var settings = mod.OptionsSection("General").ForSettingsPage();
        OptionEntry<int> speedMul = settings.BindIntRange("SpeedMultiplier", 4, "opt.speed_mul.title", 1, 10);

        // [Optional] New-game start options: grouped automatically inside the galaxy-select sub-page
        mod.NewGameOptions.Toggle("fastStart", "newgame.fast_start.title", "newgame.fast_start.tip", defaultValue: false);
        mod.OnNewGame(game =>
        {
            if (mod.NewGameOptions.IsEnabled("fastStart")) ApplyFastStart(game);
        });

        // Parameterized translation formatting without manual string.Format
        string status = "ui.speed.status".Translate(speedMul.Value);
    }
}
```

### 2. Adding Items, Buildings, Recipes & Techs with Fluent Builders

Continue inside `Awake()` with `mod.Data(...)` (all text arguments accept pure localization keys; DSPCore runs `Data` → `DataUpdates` → `DataFinalFixes` → `DataPostLoad` in topological order and batches LDB rebuilds automatically):

```csharp
// Custom tab (title key + virtual icon path or file)
TabSlot tab = mod.AddTab("quantum", "tab.quantum.title", "Assets/quantum/tab");

// Data phase: string stable keys, automatic safe IDs (< 12000), model cloning, and symbolic refs
mod.Data(data =>
{
    data.CreateItem("quantum-chip", nameKey: "item.quantum_chip.name")
        .Description("item.quantum_chip.desc")
        .StackSize(200)
        .Grid(tab, row: 1, index: 1)
        .Icon("Assets/quantum/chip");

    data.CloneBuilding("quantum-assembler", sourceItemId: 2305, nameKey: "item.quantum_assembler.name")
        .Grid(tab, row: 1, index: 2)
        .BuildBar(category: 3, row: 2, index: 1)
        .Icon("Assets/quantum/assembler")
        .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMul.Value);

    data.CreateRecipe("make-quantum-chip", ERecipeType.Assemble, timeSpend: 120, nameKey: "recipe.make_quantum_chip.name")
        .Input(1305, 1)                 // Vanilla item ID
        .Output("quantum-chip", 1)      // Local string stable key
        .Grid(tab, row: 1, index: 1);

    data.CreateTech("quantum-tech", nameKey: "tech.quantum_crafting.name")
        .Description("tech.quantum_crafting.desc", "tech.quantum_crafting.conclusion")
        .PreTech(1312)
        .Matrix(6004, 10)
        .UnlockRecipe("make-quantum-chip");
});
```

### 3. Zero-Reference Cross-Mod Integration

Large mods can reference each other's protos via `"modGuid:key"` in `DataUpdates` and communicate via `Interop` without hard DLL references:

```csharp
// Mod A: expose a command and publish an event
mod.RegisterCommand<int, int>("com.example.quantum:get-bonus", planetId => CalcBonus(planetId), "Query planet bonus");
Interop.Publish("com.example.quantum:reactor-overloaded", planetId);

// Mod B: integrate with Mod A without referencing Mod A's DLL
mod.DataUpdates(data =>
{
    if (data.TryResolveItemId("com.example.quantum:quantum-chip", out var chipId))
    {
        data.CreateRecipe("super-core", ERecipeType.Assemble, timeSpend: 180)
            .Input("com.example.quantum:quantum-chip", 2)
            .Output("super-core-item", 1);
    }
}, after: new[] { "com.example.quantum" });

mod.Subscribe<int>("com.example.quantum:reactor-overloaded", planetId => OnOverload(planetId));

if (Interop.TryInvoke<int, int>("com.example.quantum:get-bonus", planetId, out var bonus))
{
    // Apply bonus returned by Mod A
}
```

### 4. Auto-Save Collections, Entity Components & Blueprint Blocks

```csharp
private sealed class ModSaveState
{
    [CoreSaveField("charges")]
    public Dictionary<int, int> PlanetCharges { get; set; } = new();

    [CoreSaveField("unlocked_tags")]
    public HashSet<string> UnlockedTags { get; set; } = new();
}

// Automatically serializes primitives, arrays, List<T>, HashSet<T>, Dictionary<K,V>, and nested [CoreSaveField] types
var state = mod.SaveAuto<ModSaveState>(version: 1);

// Attach a managed component by item string key (zero EntityData bloat, lock-free O(1) lookup)
mod.ComponentForItem<QuantumAssemblerComponent>("com.example.quantum.assembler", "quantum-assembler");

// Blueprint copy/paste tagged block appended safely to BuildingParameters.parameters
mod.Blueprint(
    "com.example.quantum.mode",
    copy: (factory, entityId) => new[] { ReadMode(factory, entityId) },
    paste: (factory, entityId, data) => WriteMode(factory, entityId, data[0]));
```

> **Performance tip for large industrial mods**: If your mod spawns tens of thousands of custom machines in one galaxy, prefer registering a single `CorePlanetSystem` backed by your own compact `struct[]` pool rather than instantiating tens of thousands of individual managed `CoreFactoryComponent` objects.

---

## Capability Map & Documentation

Overhaul mods can declare [research matrices](DSPCore/Authoring/Content/Matrices/README-EN.md), [recipe power and overflow](DSPCore/Authoring/Content/Recipes/README-EN.md), [fixed vein IDs](DSPCore/Authoring/Content/Veins/README-EN.md), and [new-game options](DSPCore/Authoring/Interface/NewGame/README-EN.md). [Multi-product recipe views](DSPCore/Systems/Interface/RecipeSurfaces/README-EN.md) expand automatically. When a power node exceeds the original 2,048 connection slots, DSPCore grows and reuses the scratch array.

For shared mod infrastructure, see [embedded translations](DSPCore/Authoring/Foundation/Resources/README-EN.md), [named save blocks](DSPCore/Authoring/Simulation/Saves/README-EN.md), [pickers](DSPCore/Authoring/Interface/Pickers/README-EN.md), [paging and cards](DSPCore/Authoring/Interface/UI/README-EN.md), and [option metadata](DSPCore/Authoring/Interface/Options/README-EN.md).

All author-facing APIs live in `namespace DSPCore;`. Every capability directory includes a detailed `README-EN.md` / `README.md` and paired `Examples/` scenarios (`.cs` examples are documentation artifacts excluded from compilation).

### Foundation

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Core & Lifecycle | `DspCore.Bind(this)`, `Features`, `Modules`, `Lifecycle`, `Patches` | Scoped `ModContext`, topological feature/module init, lifecycle/save hooks, conditional patch platform | [Core](DSPCore/Authoring/Foundation/Core/README-EN.md) |
| Cross-Mod Interop | `Interop.RegisterCommand` / `TryInvoke` / `Subscribe` / `Publish` / `PublishService` | Zero-DLL-reference service registry, named RPC commands, and lock-free isolated event bus | [Interop](DSPCore/Authoring/Foundation/Interop/README-EN.md) |
| Resources & Localization | `ModResources.Pack(...)`, `mod.Text(...)`, `ModResources.Translate(...)` | Resource roots, virtual icon mounts, bilingual localization, and player TSV overrides | [Resources](DSPCore/Authoring/Foundation/Resources/README-EN.md) |
| Diagnostics | `Diagnostics.Warn(...)` / `Error(...)` | Post-`VFPreload` author declaration checks (IDs, GridIndex, tab icons, options, language pairs) | [Diagnostics](DSPCore/Authoring/Foundation/Diagnostics/README-EN.md) |
| Mod conflicts | `mod.ClaimExclusiveDomain(...)`, `Diagnostics.GetExclusiveDomainConflicts()` | Main menu alerts for exclusive claims, diagnostic reports for vanilla field writes and Harmony collisions | [Conflict governance](DSPCore/Authoring/Foundation/Diagnostics/README-EN.md#conflict-governance) |
| Errors & Reports | `Errors.ReportException(...)`, `Errors.BuildDiagnosticText(...)` | Fatal error Copy/Close buttons, planet/entity context reports, and Harmony patch map | [Errors](DSPCore/Authoring/Foundation/Errors/README-EN.md) |
| Achievements | `Achievements.BlockCompetitiveUpload(...)` | Keeps local/platform achievements working while aggregating competitive-upload blocking | [Achievements](DSPCore/Authoring/Foundation/Achievements/README-EN.md) |

### Content

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Fluent Builders | `data.CreateItem` / `CloneItem` / `CloneBuilding` / `CreateRecipe` / `CreateTech` | String stable IDs, deferred symbolic resolution, building+model cloning, automatic derived cache rebuilds | [Builders](DSPCore/Authoring/Content/Builders/README-EN.md) |
| Data Phases | `ProtoRegistration.Data` / `DataUpdates` / `DataFinalFixes` | Factorio-style 3-phase callbacks with `after`/`before` topological ordering | [DataPhases](DSPCore/Authoring/Content/DataPhases/README-EN.md) |
| Proto Access | `data.FindItem` / `FindRecipe` / `FindTech` / `TryResolveItemId` | Phase-aware lookup and mutation by integer ID or cross-mod `"modGuid:key"` | [ProtoAccess](DSPCore/Authoring/Content/ProtoAccess/README-EN.md) |
| Proto Registration | `ProtoRegistration`, `ProtoStableId` | Low-level registration, `< 12000` safe ID allocation, and alias migration | [ProtoRegistration](DSPCore/Authoring/Content/ProtoRegistration/README-EN.md) |
| Items / Recipes / Techs / Tutorials | `ItemProto` / `RecipeProto` / `TechProto` / `TutorialProto` extensions | Object-centric chaining helpers for `GridIndex`, icons, and direct registration | [Items](DSPCore/Authoring/Content/Items/README-EN.md) · [Recipes](DSPCore/Authoring/Content/Recipes/README-EN.md) · [Techs](DSPCore/Authoring/Content/Techs/README-EN.md) · [Tutorials](DSPCore/Authoring/Content/Tutorials/README-EN.md) |
| Game Enums | `GameEnums.RegisterRecipeType` / `RegisterItemType`, `SetCustomItemType` | Cross-planet-safe custom recipe type filtering and reserved custom item type slot | [GameEnums](DSPCore/Authoring/Content/GameEnums/README-EN.md) |
| Models & Prefabs | `ModelProto.CloneAsModel(...)`, `Models.CloneModel(...)` | Deep-cloned `ModelProto`/`PrefabDesc` array fields with `modelArray` and `PrefabDescByModelIndex` rebuild | [Models](DSPCore/Authoring/Content/Models/README-EN.md) |
| Icons | `mod.MountResourceAssembly`, `MountAssetBundle`, `MountIconDirectory`, `Icons.FromAssemblyFile` | Virtual paths for resource DLLs, AssetBundles, and PNG directories, plus direct icon binding from builders | [Icons](DSPCore/Authoring/Content/Icons/README-EN.md) |

### Simulation

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Entity Components | `Components.Register<T>`, `mod.ComponentForItem<T>`, `Components.TryGet<T>` | Entity lifecycle hooks, lock-free `O(1)` sparse lookup, zero `EntityData` bloat, and `.dspcore` saves | [Components](DSPCore/Authoring/Simulation/Components/README-EN.md) |
| Planet Systems | `PlanetSystems.Register<T>`, `mod.PlanetSystem<T>` | Per-`PlanetFactory` draw/power/factory ticks and deferred state restoration | [Planets](DSPCore/Authoring/Simulation/Planets/README-EN.md) |
| Star & Galaxy Systems | `GalaxySystems.RegisterStar<T>` / `RegisterGalaxy<T>` | Star-level and galaxy-level simulation lifecycles and persistence | [Galaxy](DSPCore/Authoring/Simulation/Galaxy/README-EN.md) |
| Blueprint Parameters | `Blueprints.Register(...)`, `mod.Blueprint(...)` | Appended tagged parameter blocks preserved across copy, blueprints, paste, and prebuild apply | [Blueprints](DSPCore/Authoring/Simulation/Blueprints/README-EN.md) |
| Stack Modifiers | `Stacks.Register(...)`, `mod.StackModifier(...)` | Separate slot capacity for player inventory, storage boxes, and delivery package | [Stacks](DSPCore/Authoring/Simulation/Stacks/README-EN.md) |
| Proliferator Modifiers | `Proliferators.Register(...)`, `RegisterRange(...)` | Extra product, speed, and power modifiers by spray level | [Proliferators](DSPCore/Authoring/Simulation/Proliferators/README-EN.md) |
| Production rates | `mod.RegisterProductionProvider(...)`, `Production.GetProcesses()`, `Production.EvaluateSafe(...)` | Net flows, power and optional controls per machine for calculators and exporters across vanilla and custom processes | [Production](DSPCore/Authoring/Simulation/Production/README-EN.md) |
| Combat hooks | `CombatHooks.Register(...)` | Host-side damage, zero HP and reload callbacks | [Combat](DSPCore/Authoring/Simulation/Combat/README-EN.md) |
| Stellar megastructures | `MegaStructures.Register(...)`, `MegaStructures.RequestAssign(...)` | Assign types per star and share receiver, editor, save and multiplayer handling | [MegaStructures](DSPCore/Authoring/Simulation/MegaStructures/README-EN.md) |
| Stellar rendering | `StellarVirtualMapping`, `VirtualMappedMesh.Draw(...)` | Map vertices relative to the camera to preserve depth ordering with Dyson shells | [Per-vertex mapping](DSPCore/Authoring/Simulation/MegaStructures/README-EN.md#per-vertex-mapping) |
| Virtual factory statistics | `VirtualStats.Register(...)`, `VirtualStats.TryGetFactoryStat(...)` | Include orbital production and research in vanilla statistics, charts and tips | [Statistics](DSPCore/Authoring/Simulation/Statistics/README-EN.md) |
| Logistics ships | `Logistics.RegisterShipModifier(...)`, `Logistics.RegisterTripEnergyModifier(...)` | Compose per-ship sail and warp speeds and adjust trip energy costs | [Logistics](DSPCore/Authoring/Simulation/Logistics/README-EN.md) |
| Custom Veins & Planet Themes | `mod.AddVein(...)`, `mod.ModifyPlanetTheme(...)`, `theme.SetVeinDistribution(...)` | Contiguous custom vein IDs (15..63), auto tinting, and planet theme distribution resizing | [Veins](DSPCore/Authoring/Content/Veins/README-EN.md) / [PlanetThemes](DSPCore/Authoring/Content/PlanetThemes/README-EN.md) |
| Saves & Global Saves | `Saves.Auto<T>`, `Saves.GlobalAuto<T>`, `Saves.Register`, `SaveBlockFormat` | `.dspcore` sidecars, collection/nested auto-serialization, and cross-save `GlobalSaves.dspcore` | [Saves](DSPCore/Authoring/Simulation/Saves/README-EN.md) |

### Interface

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Custom Tabs | `Tabs.AddTab(...)`, `mod.AddTab(...)` | Allocates `TabSlot` and projects tabs to item, recipe, replicator, signal, and tag-icon pickers | [Tabs](DSPCore/Authoring/Interface/Tabs/README-EN.md) |
| Picker Surfaces | `Pickers.Open(...)` | Live filtering, duplicate `GridIndex` fallback, and dynamic row/column expansion | [Pickers](DSPCore/Authoring/Interface/Pickers/README-EN.md) |
| Multi-Row Build Bar | `ItemProto.SetBuildBar(...)`, `BuildBar.BindQuickBar(...)` | Explicit conflict policies, row 2+ buttons, player hotkey overrides, and `RebindBuildBar` import | [BuildBar](DSPCore/Authoring/Interface/BuildBar/README-EN.md) |
| Key Binds | `KeyBinds.Register(...)`, `mod.KeyBind(...)` | Modifier key polling, vanilla `BuiltinKey` Controls-page injection, and `keybinds.dat` persistence | [KeyBinds](DSPCore/Authoring/Interface/KeyBinds/README-EN.md) |
| Options | `mod.OptionsSection(...)`, `.ForSettingsPage()`, `BindBool` / `BindIntRange` / `OptionEntry<T>` | Reactive config entries, per-mod `.cfg`, opt-in vanilla Options Mod Settings tab, and snapshot import/export | [Options](DSPCore/Authoring/Interface/Options/README-EN.md) |
| New Game Options | `mod.NewGameOptions.Toggle(...)`, `mod.OnNewGame(...)` | Single galaxy-select entry button + scrollable per-mod sub-page, independent toggles, and new-game callbacks | [NewGame](DSPCore/Authoring/Interface/NewGame/README-EN.md) |
| Common UI Framework | `UiWindowManager`, `UiWindow`, controls, grid & card scaffolds | Reusable window lifecycle, controls, declarative grid layout, and scaffolds (no business panels) | [UI](DSPCore/Authoring/Interface/UI/README-EN.md) |

### Multiplayer

| Capability | Recommended Entry Points | Overview | Docs |
| --- | --- | --- | --- |
| Optional Multiplayer Bridge | `Multiplayer.RegisterPacket` / `RegisterHostRelay` / `RegisterPlanetData` | Zero Nebula reference in main package; real transport activates via `DSPCore.NebulaAdapter` | [Multiplayer](DSPCore/Authoring/Multiplayer/README-EN.md) |

---

## Coexistence & Legacy Migration

During the transition period, players can keep legacy libraries enabled alongside DSPCore; new and migrated mods should target DSPCore's native API directly:

| Legacy Library | Runtime Coexistence | Recommended DSPCore API |
| --- | --- | --- |
| `CommonAPI` | Coordinates external `TabSystem` slots/offsets, `CustomKeyBindSystem` max key IDs, `CommonAPIPreloader.dll` field deferral, and patch ordering | `ModContext`, `Builders`, `Tabs`, `KeyBinds`, `GameEnums`, `Components`, `PlanetSystems` |
| `LDBTool` | `VFPreload` phase patches run after `LDBTool` and rebuild derived caches safely | `ProtoRegistration.Data` / `DataUpdates` / `DataFinalFixes` & fluent builders |
| `DSPModSave` | Separate `.dspcore` sidecar plus bridging for legacy `.moddsv` migration imports | `Saves.Auto<TState>`, `Saves.GlobalAuto<TState>`, `Saves.Register` |
| `BuildBarTool` | `UIBuildMenu.StaticLoad` patch runs after `BuildBarTool` while preserving author defaults and player overrides | `ItemProto.SetBuildBar(...)`, `BuildBar.BindQuickBarWithResult(...)` |
| `RebindBuildBar` | Imports row-1 `BuildBarBinds` from `CustomBarBind.cfg` when no DSPCore BuildBar save exists; does not take over its UI | Players can use DSPCore's built-in build-bar hotkeys directly |

> Runtime takeover policies in `DSPCore/Compatibility/Takeover/` are **disabled by default** and report their status in error diagnostics.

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
```

### 3. Thunderstore Packaging & Boundary Checks

Run `dotnet build DSPCore.sln` first because the packager packages existing DLL outputs:

```bash
dotnet run --project DSPCore.Packaging/DSPCore.Packaging.csproj
tests/verify-thunderstore-packages.sh
tests/verify-multiplayer-adapter-boundaries.sh
```

Outputs under `artifacts/thunderstore/`:
- `DSPModding-DSPCore-<version>.zip` (bundles `Preloader`, `DSPCore.dll`, and lazy-loaded `bridges/DSPCore.NebulaAdapter.bridge`; excludes `SmokeMod`)

### 4. In-Game & Two-Client Nebula Verification

For live UI checks or Nebula host/client packet verification, see [tests/DSPCore.SmokeMod/README.md](tests/DSPCore.SmokeMod/README.md) and the helper scripts (`tests/install-smoke-mod.sh`, `tests/verify-smoke-evidence.sh`, and `tests/*nebula*.sh`).
