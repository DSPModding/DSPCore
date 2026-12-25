#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

require() {
    local pattern="$1"
    local file="$2"
    local message="$3"

    if ! grep -qF "$pattern" "$repo_root/$file"; then
        echo "$message" >&2
        echo "Missing pattern: $pattern" >&2
        echo "File: $file" >&2
        exit 1
    fi
}

require_regex() {
    local pattern="$1"
    local file="$2"
    local message="$3"

    if ! grep -Eq "$pattern" "$repo_root/$file"; then
        echo "$message" >&2
        echo "Missing regex: $pattern" >&2
        echo "File: $file" >&2
        exit 1
    fi
}

plugin="DSPCore/Systems/Foundation/Lifecycle/DSPCorePlugin.cs"
for patch in PowerNodeCapacityPatches RecipeProjectionPatches RecipeSlotRuntimePatches MatrixRuntimePatches UILabWindowMatrixPatches NewGamePatches MultiProductRuntimePatches VeinRuntimePatches PickerRuntimePatches; do
    require "harmony.PatchAll(typeof($patch));" "$plugin" "Install $patch during startup."
done
require 'RecipeProjectionRuntime.Rebuild' 'DSPCore/Systems/Content/ProtoPipeline/ProtoRegistrationRuntime.cs' 'Build recipe tables after ID allocation.'
for hook in PickerSessionRuntime.Tick OverlayPortalRuntime.OnComboBoxStateChanged OverlayPortalRuntime.OnComboBoxDisabled OverlayPortalRuntime.BringTooltipToTop PickerSessionRuntime.OnPickerClosed PickerSessionRuntime.ApplyInitialTab; do
    require "$hook" 'DSPCore/Systems/Interface/PickerSurfaces/PickerRuntime.cs' "Wire $hook to the vanilla UI."
done
require 'ref int[] ___tmp_state' 'DSPCore/Systems/Simulation/Power/PowerNodeCapacityPatches.cs' 'Use the original power scratch buffer.'
require 'RunNewGameCallbacks(game, demo, !string.IsNullOrEmpty(DSPGame.LoadFile)' 'DSPCore/Systems/Interface/NewGame/NewGameRuntime.cs' 'Exclude demos and loaded saves from new-game callbacks.'
require 'TryAddItemToPackage(itemId, count, 0, false' 'DSPCore/Systems/Interface/RecipeSurfaces/MultiProductRuntime.cs' 'Transfer the whole stack using vanilla overflow handling.'
require 'harmony.PatchAll(typeof(CombatPatches))' "$plugin" 'Register the host combat bridge.'
require 'ContentPresentationRuntime.OnFirstRegistration(() => harmony.PatchAll(typeof(ContentPresentationPatches)))' "$plugin" 'Install custom tech and item callbacks on demand.'
require 'typeof(UIRoot), "EscapeInputLogic"' 'DSPCore/Systems/Interface/UiRuntime/UiWindowRuntimePatches.cs' 'Handle modal Escape before child window updates.'
require 'nameof(DSPGame.StartDemoGame)' 'DSPCore/Systems/Foundation/Diagnostics/ConflictAlertRuntime.cs' 'Check playable demos before leaving the menu.'
require 'UiResearchResultDialogRuntime.Tick();' 'DSPCore/Systems/Interface/UiRuntime/UiWindowRuntimePatches.cs' 'Restore vanilla research titles.'
require "OptionRuntime.Initialize(Config);" "$plugin" "DSPCorePlugin must bind options during Awake."
require "MultiplayerRuntime.Initialize();" "$plugin" "DSPCorePlugin must initialize multiplayer soft detection."
require "ErrorRuntime.Initialize();" "$plugin" "DSPCorePlugin must subscribe error logging."
require "harmony.PatchAll(typeof(ConflictAlertRuntime));" "$plugin" "DSPCorePlugin must install the exclusive domain alert."
conflicts="DSPCore/Systems/Foundation/Diagnostics/ConflictAlertRuntime.cs"
require 'HarmonyPatch(typeof(UIMainMenu), "_OnOpen")' "$conflicts" "Exclusive domain alerts must run on main menu open."
require 'if (Application.isBatchMode) return;' "$conflicts" "Dedicated servers must skip the conflict dialog."
require 'HarmonyConflictAudit.Scan()' 'DSPCore/Systems/Foundation/Diagnostics/DiagnosticRuntime.cs' 'Post-load diagnostics must scan Harmony patches.'
require "BuildBarRuntime.Initialize();" "$plugin" "DSPCorePlugin must initialize build bar save handling."
require "EntityLifecycleRuntime.Initialize();" "$plugin" "DSPCorePlugin must initialize entity lifecycle saves."
require "PlanetLifecycleRuntime.Initialize();" "$plugin" "DSPCorePlugin must initialize planet lifecycle saves."
require "GalaxyLifecycleRuntime.Initialize();" "$plugin" "DSPCorePlugin must initialize galaxy lifecycle saves."
require "GlobalSaveRuntime.BindGameThread();" "$plugin" "DSPCorePlugin must bind the global data thread."
require "LocalizationRuntime.Initialize();" "$plugin" "DSPCorePlugin must load locale overrides."
require "harmony.PatchAll(typeof(ProtoRegistrationRuntimePatches));" "$plugin" "Proto registration patches must be wired."
require "harmony.PatchAll(typeof(TechPagePatches));" "$plugin" "Tech tree page patches must be installed."
require 'TechPageRuntime.OnFirstPredicate(() => harmony.PatchAll(typeof(TechVisibilityPatch)));' "$plugin" "Only install visibility overrides on demand."
tech="DSPCore/Systems/Content/ProtoPipeline/TechPagePatches.cs"
require 'typeof(TechProto), nameof(TechProto.page), MethodType.Getter' "$tech" "TechProto.page must honor page overrides."
require 'typeof(UITechTree), nameof(UITechTree.OnPageChanged)' "$tech" "Switching pages must use the same lookup."
for hook in _OnOpen _OnUpdate _OnLateUpdate; do
    require "typeof(UITechTree), \"$hook\"" "$tech" "Missing tech tree page hook $hook."
done
for picker in UISignalPicker UISignalTagPicker; do
    require "typeof($picker), \"RefreshIcons\"" "$tech" "Missing signal page hook for $picker."
done
require 'typeof(GD_GroupUpgrade), "CheckUpgradeTech"' "$tech" "Upgrade goals must use the tech page."
require 'typeof(UITechNode), nameof(UITechNode.DetermineTechVisible)' "$tech" "Missing node visibility hook."
pipeline="DSPCore/Systems/Content/ProtoPipeline/ProtoRegistrationRuntime.cs"
require 'RunCacheStep("Tech pages", TechPageRuntime.Rebuild);' "$pipeline" "Rebuild page slots after assigning runtime IDs."
require 'RunCacheStep("Tech dependencies", RebuildTechDependencies);' "$pipeline" "Existing techs need refreshed dependency caches."
require "harmony.PatchAll(typeof(VirtualIconRuntimePatches));" "$plugin" "Virtual icon resource loads must be patched during Awake."
require "StackRuntime.Initialize();" "$plugin" "Stack modifiers must bind the player aggregation option during Awake."
require "ProliferatorRuntime.Initialize();" "$plugin" "Proliferator modifiers must capture Cargo tables and bind the aggregation option during Awake."
require "VirtualStatsRuntime.Initialize();" "$plugin" "Register the virtual stats save handler before dynamic sources load."
for patch in LogisticsRuntimePatches MegaAmmoPatches MegaEnergyPatches ReceiverPatches MegaStructureUi VirtualStatsPatches VirtualStatsPatches.Production VirtualStatsView VirtualStatsView.Projection; do
    require "harmony.PatchAll(typeof($patch));" "$plugin" "Missing simulation patch $patch."
done
require "StackRuntimePatches.Install(harmony);" "$plugin" "Stack capacity routing must be patched during Awake."
require "harmony.PatchAll(typeof(BuildBarRuntimePatches));" "$plugin" "Build bar runtime patches must be wired."
require "harmony.PatchAll(typeof(ProfilerRuntimePatches));" "$plugin" "CPU profiling must follow vanilla statistics."
require "harmony.PatchAll(typeof(PickerSurfaceUpgrade));" "$plugin" "Replicator and loot grids must be wired."
require "TabRuntime.AttachToLootFilter(__instance);" "DSPCore/Systems/Interface/TabProjection/TabRuntime.cs" "Loot filter needs custom tabs."
require "MultiplayerRuntime.ClearPlanetLoads();" "DSPCore/Systems/Simulation/SaveBridge/SaveRuntime.cs" "Destroying game data must clear pending planet responses."
require "harmony.PatchAll(typeof(PickerRuntimePatches));" "$plugin" "Picker runtime patches must be wired."
require "harmony.PatchAll(typeof(OptionPageRuntimePatches));" "$plugin" "Options page patches must be wired."
require "harmony.PatchAll(typeof(KeyBindRuntimePatches));" "$plugin" "Key bind runtime patches must be wired."
require "harmony.PatchAll(typeof(EntityLifecycleRuntimePatches));" "$plugin" "Entity lifecycle patches must be wired."
require "harmony.PatchAll(typeof(PlanetLifecycleRuntimePatches));" "$plugin" "Planet lifecycle patches must be wired."
require "harmony.PatchAll(typeof(BuildingParameterRuntimePatches));" "$plugin" "Blueprint parameter patches must be wired."
require "harmony.PatchAll(typeof(GalaxyLifecycleRuntimePatches));" "$plugin" "Galaxy lifecycle patches must be wired."
require "PatchRuntime.ApplyRegisteredPatches(harmony);" "$plugin" "Author patch platform must be applied after Harmony is ready."

options_page="DSPCore/Systems/Interface/Options/OptionPageRuntime.cs"
require "private const string TabObjectName = \"dspcore-option-tab\";" "$options_page" "DSPCore options must add a tab inside the vanilla option window."
require "private const string PageObjectName = \"dspcore-option-page\";" "$options_page" "DSPCore options must render inside the vanilla option window."
require "[HarmonyPatch(typeof(UIOptionWindow), \"_OnCreate\")]" "$options_page" "DSPCore option page must be prepared with the vanilla option window."
require "[HarmonyPatch(typeof(UIOptionWindow), \"_OnOpen\")]" "$options_page" "DSPCore option page must be restored when the vanilla option window opens."
require "[HarmonyPatch(typeof(UIOptionWindow), \"OnTabButtonClick\")]" "$options_page" "Vanilla tab clicks must hide the DSPCore option page."
require "OptionPageRuntime.SaveOptions(__instance);" "$options_page" "DSPCore option page must apply pending values with the vanilla apply button."
require "OptionPageRuntime.DiscardOptions(__instance);" "$options_page" "DSPCore option page must discard pending values with the vanilla cancel button."
require "option.Kind != OptionValueKind.KeyBinding" "$options_page" "Key binds must be excluded from DSPCore option controls and handled by the vanilla key page."
options_rows="DSPCore/Systems/Interface/Options/OptionRows.cs"
require 'new OptionRows(' "$options_page" 'Settings must retain a row renderer across value changes.'
require 'new OptionRows(' 'DSPCore/Authoring/Interface/UI/Foundation/Window/UiOptionPanelWindow.cs' 'Independent panels must share the row renderer.'
require 'Ui.InputField(' "$options_rows" 'Text options must release input focus on commit.'
require "UiComboBox.CreateComboBox" "$options_rows" "Option page must render enum controls."
require "UiSlider.CreateSlider" "$options_rows" "Option page must render range controls."
require "UiCheckBox.CreateCheckBox" "$options_rows" "Option page must render bool controls."

require 'OptionPageRuntime.ReleaseRoot(__instance);' "$options_page" 'Destroying the options host must release pending changes.'
require 'nameof(PlanetFactory.UpgradeEntityWithComponents)' 'DSPCore/Systems/Simulation/EntityLifecycle/EntityLifecycleRuntime.cs' 'In-place upgrades must reconcile entity components.'
require 'UiInputField.HasInputFocus()' 'DSPCore/Systems/Interface/KeyBindProjection/KeyBindRuntime.cs' 'Typing must suppress gameplay callbacks.'
require '"OnPlayerInspecteeChange"' 'DSPCore/Systems/Interface/UiRuntime/UiWindowRuntimePatches.cs' 'Building window registrations must observe inspected entities.'
keybind="DSPCore/Systems/Interface/KeyBindProjection/KeyBindRuntime.cs"
require "DSPGame.key.builtinKeys = keys.ToArray();" "$keybind" "Key binds must inject custom BuiltinKey entries for the vanilla key page."
require "private const int VanillaKeyLimit = 256;" "$keybind" "Key bind runtime must keep the vanilla key id boundary explicit."
require "private const int OverrideKeyCapacity = 512;" "$keybind" "Key bind runtime must extend override key storage."
require "SaveCustomKeys();" "$keybind" "Custom key overrides must be saved outside vanilla options.xml."
require "EnsureOptionWindowKeyEntries(UIOptionWindow window)" "$keybind" "Late key registrations must add missing vanilla key-page entries."
require "window.CreateKeyEntry(i, builtinKeys[i])" "$keybind" "Missing vanilla key-page entries must reuse the vanilla UIKeyEntry factory."
require "[HarmonyPatch(typeof(GameOption), nameof(GameOption.InitKeys))]" "$keybind" "Key bind runtime must extend GameOption key initialization."
require "[HarmonyPatch(typeof(GameOption), nameof(GameOption.ExportXML))]" "$keybind" "Key bind runtime must avoid exporting custom key ids into vanilla XML."

if [[ -e "$repo_root/DSPCore/Systems/Interface/Options/OptionsWindow.cs" ]]; then
    echo "DSPCore must not keep the old self-owned OptionsWindow." >&2
    exit 1
fi

if [[ -e "$repo_root/DSPCore/Systems/Interface/Options/GlobalSavesWindow.cs" ]]; then
    echo "GlobalSaves must not expose a player-facing window." >&2
    exit 1
fi

global_save="DSPCore/Systems/Simulation/SaveBridge/GlobalSaveRuntime.cs"
require '"GlobalData", owner + ".dspcore"' "$global_save" "Keep global data per owner."
require 'SaveRuntime.WriteAtomically' "$global_save" "Global data writes must be atomic."
require '"GlobalSaves.dspcore"' "$global_save" "Keep legacy global data readable."

buildbar="DSPCore/Systems/Interface/QuickBarProjection/BuildBarRuntime.cs"
require "DspCore.Saves.Register(\"DSPCore.BuildBar\", new BuildBarSaveHandler(), CoreLoadOrder.Postload);" "$buildbar" "BuildBar player overrides must be saved through DSPCore saves."
require "ReassignBuildBar" "$buildbar" "BuildBar player rebinding must use the vanilla build bar interaction key."
require "ClearBuildBar" "$buildbar" "BuildBar player clearing must use the vanilla build bar interaction key."
require "DspCore.Pickers.Enqueue(() => new PickerSelection<ItemProto>(" "$buildbar" "BuildBar hotkey rebinding must select items through the picker surface."
require "SetPlayerOverrideAndRefresh(slot, item.ID)" "$buildbar" "BuildBar hotkey selection must write player overrides."
require "SetPlayerOverrideAndRefresh(slot, 0)" "$buildbar" "BuildBar hotkey interaction must support explicit empty slots."
require "DspCore.BuildBar.ClearPlayerOverride(slot)" "$buildbar" "BuildBar runtime must support returning to author defaults."
require "DspCore.BuildBar.GetPlayerOverrides()" "$buildbar" "BuildBar runtime must apply player overrides."
require "DspCore.BuildBar.GetEffectiveBindings()" "$buildbar" "BuildBar runtime must use author defaults overlaid with player overrides."
require "EnsureExtendedRows(__instance);" "$buildbar" "BuildBar row > 1 UI buttons must be created when the build menu opens."
require "RefreshExtendedRows(__instance);" "$buildbar" "BuildBar row > 1 UI buttons must refresh on open/update."
require "[HarmonyPatch(typeof(UIBuildMenu), nameof(UIBuildMenu.StaticLoad))]" "$buildbar" "BuildBar must patch vanilla static loading."
require "[HarmonyPatch(typeof(UIBuildMenu), \"_OnOpen\")]" "$buildbar" "BuildBar must patch menu open."
require "[HarmonyPatch(typeof(UIBuildMenu), \"_OnUpdate\")]" "$buildbar" "BuildBar must patch menu update."
require "ImportRebindBuildBarConfig();" "DSPCore/Systems/Simulation/SaveBridge/BuildBarSave.cs" "BuildBar must keep the one-time RebindBuildBar import path."
if [[ -e "$repo_root/DSPCore/Systems/Interface/QuickBarProjection/BuildBarOverrideWindow.cs" ]]; then
    echo "BuildBar must not keep the old self-owned override editor window." >&2
    exit 1
fi

picker="DSPCore/Systems/Interface/PickerSurfaces/PickerRuntime.cs"
for surface in UIItemPicker UIRecipePicker UISignalPicker UISignalTagPicker; do
    require "[HarmonyPatch(typeof($surface), \"RefreshIcons\")]" "$picker" "$surface must patch RefreshIcons."
    require "[HarmonyPatch(typeof($surface), \"SetMaterialProps\")]" "$picker" "$surface must patch SetMaterialProps."
    require "[HarmonyPatch(typeof($surface), \"TestMouseIndex\")]" "$picker" "$surface must patch TestMouseIndex."
    require "[HarmonyPatch(typeof($surface), \"_OnUpdate\")]" "$picker" "$surface must patch _OnUpdate."
done
require "[HarmonyPatch(typeof(UIItemPicker), \"_OnClose\")]" "$picker" "Item picker must clear active requests on close."
require "[HarmonyPatch(typeof(UIRecipePicker), \"_OnClose\")]" "$picker" "Recipe picker must clear active requests on close."
require "[HarmonyPatch(typeof(UISignalPicker), \"_OnClose\")]" "$picker" "Signal picker must clear active requests on close."
require "EnsureItemPickerCapacity(picker, layout.Metrics.Capacity" "$picker" "Item picker must expand backing arrays for dynamic layout."
require "EnsureRecipePickerCapacity(picker, layout.Metrics.Capacity" "$picker" "Recipe picker must expand backing arrays for dynamic layout."
require "EnsureSignalPickerCapacity(picker, layout.Metrics.Capacity" "$picker" "Signal picker must expand backing arrays for dynamic layout."
require "EnsureSignalTagPickerCapacity(picker, layout.Metrics.Capacity" "$picker" "Signal tag picker must expand backing arrays for dynamic layout."
require "PickerRuntime.ReplaceUpdateColumnConstants(instructions)" "$picker" "Picker update loops must use runtime column counts."
require "PickerRuntime.ReplaceSignalTagUpdateGridConstants(instructions)" "$picker" "Signal tag picker update must use runtime row and column counts."

error_runtime="DSPCore/Systems/Foundation/ErrorWindow/ErrorRuntime.cs"
require "Application.logMessageReceivedThreaded += OnLogMessageReceivedThreaded;" "$error_runtime" "Error runtime must subscribe Unity log events."
require "EnsureButton(tip, \"DSPCoreCopyButton\", \"复制\", \"Copy\"" "$error_runtime" "Fatal window must expose a copy button."
require "EnsureButton(tip, \"DSPCoreCloseButton\", \"关闭\", \"Close\"" "$error_runtime" "Fatal window must expose a close button."
require "GUIUtility.systemCopyBuffer = BuildFatalWindowDiagnosticText(tip)" "$error_runtime" "Fatal copy button must write diagnostic text to clipboard."
require "[HarmonyPatch(typeof(UIFatalErrorTip), nameof(UIFatalErrorTip.ShowError))]" "$error_runtime" "Fatal error window must be patched on ShowError."
require "[HarmonyPatch(typeof(UIFatalErrorTip), nameof(UIFatalErrorTip.ShowAssertionFailed))]" "$error_runtime" "Fatal error window must be patched on assertions."
require "[HarmonyPatch(typeof(UIFatalErrorTip), \"_OnOpen\")]" "$error_runtime" "Fatal error window must restore buttons when opened."

entity="DSPCore/Systems/Simulation/EntityLifecycle/EntityLifecycleRuntime.cs"
require "DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);" "$entity" "Entity lifecycle state must be saved through DSPCore saves."
require_regex '\[HarmonyPatch\(typeof\(PlanetFactory\), nameof\(PlanetFactory\.CreateEntityLogicComponents\)\)\]' "$entity" "Entity components must attach after vanilla logic components are created."
require_regex '\[HarmonyPatch\(typeof\(PlanetFactory\), nameof\(PlanetFactory\.RemoveEntityWithComponents\)\)\]' "$entity" "Entity components must be removed before vanilla entity removal."
require_regex '\[HarmonyPatch\(typeof\(GameData\), nameof\(GameData\.GetOrCreateFactory\)\)\]' "$entity" "Entity pending state must apply when factories load."
require_regex '\[HarmonyPatch\(typeof\(PowerSystem\), nameof\(PowerSystem\.GameTick\)\)\]' "$entity" "Entity components must receive power ticks."
require_regex '\[HarmonyPatch\(typeof\(FactorySystem\), nameof\(FactorySystem\.GameTick\)\)\]' "$entity" "Entity components must receive factory ticks."
require_regex '\[HarmonyPatch\(typeof\(FactorySystem\), nameof\(FactorySystem\.GameTickLabOutputToNext\)\)\]' "$entity" "Entity components must receive post factory ticks."

planet="DSPCore/Systems/Simulation/PlanetLifecycle/PlanetLifecycleRuntime.cs"
require "DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);" "$planet" "Planet systems must be saved through DSPCore saves."
require_regex '\[HarmonyPatch\(typeof\(GameData\), nameof\(GameData\.GetOrCreateFactory\)\)\]' "$planet" "Planet systems must initialize when factories load."
require "[HarmonyPatch(typeof(FactoryModel), \"OnCameraPostRender\")]" "$planet" "Planet systems must receive draw updates."
require_regex '\[HarmonyPatch\(typeof\(PowerSystem\), nameof\(PowerSystem\.GameTick\)\)\]' "$planet" "Planet systems must receive power ticks."
require_regex '\[HarmonyPatch\(typeof\(FactorySystem\), nameof\(FactorySystem\.GameTick\)\)\]' "$planet" "Planet systems must receive factory ticks."
require_regex '\[HarmonyPatch\(typeof\(FactorySystem\), nameof\(FactorySystem\.GameTickLabOutputToNext\)\)\]' "$planet" "Planet systems must receive post factory ticks."

galaxy="DSPCore/Systems/Simulation/GalaxyLifecycle/GalaxyLifecycleRuntime.cs"
require "DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);" "$galaxy" "Galaxy systems must be saved through DSPCore saves."
require "class SaveHandler : INewGameSystemHandler" "$galaxy" "Galaxy systems must initialize after mod resets on successful new games."
require_regex '\[HarmonyPatch\(typeof\(SpaceSector\), nameof\(SpaceSector\.GameTick\)\)\]' "$galaxy" "Galaxy systems must tick with the space sector."

blueprints="DSPCore/Systems/Simulation/BlueprintParameters/BuildingParameterRuntime.cs"
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.CopyFromFactoryObject\)\)\]' "$blueprints" "Blueprint blocks must be copied from factory objects."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.FromParamsArray\)\)\]' "$blueprints" "Blueprint blocks must survive parameter array import."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.ToParamsArray\)\)\]' "$blueprints" "Blueprint blocks must be appended to parameter array export."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.CanPasteToFactoryObject\)\)\]' "$blueprints" "Blueprint blocks must participate in paste validation."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.PasteToFactoryObject\)\)\]' "$blueprints" "Blueprint blocks must paste into factory objects."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.CopiedTipText\)\)\]' "$blueprints" "Tagged Other buildings need CopiedTipText feedback."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.PastedTipText\)\)\]' "$blueprints" "Tagged Other buildings need PastedTipText feedback."
require_regex '\[HarmonyPatch\(typeof\(BuildingParameters\), nameof\(BuildingParameters\.ApplyPrebuildParametersToEntity\)\)\]' "$blueprints" "Blueprint blocks must apply to prebuild-created entities."

identity="DSPCore/Systems/Simulation/BlueprintParameters/BlueprintIdentity.cs"
require 'harmony.PatchAll(typeof(BlueprintIdentityPatches));' "$plugin" 'Blueprint identity patches must run at startup.'
for method in ToBase64String ToBase64StringBuilder Export Import; do
    require "[HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.$method))]" "$identity" "Blueprint share bridge must cover $method."
done

model="DSPCore/Systems/Content/ModelProjection/ModelRuntime.cs"
proto="DSPCore/Systems/Content/ProtoPipeline/ProtoRegistrationRuntime.cs"
require 'RunCacheStep("Model descriptors", ModelRuntime.Apply);' "$proto" "Proto cache rebuild must apply model clone declarations inside an isolated cache step."
require 'RunCacheStep("PrefabDesc array", ModelRuntime.RebuildPrefabDescArray);' "$proto" "Proto cache rebuild must refresh prefab desc array after model clones inside an isolated cache step."
require "LDB.models.dataArray = list.ToArray();" "$model" "ModelRuntime must write cloned models into LDB.models."
require "PlanetFactory.InitPrefabDescArray();" "$model" "ModelRuntime must rebuild factory prefab descriptors."

require 'SpaceSector.InitPrefabDescArray();' "$model" 'Model projection must refresh space descriptors.'
require 'RaycastLogic.LoadStatic' "$proto" 'Model projection must refresh raycast colliders.'

save="DSPCore/Systems/Simulation/SaveBridge/SaveRuntime.cs"
require 'if (__result) SaveRuntime.OnNewGame(__instance);' "$save" 'Failed new games must preserve the previous state.'
require 'NewGameRuntime.OnNewGame(game);' "$save" 'Author callbacks must run through the successful new game path.'
require 'ProtoIdSaveRuntime.InsertFooter(instructions)' "$save" 'Disk saves must embed the active snapshot.'
require 'ProtoIdSaveRuntime.Validate(saved ?? ReadIdentityBlock())' "$save" 'Save identity must be validated before import.'
require_regex '\[HarmonyPatch\(typeof\(GameData\), nameof\(GameData\.NewGame\)\)\]' "$save" "Save bridge must handle new games."
require_regex '\[HarmonyPatch\(typeof\(GameSave\), nameof\(GameSave\.SaveCurrentGame\)\)\]' "$save" "Save bridge must export on manual save."
require_regex '\[HarmonyPatch\(typeof\(GameSave\), nameof\(GameSave\.AutoSave\)\)\]' "$save" "Save bridge must export on autosave."
require_regex '\[HarmonyPatch\(typeof\(GameSave\), nameof\(GameSave\.LoadCurrentGame\)\)\]' "$save" "Save bridge must import around load."
require "[HarmonyPatch(typeof(UIGameSaveEntry), \"DeleteSaveFile\")]" "$save" "Save bridge must delete sidecar saves with vanilla saves."

icons="DSPCore/Systems/Content/IconProjection/VirtualIconRuntimePatches.cs"
require '[HarmonyPatch(typeof(Resources), nameof(Resources.Load), new[] { typeof(string), typeof(Type) })]' "$icons" "Virtual icons must patch the typed Resources.Load overload."
require 'sprite.texture : sprite' "$icons" "Virtual icon loads must return the requested texture or sprite."

stacks="DSPCore/Systems/Simulation/Stacks/StackRuntimePatches.cs"
require 'typeof(StorageComponent), "LoadStatic"' "$stacks" "Stack table initialization must follow vanilla LoadStatic."
require 'nameof(StackRuntime.GetStackCountsForStorage)' "$stacks" "Storage stack loads must route through the container lookup."
require 'typeof(DeliveryPackage), nameof(DeliveryPackage.Import)' "$stacks" "Delivery package imports must use the delivery table."
require 'typeof(DeliveryPackage), nameof(DeliveryPackage.SetDeliveryItem)' "$stacks" "New delivery items must use the delivery table."
require 'typeof(PlayerPackageUtility), nameof(PlayerPackageUtility.AddItemToAllPackages)' "$stacks" "Player package utility must use the player table."
require 'typeof(DispenserComponent), nameof(DispenserComponent.InsertIntoStoragePrecalc)' "$stacks" "Dispenser capacity estimates must use storage capacity."
require 'harmony.PatchAll(typeof(SortGuard))' "$stacks" "Sorting must guard overfilled grids."
require 'harmony.PatchAll(typeof(TransferRollbackPatch))' "$stacks" "Failed transfers must preserve overfilled source stacks."

require 'Stacks.Refresh();' "$proto" "Proto preload must refresh stack capacity after the final data phase."
require 'Proliferators.Refresh();' "$proto" "Proto preload must refresh the Cargo tables after the final data phase."
require 'RefreshSimulationModifiers();' "$save" "Save and new-game transitions must refresh modifier state."
require 'Stacks.Refresh();' "$save" "Save loads must refresh stack capacities."
require 'Proliferators.Refresh();' "$save" "Save loads must refresh Cargo tables."

require 'if (parent.Find(TabObjectName) != null)' "$options_page" 'Look for existing tabs under the button parent.'
require 'private static void OnOpen(UIOptionWindow __instance)' "$options_page" 'Build controls when the options window opens.'
if grep -qF 'private static void OnCreate(UIOptionWindow' "$repo_root/$options_page"; then
    echo 'Option controls require the initialized UIRoot templates.' >&2
    exit 1
fi
