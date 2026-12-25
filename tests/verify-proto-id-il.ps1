# Exercise managed translation and text icons, then inspect installed IL without starting the game.
param([ValidateSet('Release','Debug')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
Write-Output "Checking $Configuration runtime against installed game"
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
[void][Reflection.Assembly]::LoadFrom((Join-Path $paths.ProfileDir 'BepInEx/core/Mono.Cecil.dll'))
$logic = Join-Path $root 'tests/DSPCore.LogicTests/DSPCore.LogicTests.csproj'
$managedGame = Join-Path $paths.DSPGameDir 'DSPGAME_Data/Managed'
dotnet run --project $logic -c $Configuration -- --installed-content $managedGame
if ($LASTEXITCODE) { throw 'Managed game contract checks failed' }
$game = [Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $paths.DSPGameDir 'DSPGAME_Data/Managed/Assembly-CSharp.dll'))
function Get-MethodIL([string]$type, [string]$name) {
    $methods = @($game.GetType($type).Methods | Where-Object Name -eq $name)
    if ($methods.Count -ne 1) { throw "Expected one $type.$name" }
    ($methods[0].Body.Instructions | ForEach-Object ToString) -join "`n"
}
function Assert-IL([string]$name, [string]$il, [string]$pattern) {
    if ($il -notmatch "(?s)$pattern") { throw "IL contract failed for $name" }
    Write-Output "[PASS] $name"
}
try {
    Write-Output "Assembly-CSharp MVID $($game.Mvid)"
    # Harmony binds the named arguments below. Check the installed assembly, including private UI/audio fields.
    foreach ($entry in @(
        'GameLogic.FactorySystemFacilityGameTick_Parallel threadOrdinal,threadCount',
        'GameLogic.FactorySystemLabOutputToNext_Parallel threadOrdinal,threadCount',
        'GameLogic.OnGameLogicFrame iTask,threadOrdinal,threadCount', 'GameLogic.FactoryConstructionSystemGameTick ', 'PlanetFactory.Free ',
        'PowerSystem.line_arragement_for_add_node node', 'AssemblerComponent.SetPCState pcPool',
        'AssemblerComponent.InternalUpdate power,productRegister,consumeRegister',
        'UIAssemblerWindow._OnUpdate ', 'UIAssemblerWindow._OnDestroy ',
        'UIItemTip.SetTip itemId,corner,offset,parent,itemCount,incCount,type,cannothand,cannotInc,isRecipe,isSign',
        'PlanetFactory.CreateEntityLogicComponents entityId,desc,prebuildId', 'PlanetFactory.UpgradeEntityWithComponents entityId,newProto',
        'UIGame.OnPlayerInspecteeChange objType,objId', 'UIGame.On_E_Switch ', 'GameSave.AutoSave ',
        'BuildingParameters.CopiedTipText ', 'BuildingParameters.PastedTipText ',
        'BuildingParameters.CanPasteToFactoryObject objectId,factory', 'BuildingParameters.PasteToFactoryObject objectId,factory',
        'BuildingParameters.ApplyPrebuildParametersToEntity entityId,recipeId,filterId,parameters,content,factory',
        'GameData.SetForNewGame ', 'UIGalaxySelect._OnOpen ', 'UIGalaxySelect.UpdateUIDisplay galaxy',
        'UIReplicatorWindow.OnSelectedRecipeChange changed', 'UIReplicatorWindow._OnDestroy ', 'UIRecipeEntry.SetRecipe recipe',
        'UIPlanetDetail.OnPlanetDataSet ', 'UIStarDetail.OnStarDataSet ',
        'UIItemPicker._OnOpen ', 'UIRecipePicker._OnOpen ', 'UIItemPicker._OnClose ', 'UIRecipePicker._OnClose ',
        'UIItemPicker.OnTypeButtonClick type', 'UIRecipePicker.OnTypeButtonClick type', 'UIComboBox.SetState ', 'UIComboBox.OnDisable ',
        'UIButtonTip.SetTip topLevel,title,subText,corner,offset,width,parent,titleFormatStr,subTextFormatStr',
        'LabComponent.SetFunction _researchMode,_recpId,_techId,_signPool', 'LabComponent.Import r', 'LabComponent.UpdateNeedsResearch ',
        'LabComponent.InternalUpdateResearch power,research_speed,consumeRegister,ts,techHashedThisFrame,uMatrixPoint,hashRegister',
        'LabComponent.UpdateOutputToNext labPool', 'LabComponent.InternalUpdateAssemble power,productRegister,consumeRegister',
        'FactorySystem.GameTickLabResearchMode time,isActive', 'GameHistoryData.Import r,isPreview',
        'UILabWindow._OnCreate ', 'UILabWindow._OnUpdate ', 'LabMatrixEffect.Update ', 'TechProto.GenPropertyOverrideItems proto',
        'UILabWindow._OnClose ', 'UILabWindow._OnUnregEvent ', 'UILabWindow.OnItemButtonClick index',
        'UILabWindow.OnPlayerIntendToTransferItems _itemId,_itemCount,_itemInc',
        'SkillSystem.DamageObject damage,slice,target,caster',
        'SkillSystem.DamageGroundObjectByLocalCaster factory,damage,slice,target,caster',
        'SkillSystem.DamageGroundObjectByRemoteCaster factory,damage,slice,target,caster',
        'CombatStat.HandleZeroHp gameData,skillSystem', 'TurretComponent.LoadAmmo consumeRegister',
        'GameHistoryData.UnlockTechFunction func,value,level', 'TechProto.UnlockFunctionText sb',
        'ItemProto.GetPropName index', 'ItemProto.GetPropValue index,sb,incLevel',
        'BGMController.Playback bgmIndex,fadeOutTime,fadeInTime,origin,offset', 'BGMController.UpdateLogic dt',
        'ThreadManager.ProcessFrame frameCounter', 'UIButtonTip.Create topLevel,title,subText,corner,offset,width,parent,titleFormatStr,subTextFormatStr'
    )) {
        $member, $arguments = $entry.Split(' ')
        $owner, $methodName = $member.Split('.')
        $methods = @($game.GetType($owner).Methods | Where-Object Name -eq $methodName)
        if ($methods.Count -ne 1 -or ($methods[0].Parameters.Name -join ',') -cne $arguments) { throw "Changed patch target $member" }
        Write-Output "[PASS] $member arguments"
    }
    foreach ($entry in @('UIResearchResultWindow.techId System.Int32', 'UIResearchResultWindow.windowHeight System.Single',
        'BGMController.playbackIndex System.Int32', 'BGMController.fadeOutTimes System.Single[]', 'BGMController.volsTar System.Single[]')) {
        $member, $fieldType = $entry.Split(' ')
        $owner, $fieldName = $member.Split('.')
        $field = $game.GetType($owner).Fields | Where-Object Name -eq $fieldName
        if (!$field -or $field.IsStatic -or $field.FieldType.FullName -cne $fieldType) { throw "Changed instance field $member" }
        Write-Output "[PASS] $member field"
    }
    Assert-IL 'Escape runs before game, load, options and galaxy windows' (Get-MethodIL UIRoot _OnUpdate) '::UpdateInput.*::uiGame.*::loadGameWindow.*::optionWindow.*::galaxySelect'
    Assert-IL 'Root input routes escape' (Get-MethodIL UIRoot UpdateInput) 'UIRoot::EscapeInputLogic'
    Assert-IL 'Message boxes have first priority' (Get-MethodIL UIRoot EscapeInputLogic) 'CloseTopMessage.*VFInput::UseEscape'
    Assert-IL 'Only negative demo indices enter the menu demo' (Get-MethodIL DSPGame StartDemoGame) '::LoadDemoIndex.*ldarg.0\n[^\n]*ldc.i4.0\n[^\n]*clt\n[^\n]*::IsMenuDemo'
    Assert-IL 'Root handles modal input before updating game UI' (Get-MethodIL UIRoot _OnUpdate) 'UIRoot::UpdateInput.*UIRoot::uiGame.*ManualBehaviour::_Update'
    Assert-IL 'Vanilla game consumes function-window Escape' (Get-MethodIL UIGame _OnUpdate) 'get_isAnyFunctionWindowActive.*VFInput::escape.*VFInput::UseEscape.*ShutAllFunctionWindow'
    Assert-IL 'Escape consumption clears both frames' (Get-MethodIL VFInput UseEscape) 'stsfld .*VFInput::escape.*stsfld .*VFInput::delayedEscape'
    Assert-IL 'Model cleanup delegates to prefab' (Get-MethodIL ModelProto Free) 'PrefabDesc::Free\(\)'
    Assert-IL 'Prefab cleanup owns LOD meshes, LOD buffers and starmap buffer' (Get-MethodIL PrefabDesc Free) '::lodMeshes.*Object::Destroy.*::lodVertas.*VertaBuffer::Free.*::starmapVerta.*VertaBuffer::Free'
    Assert-IL 'Power node scratch buffer' (Get-MethodIL PowerSystem line_arragement_for_add_node) 'System.Int32\[\] PowerSystem::tmp_state.*ldc.i4 2048.*Array::Clear.*Node::conns'
    Assert-IL 'Extra cycle resumes with a store target and decrements extra time' (Get-MethodIL AssemblerComponent InternalUpdate) 'RecipeExecuteData::products.*ldarg.0\n[^\n]+ldarg.0\n[^\n]+ldfld .*::extraCycleCount\n[^\n]+ldc.i4.1\n[^\n]+add\n[^\n]+stfld .*::extraCycleCount.*sub\n[^\n]+stfld .*::extraTime'
    Assert-IL 'Assembler overflow branch and accounting exit' (Get-MethodIL AssemblerComponent InternalUpdate) 'recipeType\n[^\n]*ldc.i4.3\n[^\n]*bne.un.*Monitor::Exit.*ldarg.0\n[^\n]*ldc.i4.0\n[^\n]*stfld .*::extraSpeed'
    Assert-IL 'Recipe description getter' (Get-MethodIL UIItemTip SetTip) 'RecipeProto::get_description'
    Assert-IL 'Recipe entry vanilla cap' (Get-MethodIL UIRecipeEntry SetRecipe) 'RecipeProto::Results.*ldc.i4.7.*RecipeProto::Items.*ldc.i4.7'
    Assert-IL 'Replicator selected recipe' (Get-MethodIL UIReplicatorWindow OnSelectedRecipeChange) 'RecipeProto UIReplicatorWindow::selectedRecipe'
    Assert-IL 'Combo startup can reset selection' (Get-MethodIL UIComboBox Start) 'InitItemIndexSelf.*StartItemIndex.*set_itemIndex'
    Assert-IL 'Combo dropdown lifecycle' (Get-MethodIL UIComboBox SetState) 'm_DropDownList.*get_isDroppedDown'
    foreach ($name in 'Planet','Star') {
        Assert-IL "$name vein count" (Get-MethodIL "UI${name}Detail" "On${name}DataSet") 'ldc.i4.s 15\n[^\n]*blt'
    }
    foreach ($first in 'System.Int32','System.UInt32') {
        $insert = @($game.GetType('PlanetFactory').Methods | Where-Object { $_.Name -eq 'InsertInto' -and $_.Parameters[0].ParameterType.FullName -eq $first })
        if ($insert.Count -ne 1 -or ($insert[0].Parameters.ParameterType.FullName -join ',') -ne "$first,System.Int32,System.Int32,System.Byte,System.Byte,System.Byte&") { throw "Changed InsertInto($first)" }
        Assert-IL "InsertInto($first) matrix index" (($insert[0].Body.Instructions | ForEach-Object ToString) -join "`n") 'matrixServed.*ldc.i4 6001\n[^\n]*sub.*ldc.i4.6\n[^\n]*bge.*3600'
    }
    Assert-IL 'Brief reads matrix stock after checking research mode' (Get-MethodIL EntityBriefInfo SetBriefInfo) 'LabComponent::researchMode.*LabComponent::matrixServed'
    $stats = Get-MethodIL ProductionExtraInfoCalculator CalculateFactory
    Assert-IL 'Stats lab storage read follows research mode' $stats 'ldloc[^\n]*\n[^\n]*LabComponent::researchMode.*LabComponent::matrixServed'
    if ([regex]::Matches($stats, 'LabComponent::researchMode').Count -ne 1) { throw 'Ambiguous statistics lab guard' }
    Assert-IL 'Sandbox mineral table' (Get-MethodIL UISandboxMenu StaticLoad) 'UISandboxMenu::veinProtos.*UISandboxMenu::veinProtos'
    Assert-IL 'Lab import slot arrays' (Get-MethodIL LabComponent Import) 'matrixServed.*needs.*matrixIncServed'
    Assert-IL 'Lab speed blocks' (Get-MethodIL LabComponent InternalUpdateResearch) 'matrixPoints\n[^\n]*ldc.i4.0.*matrixPoints\n[^\n]*ldc.i4.5\n[^\n]*ldelem.i4\n[^\n]*ldc.i4.0\n[^\n]*ble.*matrixIds'
    Assert-IL 'Lab transfer lock boundaries' (Get-MethodIL LabComponent UpdateOutputToNext) 'Monitor::Enter.*Monitor::Enter.*needs.*6001.*6006.*leave.*Monitor::Exit'
    Assert-IL 'Lab shader result' (Get-MethodIL LabComponent InternalUpdateAssemble) 'matrixIds.*ldelem.i4.*sub.*ldc.i4.1.*add.*ret'
    Assert-IL 'Main ordinal -1 and parallel threshold 2' (Get-MethodIL GameLogic OnGameLogicFrame) 'ldarg.2.*ldc.i4.m1.*ceq.*ldarg.3.*ldc.i4.2.*clt.*ldc.i4 1400.*ldc.i4 1601.*ldc.i4 1700.*ldc.i4 1751.*ldc.i4 1800.*ldc.i4 2000'
    Assert-IL 'Game controller always enables remainder-zero barrier' (Get-MethodIL GameThreadController LogicFrame) 'ldc.i4.1\n[^\n]*::set_phaseBarrierMask.*::get_phaseBarrierMask.*ldc.i4 512.*or\n.*::set_phaseBarrierMask.*::ProcessFrame'
    Assert-IL 'Game logic selects the game task enum' (Get-MethodIL GameThreadController Init) 'ldtoken EGameLogicTask.*ThreadManager::Init'
    Assert-IL 'Scheduler sizes task arrays from enum values' (Get-MethodIL ThreadManager SetTaskEnumType) 'Enum::GetValues.*castclass System.Int32\[\].*ldlen.*::taskEnumValues.*ldlen.*::taskEnumNames.*::performanceCountersOnWorkersTaskEnd.*Enum::GetName'
    Assert-IL 'Workers use shared task order and remainder mask' (Get-MethodIL WorkerThread Run) '::GetTaskEnumValue.*::get_phaseBarrierMask.*ldc.i4.s 10\n[^\n]*rem.*TaskFunc::Invoke.*get_phaseBarrier.*SignalAndWait'
    Assert-IL 'Main dispatcher waits after barrier tasks' (Get-MethodIL ThreadManager ProcessFrame) 'get_enabledWorkerThreadCount.*get_phaseBarrierMask.*ldc.i4.s 10.*rem.*ldc.i4.m1.*Invoke.*get_phaseBarrier.*SignalAndWait'
    Assert-IL 'New tasks fall through both native worker dispatch ranges' (Get-MethodIL GameLogic OnGameLogicFrame) 'ldc.i4 1700\n[^\n]*beq[^\n]*\n[^\n]*ldloc.0\n[^\n]*ldc.i4 1751\n[^\n]*beq[^\n]*\n[^\n]*br (IL_\w+).*ldc.i4 1800\n[^\n]*beq[^\n]*\n[^\n]*ldloc.0\n[^\n]*ldc.i4 2000\n[^\n]*beq[^\n]*\n[^\n]*br \1.*\1: ldloc.s V_8'
    Assert-IL 'Factory worker phases' (Get-MethodIL GameLogic OnGameLogicFrame) 'FactoryConstructionSystemGameTick.*FactorySystemFacilityGameTick_Parallel.*FactorySystemLabOutputToNext_Parallel'
    Assert-IL 'Worker dispatch and barrier' (Get-MethodIL WorkerThread Run) 'enabledWorkerThreadCount.*TaskFunc::Invoke.*get_phaseBarrier.*SignalAndWait'
    Assert-IL 'Factory shader and matrix points' (Get-MethodIL FactorySystem GameTickLabResearchMode) 'matrixIds.*sub.*matrixPoints.*matrixIds.*sub'
    Assert-IL 'History matrix lookup' (Get-MethodIL GameHistoryData Import) 'matrixIds.*stloc.*sub'
    Assert-IL 'Lab effect matrix index' (Get-MethodIL LabMatrixEffect Update) 'matrixIds.*sub.*techMatUse.*techCubes'
    Assert-IL 'Lab window slots' (Get-MethodIL UILabWindow _OnUpdate) 'itemButtons.*matrixServed.*itemButtons'
    Assert-IL 'Matrix property projection' (Get-MethodIL TechProto GenPropertyOverrideItems) 'PropertyOverrideItems.*PropertyOverrideItemArray'
    Assert-IL 'TechProto.page fallback' (Get-MethodIL TechProto get_page) 'Proto::ID\n[^\n]*ldc.i4 2000\n[^\n]*blt.s .*ldc.i4.1.*ret.*ldc.i4.0.*ret'
    Assert-IL 'Tech tree placement' (Get-MethodIL UITechTree _OnInit) 'TechProto::get_page.*TechProto::get_page'
    Assert-IL 'Node visibility controls activity' (Get-MethodIL UITechNode DetermineTechVisible) 'GameMain::get_history.*UITechNode::techProto.*IsHiddenTech.*ManualBehaviour::_Close.*TechProto::PreItem.*TechProto::PreTechs.*ManualBehaviour::_Open'
    Assert-IL 'Tech tree reevaluates visibility every update' (Get-MethodIL UITechTree _OnUpdate) 'DetermineTechVisible\(\)\n[^\n]*: pop'
    Assert-IL 'Preload2 reloads icons and derives explicit links' (Get-MethodIL TechProto Preload2) 'TechProto::_iconSprite.*TechProto::PreTechs\n.*TechProto::preTechArray.*TechProto::PreTechs\n.*Proto::ID.*TechProto::postTechArray.*unlockRecipeArray.*itemArray.*12000.*12000.*TechProto::RescurCalcUnlockNeedItems\(TechProto,System.Int32\[\],System.Int32\[\]\).*GenPropertyOverrideItems'
    Assert-IL 'Unlock costs follow both prerequisite arrays' (Get-MethodIL TechProto RescurCalcUnlockNeedItems) 'ItemPoints.*3600.*PreTechs\n.*RescurCalcUnlockNeedItems.*PreTechsImplicit.*RescurCalcUnlockNeedItems.*unlockNeedItemArray'
    foreach ($method in 'SetTechProto','UpdateConnDynamic') {
        Assert-IL "UITechNode.$method reads children" (Get-MethodIL UITechNode $method) 'TechProto::postTechArray'
    }
    Assert-IL 'Upgrade goal checks first level and unlock state' (Get-MethodIL GD_GroupUpgrade CheckUpgradeTech) 'LDB::get_techs.*Proto::ID.*ldc.i4 2000.*ble.s.*ldc.i4.s 10.*rem.*ldc.i4.1.*TechState.*unlocked'
    Assert-IL 'AstroKillStat scans through maxModelIndex every tick' (Get-MethodIL AstroKillStat GameTick) 'ldc.i4.1\n[^\n]*conv.i8\n[^\n]*rem.*killRegister.*ModelProto::maxModelIndex\n[^\n]*ble '
    Assert-IL 'Raycast reads modelArray' (Get-MethodIL RaycastLogic LoadStatic) 'ModelProtoSet::modelArray.*ModelProto::prefabDesc'
    foreach ($spec in @('ModelProtoSet OnAfterDeserialize 1','PlanetFactory InitPrefabDescArray 1','SpaceSector InitPrefabDescArray 1','SkillSystem .ctor 10')) {
        $type, $name, $expected = $spec.Split(' ')
        $il = Get-MethodIL $type $name
        $count = [regex]::Matches($il, 'ldc\.i4(\.s)? 64\n[^\n]*: add\n[^\n]*: newarr ').Count
        if ($count -ne [int]$expected) { throw "$type.$name has $count capacity sites, expected $expected" }
        Write-Output "[PASS] $type.$name $count capacity sites"
    }
    foreach ($method in 'ToBase64String','ToBase64StringBuilder') {
        Assert-IL $method (Get-MethodIL BlueprintData $method) 'BlueprintData::Export\(System.IO.BinaryWriter\).*GZipStream::.ctor.*ToBase64String.*MD5F::Compute'
    }
    Assert-IL 'Blueprint import uses a seekable buffer' (Get-MethodIL BlueprintData ContentFromBase64String) 'MemoryStream::.ctor\(\).*GZipStream::.ctor.*CopyTo.*set_Position.*BlueprintData::Import'
    Assert-IL 'Blueprint import ends after repair' (Get-MethodIL BlueprintData Import) 'BPReformData::Import.*BlueprintData::DataRepair\(\)\n[^\n]*: ret$'
    if ((Get-MethodIL BlueprintData DataRepair) -match 'buildings|CheckBuildingData|LDB::|call(virt)? ') { throw 'Re-audit pre-restore blueprint repair' }
    $paramsIL = Get-MethodIL BuildingParameters CopyFromFactoryObject
    Assert-IL 'Clipboard retains source item identity' $paramsIL 'EntityData::protoId.*stfld .*BuildingParameters::itemId'
    Assert-IL 'Preview retains source item and parameters' (Get-MethodIL BuildingParameters CopyFromBuildPreview) 'BuildingParameters::itemId.*BuildingParameters::FromParamsArray'
    Assert-IL 'Copy feedback' (Get-MethodIL PlanetFactory CopyBuildingSetting) 'BuildingParameters::CopyFromFactoryObject.*BuildingParameters::CopiedTipText'
    Assert-IL 'Paste feedback requires success' (Get-MethodIL PlanetFactory PasteBuildingSetting) 'BuildingParameters::PasteToFactoryObject.*brfalse.*BuildingParameters::PastedTipText'
    foreach ($tool in 'BuildTool_BlueprintPaste','BuildTool_Click') {
        Assert-IL "$tool cover paste" (Get-MethodIL $tool CreatePrebuilds) 'BuildingParameters::CopyFromBuildPreview.*BuildPreview::coverObjId.*BuildingParameters::PasteToFactoryObject'
    }
    Assert-IL 'Battle base filter bank and fighter offset' $paramsIL 'StorageComponent/GRID::filter.*ldc.i4.s 70.*ldc.i4.s 10.*ldc.i4.7\n[^\n]*: add.*ModuleFighter::itemId'
    Assert-IL 'Station item stride' $paramsIL 'ldc.i4.6\n[^\n]*: mul\n[^\n]*: add\n[^\n]*\n[^\n]*StationComponent::storage.*StationStore::itemId'
    $upgrade = Get-MethodIL PlanetFactory UpgradeEntityWithComponents
    Assert-IL 'Upgrade overwrites identity in place' $upgrade 'stfld System.Int16 EntityData::protoId.*stfld System.Int16 EntityData::modelIndex'
    if ($upgrade -match 'PlanetFactory::(CreateEntityLogicComponents|RemoveEntityWithComponents)') { throw 'Re-audit upgrade lifecycle' }
    Assert-IL 'Inspect follows selected entity' (Get-MethodIL UIGame OnPlayerInspecteeChange) 'PlanetFactory::entityPool.*EntityData::assemblerId'
    Assert-IL 'Inventory fallback' (Get-MethodIL UIGame On_E_Switch) 'UIGame::TogglePlayerInventory'
    Assert-IL 'Auto-save checks temporary file after saving' (Get-MethodIL GameSave AutoSave) 'GameSave::SaveCurrentGame.*brfalse.*File::Exists.*File::Delete.*File::Move'
    $save = Get-MethodIL GameSave SaveCurrentGame
    Assert-IL 'Save stages one output stream' $save 'FileStream::.ctor\(System.String,System.IO.FileMode,System.IO.FileAccess,System.IO.FileShare\).*GameData::Export'
    Assert-IL 'Recipe items rebuild execution data' (Get-MethodIL RecipeProto InitRecipeItems) 'RecipeProto::recipeExecuteData.*RecipeExecuteData::.ctor.*::Add'
    Assert-IL 'Production masks include launchers, fuel, byproducts and spray' (Get-MethodIL ItemProto InitProductionMask) 'ldc.i4.s 16.*consumptionMask.*ldc.i4.s 32.*consumptionMask.*ldc.i4.s 64.*consumptionMask.*ldc.i4.s 64.*productionMask.*ldc.i4 256.*consumptionMask'
    Assert-IL 'Save footer precedes length backfill' $save 'ldloc.s (V_\d+)\n[^\n]*GameData::Export\(System.IO.BinaryWriter\)(?:\n[^\n]*){1,6}Stream::get_Position.*Stream::Seek.*ldloc.s \1\n[^\n]*\n[^\n]*BinaryWriter::Write\(System.Int64\)'
    if ([regex]::Matches($save, 'GameData::Export\(').Count -ne 1) { throw 'Ambiguous save site' }
    $header = Get-MethodIL GameSave ReadHeaderAndDescAndProperty
    Assert-IL 'Header checks length then reads metadata' $header 'Stream::get_Length.*BinaryReader::ReadInt64.*GameData::ImportGameDesc.*GameData::ImportGamePropertyData'
    if (($header -split 'GameData::ImportGamePropertyData')[-1] -match 'get_Length|get_Position|BinaryReader::Read') { throw 'Re-audit header EOF check' }
    Assert-IL 'New game rejects invalid settings or player before final setup' (Get-MethodIL GameData NewGame) 'GameDesc::starCount.*ldc.i4.0\n[^\n]*ret.*Player::Create.*get_mainPlayer.*ldc.i4.0\n[^\n]*ret.*GameData::SetForNewGame\(\)\n[^\n]*ldc.i4.1\n[^\n]*ret$'
    Assert-IL 'New game starts planet arrival' (Get-MethodIL GameData SetForNewGame) 'GameData::ArrivePlanet'
    Assert-IL 'Loaded planet requests factory' (Get-MethodIL GameData OnActivePlanetLoaded) 'PlanetData::LoadFactory'
    Assert-IL 'Factory creation in planet loading' (Get-MethodIL PlanetModelingManager LoadingPlanetFactoryMain) 'GameData::GetOrCreateFactory'
    Assert-IL 'Load returns false on missing file or import failure' (Get-MethodIL GameSave LoadCurrentGame) 'File::Exists.*ldc.i4.0\n[^\n]*ret.*GameData::Import\(.*ldc.i4.1\n[^\n]*stloc.s (V_\d+).*Debug::LogException.*ldc.i4.0\n[^\n]*stloc.s \1.*ldloc.s \1\n[^\n]*ret$'
    Assert-IL 'Rejected load skips world startup and destroys GameMain' (Get-MethodIL GameMain Start) 'System.Boolean GameSave::LoadCurrentGame\(System.String\)\n[^\n]*stloc.0\n[^\n]*br.s (IL_\w+).*\1: ldloc.0\n[^\n]*brfalse.s (IL_\w+).*GameMain::CreateUniverseSimulator.*\2: ldc.i4.1\n[^\n]*GameMain::errored.*GameMain::_loadErrored.*UnityEngine.Object::Destroy'
    Assert-IL 'New game enters galaxy selection before menu lock' (Get-MethodIL UIMainMenu OnNewGameButtonClick) 'galaxySelect.*::_Open.*::locked'
    Assert-IL 'Continue starts a saved game' (Get-MethodIL UIMainMenu OnContinueButtonClick) 'DSPGame::StartGame\(System.String\)'
    Assert-IL 'Load selection starts game before disabling controls' (Get-MethodIL UILoadGameWindow DoLoadSelectedGame) 'DSPGame::StartGame\(System.String\).*set_interactable'
    Assert-IL 'Load path precedes world import' (Get-MethodIL GameSave LoadCurrentGame) 'ValidPathedFileName.*ValidFileName.*get_gameSaveFolder.*GameSave::saveExt.*GameData::Import\('
    $fields = @($game.GetType('IconToolNew/IconDesc').Fields | Where-Object { $_.FieldType.FullName -in 'UnityEngine.Color','System.Single' } | ForEach-Object Name)
    $order = 'faceColor sideColor faceEmission sideEmission iconEmission reserved0 reserved1 metallic smoothness solidAlpha iconAlpha iconVari liquidity prop0 prop1 prop2 prop3 prop4 prop5'
    if (($fields -join ' ') -cne $order) { throw 'IconToolNew.IconDesc material layout changed' }
    Assert-IL 'IconDesc 7 colors and 12 scalars, 40-float atlas stride and upload' (Get-MethodIL IconSet Create) 'BinaryReader::ReadSingle.*IconSet::itemDescArr.*ldc.i4.s 40.*mul.*stelem.r4.*IconSet::itemIconDescBuffer.*ComputeBuffer::SetData'
    Assert-IL 'Bundle model prefab and collider preload' (Get-MethodIL ModelProto Preload) 'ModelProto::PrefabPath.*Resources::Load<UnityEngine.GameObject>.*Resources::Load<UnityEngine.GameObject>.*PrefabDesc::.ctor.*ModelProto::prefabDesc'
    $recipeType = $game.GetType('ERecipeType')
    if ($recipeType.Fields[0].FieldType.FullName -ne 'System.Byte' -or
        (($recipeType.Fields | Where-Object HasConstant | ForEach-Object Constant | Sort-Object) -join ',') -ne '0,1,2,3,4,5,6,7,8,15') {
        throw 'Re-audit free ERecipeType values'
    }
    Write-Output '[PASS] ERecipeType byte layout and vanilla values'
    Assert-IL 'Assembler picker uses the machine recipe type' (Get-MethodIL UIAssemblerWindow OnSelectRecipeClick) 'assemblerRecipeType.*UIRecipePicker::Popup'
    Assert-IL 'Assembler assignment reads the selected recipe type' (Get-MethodIL AssemblerComponent SetRecipe) 'RecipeProto::Type.*AssemblerComponent::recipeType'
    $vertexSizes = ($game.GetType('VertType').Fields | Where-Object HasConstant | ForEach-Object { "$($_.Name)=$($_.Constant)" }) -join ','
    if ($vertexSizes -cne 'V=3,VN=6,VNT=9,VNTC=10') { throw "Re-audit Verta vertex sizes: $vertexSizes" }
    Assert-IL 'Verta vertex size, frame stride and float count' (Get-MethodIL VertaBuffer Expand) 'VertaBuffer::vertexSize.*ldfld .*VertaBuffer::vertexCount.*ldfld .*VertaBuffer::vertexSize.*mul.*stfld .*VertaBuffer::frameStride.*ldfld .*VertaBuffer::frameStride.*ldfld .*VertaBuffer::frameCount.*mul.*stfld .*VertaBuffer::dataLength.*newarr System.Single'
    Assert-IL 'Verta reads contiguous floats after expansion' (Get-MethodIL VertaBuffer Import) 'VertaBuffer::Expand.*VertaBuffer::data.*BinaryReader::ReadSingle.*stelem.r4'
    Assert-IL 'Star coordinates use inverse planet rotation or player position' (Get-MethodIL StarSimulator UpdateUniversalPosition) 'StarData::uPosition.*PlanetData::uPosition.*VectorLF3::op_Subtraction.*PlanetData::runtimeRotation.*Maths::QInvRotateLF.*ldarg.2.*VectorLF3::op_Subtraction.*UniverseSimulator::VirtualMapping'
    Assert-IL 'Camera-relative logarithmic mapping' (Get-MethodIL UniverseSimulator VirtualMapping) 'Vector3::x.*sub.*Vector3::y.*sub.*Vector3::z.*sub.*Math::Sqrt.*mappingDist.*div.*Math::Log.*ldc.r8 1.*add.*mappingDist.*mul.*div'
    Assert-IL 'DysonSphere generation before DF loss' (Get-MethodIL DysonSphere BeforeGameTick) 'needRecalculatePower.*DysonSwarm::get_energyGenCurrentTick.*add.*energyGenOriginalCurrentTick.*get_energyDFHivesDebuffCoef.*mul.*stfld .*energyGenCurrentTick'
    Assert-IL 'Hive loss uses swarm share' (Get-MethodIL DysonSphere get_energyDFHivesDebuffCoef) 'energyGenOriginalCurrentTick.*get_energyGenCurrentTick_Swarm.*div'
    Assert-IL 'Editor power totals and swarm' (Get-MethodIL UIDEPowerDesc UpdateUI) 'get_energyGenCurrentTick_Swarm.*get_energyGenCurrentTick_Layers.*energyGenOriginalCurrentTick'
    foreach ($class in 'SiloComponent','EjectorComponent') {
        Assert-IL "$class item requests and consumption" (Get-MethodIL $class InternalUpdate) 'needs.*bulletCount.*bulletId.*stelem.i4.*bulletCount.*bulletId.*ldelema System.Int32'
    }
    Assert-IL 'Receiver demand before accumulation' (Get-MethodIL PowerSystem RequestDysonSpherePower) 'genPool.*gamma.*ldelema PowerGeneratorComponent.*EnergyCap_Gamma_Req\(System.Single,System.Single,System.Single,System.Single,System.Single\).*energyReqCurrentTick'
    Assert-IL 'Abnormality initialization creates the dictionary before registering detectors' (Get-MethodIL AbnormalityLogic InitDeterminators) 'newobj .*Dictionary.*stfld .*::determinators.*::Add'
    Assert-IL 'Abnormality tick enumerates determinators' (Get-MethodIL AbnormalityLogic GameTick) '::determinators.*::GetEnumerator'
    $creation = Get-MethodIL PlanetFactory CreateEntityLogicComponents
    Assert-IL 'Prebuild inserter duration conversion precedes tagged application' $creation 'PrefabDesc::isInserter.*PrebuildData::paramCount.*stfld .*PrebuildData::paramCount.*newarr System.Int32.*stfld .*PrebuildData::parameters.*PrebuildData::parameters.*BuildingParameters::ApplyPrebuildParametersToEntity'
    if (($creation -split 'BuildingParameters::ApplyPrebuildParametersToEntity').Count -ne 2 -or $creation -match '(?s)BuildingParameters::ApplyPrebuildParametersToEntity.*PrebuildData::(parameters|paramCount)') { throw 'Re-audit prebuild parameter consumption and restoration' }
    foreach ($name in 'CanPasteToFactoryObject','PasteToFactoryObject','ApplyPrebuildParametersToEntity') {
        Assert-IL "Receiver blueprint $name" (Get-MethodIL BuildingParameters $name) 'powerGenId.*gamma.*powerProductId.*productId'
    }
    Assert-IL 'Factory creation retains prefab defaults' (Get-MethodIL FactorySystem NewSiloComponent) 'siloBulletId.*bulletId'
    Assert-IL 'Ejector creation retains prefab defaults' (Get-MethodIL FactorySystem NewEjectorComponent) 'ejectorBulletId.*bulletId'
    $insert = @($game.GetType('PlanetFactory').Methods | Where-Object { $_.Name -eq 'InsertInto' -and $_.Parameters[0].ParameterType.FullName -eq 'System.Int32' })
    if ($insert.Count -ne 1) { throw 'Receiver output overload changed' }
    Assert-IL 'Belt insertion returns accepted count' (($insert[0].Body.Instructions | ForEach-Object ToString) -join "`n") 'beltId.*TryInsertItem.*ldarg.s itemCount.*ret'
    $gamma = Get-MethodIL PowerGeneratorComponent GameTick_Gamma
    Assert-IL 'Receiver product conversion' $gamma 'productCount.*capacityCurrentTick.*productHeat.*div.*productCount.*productId.*InsertInto'
    if ([regex]::Matches($gamma,'PlanetFactory::InsertInto\(System.Int32,System.Int32,System.Int32,System.Byte,System.Byte,System.Byte&\)\n[^\n]*ldc.i4.1\n[^\n]*bne.un').Count -ne 6) { throw 'Re-audit six receiver insertions' }
    Assert-IL 'Ship per-tick acceleration and indexed work list' (Get-MethodIL StationComponent InternalTickRemote) 'ldarg.s shipWarpSpeed.*ldarg.3.*cgt.*stloc.0.*ldc.r4 600.*Mathf::Pow.*Mathf::Log.*stloc.s V_15.*workShipDatas\n[^\n]*ldloc.s V_24\n[^\n]*ldelema ShipData\n[^\n]*stloc.s V_25.*Math::Sqrt\(System.Double\)\n[^\n]*stloc.s V_39.*ShipData::uSpeed\n[^\n]*conv.r8\n[^\n]*ldc.r8 0.01666666.*mul.*workShipCount'
    Assert-IL 'Trip cost returns long after warp surcharge' (Get-MethodIL StationComponent CalcTripEnergyCost) 'ldarg.1.*ldarg.2.*ldarg.3.*warpEnableDist.*conv.i8.*ret'
    Assert-IL 'Statistics attach after pool creation' (Get-MethodIL GameStatData Init) 'ProductionStatistics::Init.*TrafficStatistics::Init'
    Assert-IL 'Statistics release both pools' (Get-MethodIL GameStatData Free) 'ProductionStatistics::Free.*TrafficStatistics::Free'
    Assert-IL 'Vanilla export stops at real factory count' (Get-MethodIL ProductionStatistics Export) 'factoryCount.*FactoryProductionStat::Export.*factoryCount'
    Assert-IL 'Traffic export uses pool length' (Get-MethodIL TrafficStatistics Export) 'factoryTrafficPool\n[^\n]*ldlen.*AstroTrafficStat::Export'
    foreach ($name in 'PrepareTick','PrepareTick_Parallel','GameTick','GameTick_Parallel') {
        $body = Get-MethodIL ProductionStatistics $name
        Assert-IL "ProductionStatistics.$name dense loop" $body 'factoryStatPool.*ldelem.ref.*FactoryProductionStat::(PrepareTick|GameTick)'
        Assert-IL "TrafficStatistics.$name covers tail" (Get-MethodIL TrafficStatistics $name) 'factoryTrafficPool.*AstroTrafficStat::(PrepareTick|GameTick).*factoryTrafficPool.*ldlen'
    }
    Assert-IL 'Parallel work range precedes stat lookup' (Get-MethodIL ProductionStatistics PrepareTick_Parallel) 'factoryCount.*CalculateWorkSegment.*factoryStatPool'
    Assert-IL 'Statistics selection and aggregation' (Get-MethodIL UIStatisticsWindow DetermineProductEntryList) 'factoryCount.*AddProductStatGroup.*StarData::planets.*PlanetById.*AddTrafficFactoryStatGroup'
    Assert-IL 'Statistics filter list calls selection' (Get-MethodIL UIStatisticsWindow RefreshAstroBox) 'astroBox.*ItemsData.*ValueToAstroBox'
    Assert-IL 'Reference speed rows before layout' (Get-MethodIL UIReferenceSpeedTip SetTip) 'AddEntryDataWithFactory.*dataArray.*loadedEntryDatas'
    Assert-IL 'Reference speed grouping' (Get-MethodIL UIReferenceSpeedTip AddEntryData) 'loadedEntryDatas.*productionProtoId.*normalSpeed'
    foreach ($class in 'AstroStorageStatPlan','AstroItemProductionStatPlan') {
        Assert-IL "$class imports astro filter" (Get-MethodIL $class Import) 'ReadInt32.*astroFilter.*StatPlan::Import'
        Assert-IL "$class tracking warning destination" (Get-MethodIL $class TrackingTarget) 'astroFilter.*WarningData::astroId'
        Assert-IL "$class extra info uses real factories" (Get-MethodIL $class CalculateExtraInfo) 'factoryCount.*AddFactory.*PlanetById'
    }
    Assert-IL 'Window extra info uses real factories' (Get-MethodIL UIStatisticsWindow RefreshProductionExtraInfo) 'factoryCount.*AddFactory.*PlanetById'
    foreach ($pair in 'DysonSphere GameTick','SpaceSector GameTick','UIDysonEditor _OnUpdate','UIDysonEditor _OnClose','UIPowerGeneratorWindow _OnUpdate','UIPowerGeneratorWindow _OnClose','UIStarmap _OnUpdate','UIStarmap _OnClose','UIStatisticsWindow ValueToAstroBox') {
        $c,$m = $pair.Split(' ')
        Assert-IL "$pair lifecycle" (Get-MethodIL $c $m) 'ret'
    }
    Assert-IL 'CPU rolling average reads frame count and publishes times' (Get-MethodIL PerformanceMonitor SlideAverage) 'aveFrame.*timeCostsAve.*timeCostsFrame.*timeCostsShowing'
    Assert-IL 'CPU reset clears averages' (Get-MethodIL PerformanceMonitor ResetStatistics) 'timeCostsShowing.*timeCostsAve.*ResetCpuStatAverageWindow'
    Assert-IL 'CPU text builders initialized together' (Get-MethodIL UIPerformancePanel _OnInit) 'UIPerformancePanel::label.*UIPerformancePanel::value1.*UIPerformancePanel::value2'
    Assert-IL 'CPU text refresh uses rows before scroll layout' (Get-MethodIL UIPerformancePanel RefreshCpuStatTexts) 'AppendCpuStatEntry.*cpuLabelText.*cpuValueText1.*cpuValueText2.*get_preferredHeight'
    Assert-IL 'Loot filter pick branch maps tabs and fixed 14 columns' (Get-MethodIL UILootFilter RefreshIcons) 'UILootFilter::currentType.*ldc\.i4\.s 14'
    Assert-IL 'Loot filter material grid stays 14 columns' (Get-MethodIL UILootFilter SetMaterialProps) 'ldc\.r4 14'
    Assert-IL 'Loot filter hit test caps 14 columns' (Get-MethodIL UILootFilter TestMouseIndex) 'ldc\.i4\.s 14'
    Assert-IL 'Replicator recipe refresh gates by current tab and 14 columns' (Get-MethodIL UIReplicatorWindow RefreshRecipeIcons) 'ldc\.i4\.s 14.*UIReplicatorWindow::currentType'
    Assert-IL 'Replicator recipe hit test caps 14 columns and 8 rows' (Get-MethodIL UIReplicatorWindow TestMouseRecipeIndex) 'ldc\.i4\.s 14.*ldc\.i4\.8'
    Assert-IL 'Replicator recipe selection only accepts tabs 1 and 2' (Get-MethodIL UIReplicatorWindow SetSelectedRecipe) 'ldc\.i4\.1.*ldc\.i4\.2'
    Assert-IL 'Replicator material grid stays 14 by 8' (Get-MethodIL UIReplicatorWindow SetMaterialProps) 'ldc\.r4 14.*ldc\.r4 8'
    foreach ($picker in 'UIItemPicker','UIRecipePicker','UISignalPicker','UISignalTagPicker') {
        Assert-IL "$picker update uses 14-column constant" (Get-MethodIL $picker _OnUpdate) 'ldc\.i4\.s 14'
    }
    Assert-IL 'Signal tag picker row tooltip constant' (Get-MethodIL UISignalTagPicker _OnUpdate) 'ldc\.i4\.s 10'
}
finally { $game.Dispose() }

$core = Join-Path $paths.ProfileDir 'BepInEx/core'
$managed = Join-Path $paths.DSPGameDir 'DSPGAME_Data/Managed'
$dll = Join-Path $root "DSPCore/bin/$Configuration/DSPCore.dll"
$game = [Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $managed 'Assembly-CSharp.dll'))
$plugin = [Mono.Cecil.ModuleDefinition]::ReadModule($dll)
try {
    $legacy = @($plugin.AssemblyReferences | Where-Object { $_.Name -match 'Nebula|CommonAPI|LDBTool|DSPModSave|BuildBarTool' })
    if ($legacy.Count) { throw "Unexpected core assembly references: $legacy" }
    Write-Output '[PASS] DSPCore assembly has no Nebula or legacy framework reference'
    $export = $plugin.GetType('DSPCore.LayoutSnapshotExporter').Methods | Where-Object Name -eq 'ExportNow'
    Assert-IL 'Layout snapshots respect explicit tech pages' (($export.Body.Instructions | ForEach-Object ToString) -join "`n") 'TechPageRuntime::PageForProto'
    if ($plugin.GetType('DSPCore.UiCornerComboBox').BaseType.FullName -ne 'DSPCore.UiComboBox') { throw 'Corner dropdown must reuse the normal binding and selection path' }
    $set = $plugin.GetType('DSPCore.UiComboBox').Methods | Where-Object Name -eq 'SetIndex'
    $ops = ($set.Body.Instructions | ForEach-Object ToString) -join "`n"
    Assert-IL "Both dropdown styles preserve explicit selection" $ops 'ldc.i4.0.*stfld .*::InitItemIndexSelf.*::set_itemIndex'
    foreach ($class in 'UiCheckButton','UiCheckBox') {
        $bind = $plugin.GetType("DSPCore.$class").Methods | Where-Object Name -eq 'SetOptionEntry'
        $ops = ($bind.Body.Instructions | ForEach-Object ToString) -join "`n"
        Assert-IL "$class detaches before binding" $ops '::Unbind\(\).*stfld [^\n]+::_option\n.*add_Changed'
        $unbind = $plugin.GetType("DSPCore.$class").Methods | Where-Object Name -eq 'Unbind'
        $ops = ($unbind.Body.Instructions | ForEach-Object ToString) -join "`n"
        Assert-IL "$class clears the old delegate" $ops 'remove_Changed.*ldnull\n[^\n]+stfld [^\n]+::_optionChanged'
        Assert-IL "$class unbinds the previous entry" $ops 'ldfld [^\n]+::_option\n.*remove_Changed.*stfld [^\n]+::_option\n'
    }
    $unbind = $plugin.GetType('DSPCore.UiComboBox').Methods | Where-Object Name -eq 'Unbind'
    Assert-IL "Both dropdown styles release the shared binding" (($unbind.Body.Instructions | ForEach-Object ToString) -join "`n") 'UiComboBinding::UnbindOption'
    $combo = $plugin.GetType('DSPCore.UiComboBinding')
    $bind = $combo.Methods | Where-Object Name -eq 'BindOption'
    Assert-IL 'Dropdown rebind replaces both subscriptions' (($bind.Body.Instructions | ForEach-Object ToString) -join "`n") '::UnbindOption\(\).*stfld [^\n]+::_unbind\n.*add_Changed.*add_PresentationChanged'
    $unbind = $combo.Methods | Where-Object Name -eq 'UnbindOption'
    Assert-IL 'Dropdown clears the old delegate' (($unbind.Body.Instructions | ForEach-Object ToString) -join "`n") '::_unbind\n.*::Invoke\(\).*ldnull\n[^\n]+stfld [^\n]+::_unbind'
    $release = $combo.NestedTypes.Methods | Where-Object Name -like '*Unsubscribe*'
    Assert-IL 'Dropdown detaches value and presentation listeners' (($release.Body.Instructions | ForEach-Object ToString) -join "`n") 'remove_Changed.*remove_PresentationChanged'
    foreach ($spec in 'UiWindowManager UpdateAllWindows','MegaStructureUi Editor Receiver Starmap','LogisticsRuntime BeginShip ClampStepSpeed ResolveTripEnergy',
        'StellarVirtualMapping TransformVertices NeedsVirtualMapping ComputeRelativePosition GetDysonSphere','VirtualMappedMesh Draw',
        'MegaEnergyPatches Before Tick Galaxy Contribution','MegaAmmoPatches Silo Ejector','ReceiverPatches Request Insert',
        'VirtualStatsRuntime Physical','VirtualStatsPatches Count','MegaStructureRuntime At Product CanReceive') {
        $class,$methods = $spec.Split(' ')
        foreach ($name in $methods) {
            $body = @($plugin.GetType("DSPCore.$class").Methods | Where-Object Name -eq $name)
            if ($body.Count -ne 1) { throw "Missing steady-state hook $class.$name" }
            $ops = ($body[0].Body.Instructions | ForEach-Object ToString) -join "`n"
            if ($ops -match 'box |newarr |System.Linq.Enumerable|newobj .*DisplayClass.*::\.ctor\(\)') {
                throw "Review allocation in $class.$name"
            }
        }
        Write-Output "[PASS] $class steady paths avoid boxing, arrays, closures and LINQ"
    }
    $count = 0
    foreach ($group in 'WorldIdPatches','FactoryIdPatches','StatisticIdPatches') {
        $patches = $plugin.GetType("DSPCore.$group").Methods.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'HarmonyPatch' }
        foreach ($patch in $patches) {
            $name = $patch.ConstructorArguments[0].Value.FullName
            $method = $patch.ConstructorArguments[1].Value
            $il = Get-MethodIL $name $method
            if (!$il -or $method -ne 'Import' -or $il -notmatch 'BinaryReader') { throw "Invalid target $name.$method" }
            $count++
        }
        Write-Output "[PASS] $group $(@($patches).Count) import targets"
    }
    if ($count -ne 53) { throw "Expected 53 import postfixes, found $count" }
    Assert-IL 'Entity struct read' (Get-MethodIL EntityData Import) 'UnsafeIO::Read<EntityData>'
    Assert-IL 'Signs and entity order' (Get-MethodIL PlanetFactory Import) 'EntityData::Import.*UnsafeIO::Read<SignData>.*PrebuildData::Import.*PowerSystem::Import.*FactorySystem::Import.*PlanetTransport::Import'
    Assert-IL 'Station data before traffic' (Get-MethodIL PlanetTransport Import) 'StationComponent::Import.*DispenserComponent::Import.*RefreshStationTraffic.*RefreshDispenserTraffic'
    Assert-IL 'Property header reads history' (Get-MethodIL GameData ImportGamePropertyData) 'GamePrefsData::Import.*GameHistoryData::Import'
    Assert-IL 'Stored product slots' (Get-MethodIL FactoryProductionStat Import) 'ProductStat::Import.*productIndices.*UnsafeIO::ReadInt32Array'
    Assert-IL 'Stored traffic slots' (Get-MethodIL AstroTrafficStat Import) 'TrafficStat::Import.*itemIndices.*UnsafeIO::ReadInt32Array'
    Assert-IL 'Indexed kill pool' (Get-MethodIL AstroKillStat Import) '2048.*killStatPool.*KillStat::Import'
    Assert-IL 'KillStat stores modelIndex' (Get-MethodIL KillStat Import) 'stfld System.Int32 KillStat::modelIndex'
    Assert-IL 'Production favorites indexed by itemId' (Get-MethodIL UIProductEntry OnFavoriteButtonClick) 'ProductionStatistics::favoriteIds.*UIProductEntryData::itemId'
    Assert-IL 'Kill favorites indexed by modelId' (Get-MethodIL UIKillEntry OnFavoriteButtonClick) 'KillStatistics::favoriteIds.*UIKillEntryData::modelId'
    Assert-IL 'MarkItemBuilt records bare itemId feature' (Get-MethodIL GameHistoryData MarkItemBuilt) 'featureKeys.*HashSet`1<System.Int32>::Add.*AddFeatureValue'
    Assert-IL 'Stored settings' (Get-MethodIL GamePrefsData Import) 'LoadReplicatorMultipliers.*LoadTutorialShowing.*LoadPickFilters.*LoadEnemyDropBans'
    Assert-IL 'History resolves tech before queue' (Get-MethodIL GameHistoryData Import) 'LDB::get_techs.*::Select.*techStates.*set_currentTech.*techQueue.*totalProduction.*totalConsumption'
    Assert-IL 'Assembly recipe and both inventory comparisons' (Get-MethodIL AssemblerComponent Import) 'ReadInt16.*::recipeId.*ReadInt32.*::recipeId.*get_recipes.*::Select.*RecipeExecuteData::requires.*RecipeExecuteData::products.*RecipeExecuteData::requires.*RecipeExecuteData::products'
    Assert-IL 'Lab recipe and inventory' (Get-MethodIL LabComponent Import) '::recipeId.*::techId.*RecipeProto::recipeExecuteData.*::get_Item.*RecipeExecuteData::requires.*RecipeExecuteData::products'
    $generatorUi = Get-MethodIL UIPowerGeneratorWindow _OnUpdate
    foreach ($field in 'curFuelId','curCatalystId') {
        Assert-IL "Generator $field item lookup" $generatorUi "LDB::get_items\(\)\n[^\n]*\n[^\n]*PowerGeneratorComponent::$field\n[^\n]*<ItemProto>::Select"
    }
    Assert-IL 'Generator pre-v8 catalyst fallback' (Get-MethodIL PowerGeneratorComponent Import) '::catalystId\n[^\n]*ldloc.0\n[^\n]*ldc.i4.8\n[^\n]*blt.s (IL_\w+).*ReadInt32\(\)\n[^\n]*::curCatalystId.*\1: ldarg.0\n[^\n]*ldc.i4.0\n[^\n]*::curCatalystId.*CheckOldVersionProductive.*CheckOldVersionCatalyst'
    Assert-IL 'Legacy catalyst derives current ID from mapped stock' (Get-MethodIL PowerGeneratorComponent CheckOldVersionCatalyst) '::catalystId\n[^\n]*stloc.0.*ldloc.0\n[^\n]*stfld [^\n]*::curCatalystId'
    Assert-IL 'Fighters use craft item IDs' (Get-MethodIL ItemProto InitFighterIndices) 'LDB::get_items.*Proto::ID.*PrefabDesc::isCraftUnit.*::Add'
    foreach ($scope in 'Ground','Space') {
        Assert-IL "$scope fighter creation" (Get-MethodIL "Combat${scope}System" NewUnitComponent) 'CraftData::protoId\n[^\n]*stfld System.Int16 UnitComponent::protoId'
        Assert-IL "$scope fighter engagement" (Get-MethodIL UnitComponent "RunBehavior_Engage_$scope") 'UnitComponent::protoId.*ldc.i4 51\d\d'
    }
    Assert-IL 'Disturbing wave carries turret ammunition' (Get-MethodIL TurretComponent Shoot_Disturb) 'TurretComponent::itemId\n[^\n]*stfld System.Int32 LocalDisturbingWave::protoId'
    Assert-IL 'Wave skips empty slots' (Get-MethodIL LocalDisturbingWave Import) '::id\n[^\n]*ldc.i4.0\n[^\n]*ble (IL_\w+).*ReadInt16\(\)\n[^\n]*::protoId.*\1: ret'
    Assert-IL 'Wave persists ammunition on re-save' (Get-MethodIL LocalDisturbingWave Export) '::protoId\n[^\n]*conv.i2\n[^\n]*BinaryWriter::Write\(System.Int16\)'
    Assert-IL 'Storage validates items after grid read' (Get-MethodIL StorageComponent Import) '::itemId.*::filter.*LDB::get_items.*::Select'
    Assert-IL 'Delivery stack limits' (Get-MethodIL DeliveryPackage Import) '::itemId.*StorageComponent::itemStackCount.*::itemId.*ldelem.i4'
    Assert-IL 'Station child imports' (Get-MethodIL StationComponent Import) 'DroneData::Import.*LocalLogisticOrder::Import.*ShipData::Import.*RemoteLogisticOrder::Import.*StationStore::Import.*collectionIds'
    Assert-IL 'Dispenser child imports' (Get-MethodIL DispenserComponent Import) '::filter.*CourierData::Import.*DeliveryLogisticOrder::Import.*DispenserStore::Import'
    Assert-IL 'Cargo contents' (Get-MethodIL CargoContainer Import) 'Cargo::item.*Cargo::item.*Cargo::stack.*Cargo::inc'
    Assert-IL 'Prebuild parameters' (Get-MethodIL PrebuildData Import) '::protoId.*::modelIndex.*::recipeId.*::filterId.*::paramCount.*::parameters'
}
finally { $plugin.Dispose(); $game.Dispose() }

# Run the production matcher on Harmony's actual instructions without installing hooks.
foreach ($lib in 'MonoMod.Utils','MonoMod.RuntimeDetour','0Harmony','BepInEx') { [void][Reflection.Assembly]::LoadFrom("$core/$lib.dll") }
foreach ($lib in 'UnityEngine.CoreModule','UnityEngine.AssetBundleModule','UnityEngine','UnityEngine.UI','Assembly-CSharp') { [void][Reflection.Assembly]::LoadFrom("$managed/$lib.dll") }
$runtime = [Reflection.Assembly]::LoadFrom($dll)
# Only a plugin can bind publicly. The internal entry lets the guard run without a Unity instance.
$bindMethods = @([DSPCore.DspCore].GetMethods() | Where-Object { $_.Name -in 'Bind','Mod' })
if ($bindMethods.Count -ne 1 -or $bindMethods[0].Name -ne 'Bind') { throw 'Expected only the plugin Bind entry point' }
$params = $bindMethods[0].GetParameters()
if ($params.Count -ne 1 -or $params[0].ParameterType -ne [BepInEx.BaseUnityPlugin] -or $params[0].IsOptional -or
    $bindMethods[0].ReturnType -ne [DSPCore.ModContext]) {
    throw 'Bind must take only the plugin and return its context'
}
$bind = [DSPCore.DspCore].GetMethod('Bind', [Reflection.BindingFlags]'Static,NonPublic')
if (!$bind.IsAssembly -or $bind.GetParameters()[0].ParameterType -ne [string]) { throw 'Missing internal binding helper' }
$context = $bind.Invoke($null, @('locale.guard', [Enum]::Parse($runtime.GetType('DSPCore.ModKind',$true), 'Standard'), '', $runtime, $null, [string[]]@()))
$translations = [Collections.Generic.Dictionary[string,string]]::new()
$translations.Add('guard.key', 'sample')
if (![object]::ReferenceEquals($context.Localization.SetTexts('ru-RU', $translations), $context.Localization) -or [DSPCore.ModResources]::Translate('guard.key','1049',$null) -ne 'sample') {
    throw 'ModLocalization.SetTexts did not register Russian translations'
}
Write-Output '[PASS] ModLocalization.SetTexts registers Russian translations'
$type = $runtime.GetType('DSPCore.ImportIdTranspiler', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic,Public'
$abnormal = $runtime.GetType('DSPCore.AchievementRuntimePatches', $true)
$prefix = $abnormal.GetMethod('InitializeDeterminators', $flags)
$field = [AbnormalityLogic].GetField('determinators', [Reflection.BindingFlags]'NonPublic,Instance')
if (!$prefix -or !$field -or $prefix.GetParameters()[0].ParameterType -ne $field.FieldType.MakeByRefType()) { throw 'Invalid determinators field injection' }
$arguments = [object[]]::new($prefix.GetParameters().Length)
if ($prefix.Invoke($null, $arguments) -or $null -eq $arguments[0] -or $arguments[0].Count -ne 0) { throw 'Suppressed initialization left no empty determinator dictionary' }
$first = $arguments[0]
if ($prefix.Invoke($null, $arguments) -or ![object]::ReferenceEquals($first, $arguments[0])) { throw 'Repeated initialization replaced the existing dictionary' }
Write-Output '[PASS] Suppressed abnormality initialization provides a reusable empty dictionary'
$targets = $type.GetField('Targets', $flags).GetValue($null)
$expected = @{ GameHistoryData=6; AssemblerComponent=10; LabComponent=6; StorageComponent=2; DeliveryPackage=1; ControlPanelFilter=1; Bomb_Liquid=1; Bomb_Explosive=1; Bomb_EMCapsule=1 }
$itemFields = @{
    PowerGeneratorComponent = @('curFuelId','fuelId','catalystId','curCatalystId','productId')
    UnitComponent = @('protoId')
    LocalDisturbingWave = @('protoId')
}
foreach ($name in $itemFields.Keys) { $expected[$name] = $itemFields[$name].Count }
$read = [HarmonyLib.PatchProcessor].GetMethod('GetOriginalInstructions', [type[]]@([Reflection.MethodBase],[Reflection.Emit.ILGenerator]))
# Check actual task-table hooks, including worker quiescence on both sides of each callback.
$factoryHooks = $runtime.GetType('DSPCore.PlanetLifecycleRuntimePatches', $true)
$setup = [ThreadManager].GetMethod('SetTaskEnumType', [Reflection.BindingFlags]'NonPublic,Instance')
$ops = $read.Invoke($null, @($setup,$null))
$patched = @($factoryHooks.GetMethod('AddFactoryPhases',$flags).Invoke($null, (,$ops)))
$values = @($patched | Where-Object { $_.operand.Name -eq 'TaskValues' })
$names = @($patched | Where-Object { $_.operand.Name -eq 'TaskName' })
if ($values.Count -ne 1 -or $names.Count -ne 1 -or $patched.Count -ne $ops.Count) { throw 'Unexpected scheduler rewrite' }
$tasks = $values[0].operand.Invoke($null, (,[EGameLogicTask]))
$native = [Enum]::GetValues([EGameLogicTask]) | ForEach-Object { [int]$_ }
if ((($tasks | Where-Object { $_ -notin 1710,1810 }) -join ',') -ne ($native -join ',')) { throw 'Native tick order changed' }
foreach ($slot in 1710,1810) {
    $i = [Array]::IndexOf($tasks, $slot)
    $next = if ($slot -eq 1710) { 1751 } else { 2000 }
    if ($i -lt 1 -or $tasks[$i-1] -ne ($slot - 10) -or $tasks[$i+1] -ne $next -or
        $names[0].operand.Invoke($null,@([EGameLogicTask],$slot)) -notlike 'DSPCore*') { throw "Unsafe task position $slot" }
    Write-Output "[PASS] Main-only phase $slot between native barrier $($slot - 10) and worker task $next"
}
# Run the real simulation transforms and verify call counts and branch targets without patching Unity.
$simulation = @(
    'AssemblerComponent InternalUpdate RecipeProjectionPatches InternalUpdateTranspiler ProduceProducts 1',
    'AssemblerComponent InternalUpdate RecipeProjectionPatches InternalUpdateTranspiler ProduceExtraProducts 1',
    'InserterComponent InternalUpdate RecipeSlotRuntimePatches InserterInternalUpdateTranspiler HasNeedFromSlot5 3',
    'InserterComponent InternalUpdate_Bidirectional RecipeSlotRuntimePatches InserterBidirectionalTranspiler HasNeedFromSlot5 3',
    'InserterComponent InternalUpdateNoAnim RecipeSlotRuntimePatches InserterNoAnimTranspiler HasNeedFromSlot5 3',
    'UIItemTip SetTip RecipeProjectionPatches SetTipTranspiler ResolveRecipeDescription 1',
    'UIPlanetDetail OnPlanetDataSet VeinRuntimePatches PatchPlanetDetailVeinEnumLimit GetActiveVeinTypeCount 1',
    'UIStarDetail OnStarDataSet VeinRuntimePatches PatchStarDetailVeinEnumLimit GetActiveVeinTypeCount 1',
    'UIPlanetDetail OnPlanetDataSet VeinRuntimePatches PatchPlanetDetailVeinEnumLimit NextPlanetNormalIndex 1',
    'UIPlanetDetail OnPlanetDataSet VeinRuntimePatches PatchPlanetDetailVeinEnumLimit NextDetailVeinId 1',
    'UIStarDetail OnStarDataSet VeinRuntimePatches PatchStarDetailVeinEnumLimit IsNormalDetailVein 2',
    'UIStarDetail OnStarDataSet VeinRuntimePatches PatchStarDetailVeinEnumLimit NextDetailVeinId 1',
    'UIStarDetail RefreshDynamicProperties VeinRuntimePatches PatchDetailVeinVisibility IsRareDetailVein 2',
    'UIPlanetDetail RefreshDynamicProperties VeinRuntimePatches PatchDetailVeinVisibility IsRareDetailVein 2',
    'UIPlanetDetail OnPlanetDataSet VeinRuntimePatches PatchPlanetDetailVeinEnumLimit GetMiningItem 2',
    'UIStarDetail OnStarDataSet VeinRuntimePatches PatchStarDetailVeinEnumLimit GetMiningItem 1',
    'UILabWindow _OnUpdate RecipeSlotRuntimePatches LabCenterSlot SetCenterActive 1',
    'LabComponent InternalUpdateResearch MatrixRuntimePatches InternalUpdateResearchTranspiler ResearchSpeedLimit 1',
    'LabComponent UpdateOutputToNext MatrixRuntimePatches UpdateOutputToNextTranspiler TransferMatrixToNext 1',
    'LabComponent InternalUpdateAssemble MatrixRuntimePatches InternalUpdateAssembleTranspiler ProductShaderSlot 1',
    'FactorySystem GameTickLabResearchMode MatrixRuntimePatches GameTickLabResearchModeTranspiler ResearchSpeed 1',
    'FactorySystem GameTickLabResearchMode MatrixRuntimePatches GameTickLabResearchModeTranspiler ShaderDelta 1',
    'FactorySystem GameTickLabResearchMode MatrixRuntimePatches GameTickLabResearchModeTranspiler MatrixIndexOrDelta 1',
    'GameHistoryData Import MatrixRuntimePatches HistoryImportTranspiler MatrixIndexOrDelta 1',
    'LabMatrixEffect Update MatrixRuntimePatches LabMatrixEffectUpdateTranspiler EffectCubeIndex 1',
    'PlanetFactory InsertInto MatrixRuntimePatches InsertByEntity MatrixCount 1',
    'PlanetFactory InsertInto MatrixRuntimePatches InsertByTarget MatrixCount 1',
    'PlanetFactory InsertInto MegaAmmoPatches InsertEntity SiloNeed 1',
    'PlanetFactory InsertInto MegaAmmoPatches InsertTyped SiloNeed 1',
    'StationComponent InternalTickRemote LogisticsRuntimePatches Remote BeginShip 1',
    'PowerSystem RequestDysonSpherePower ReceiverPatches Demand Request 1',
    'PowerGeneratorComponent GameTick_Gamma ReceiverPatches Output Insert 6',
    'DysonSphere BeforeGameTick MegaEnergyPatches Generation Contribution 1',
    'DysonSphere get_energyDFHivesDebuffCoef MegaEnergyPatches Breakdown Swarm 1',
    'UIDEPowerDesc UpdateUI MegaEnergyPatches Display Swarm 1',
    'TrafficStatistics Export VirtualStatsPatches Traffic ExportLength 1',
    'AstroItemProductionStatPlan TrackingTarget VirtualStatsView TrackProduction TrackingId 5',
    'AstroStorageStatPlan TrackingTarget VirtualStatsView TrackStorage TrackingId 5',
    'UIReferenceSpeedTip SetTip VirtualStatsView Tip AddSpeeds 1')
foreach ($name in 'PrepareTick','PrepareTick_Parallel','GameTick','GameTick_Parallel') {
    $copies = if ($name.StartsWith('Prepare')) { 1 } else { 3 }
    $simulation += "ProductionStatistics $name VirtualStatsPatches+Production Transpiler Physical $copies"
}
$projection = $runtime.GetType('DSPCore.VirtualStatsView+Projection',$true)
$projected = @($projection.GetMethod('TargetMethods',$flags).Invoke($null,$null))
if ($projected.Count -ne 12) { throw 'Missing statistics projection target' }
$projectionAfter = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($projection.GetMethod('Transpiler',$flags)).after
if ($projectionAfter -notcontains 'dsp.nebula-multiplayer') { throw 'VirtualStatsView+Projection must run after dsp.nebula-multiplayer' }
Write-Output '[PASS] VirtualStatsView+Projection runs after dsp.nebula-multiplayer'
foreach ($m in $projected) { $simulation += "$($m.DeclaringType.Name) $($m.Name) VirtualStatsView+Projection Transpiler Planet 1" }
foreach ($spec in $simulation) {
    $class,$name,$patchType,$patch,$call,$count = $spec.Split(' ')
    if ($name -eq 'InsertInto') {
        $firstType = if ($patch -in 'InsertByEntity','InsertEntity') { [int] } else { [uint32] }
        $method = [PlanetFactory].GetMethod($name,[type[]]@($firstType,[int],[int],[byte],[byte],[byte].MakeByRefType()))
    } else {
        $method = [TechProto].Assembly.GetType($class,$true).GetMethod($name,[Reflection.BindingFlags]'Public,NonPublic,Instance')
    }
    $generator = [Reflection.Emit.DynamicMethod]::new('guard',[void],[type[]]@()).GetILGenerator()
    $il = $read.Invoke($null,@($method,$generator))
    $originalLabels = @($il | ForEach-Object { $_.labels } )
    $params = [object[]]::new(1)
    $params[0] = $il
    if ($patch -in 'Remote','InternalUpdateTranspiler') { $params += $generator }
    if ($patchType -like '*Projection') { $params += $method }
    $out = @($runtime.GetType("DSPCore.$patchType",$true).GetMethod($patch,$flags).Invoke($null,$params))
    $sites = @($out | Where-Object { $_.opcode.Name -eq 'call' -and $_.operand.Name -eq $call }).Count
    if ($sites -ne [int]$count) { throw "Unexpected $call count $sites in $class.$name" }
    $labels = [Collections.Generic.HashSet[Reflection.Emit.Label]]::new()
    foreach ($op in $out) { foreach ($label in $op.labels) { if (!$labels.Add($label)) { throw "Repeated label in $class.$name" } } }
    foreach ($label in $originalLabels) { if (!$labels.Contains($label)) { throw "Lost label in $class.$name" } }
    foreach ($op in $out) {
        if ($op.operand -is [Reflection.Emit.Label] -and !$labels.Contains($op.operand)) { throw "Missing branch in $class.$name" }
    }
    if ($patchType -eq 'MegaAmmoPatches') {
        if (@($out | Where-Object { $_.opcode.Name -eq 'call' -and $_.operand.Name -eq 'EjectorNeed' }).Count -ne 1) {
            throw "Missing or repeated ejector check in $patch"
        }
        # Harmony may assign separate labels to branches that share a destination.
        $transpiler = $runtime.GetType('DSPCore.MegaAmmoPatches',$true).GetMethod($patch,$flags)
        foreach ($case in 'alias','shared','different','missing') {
            $source = $read.Invoke($null,@($method,$generator))
            $field = $source | Where-Object { $_.opcode.Name -eq 'ldfld' -and $_.operand.Name -eq 'bulletId' -and $_.operand.DeclaringType -eq [SiloComponent] }
            $i = $source.IndexOf($field)
            if ($i -lt 9) { throw "Missing silo in $patch" }
            $label = $source[$i-6].operand
            $target = $source | Where-Object { $_.labels.Contains($label) }
            $other = $generator.DefineLabel()
            switch ($case) {
                'alias' { $target.labels.Add($other) }
                'shared' { $other = $label }
                'different' { $source[$i].labels.Add($other) }
            }
            $source[$i+2].operand = $other
            try {
                $null = $transpiler.Invoke($null,(,$source))
                if ($case -in 'different','missing') { throw "$patch accepted $case branch target" }
            } catch {
                if ($case -in 'alias','shared' -or $_.Exception.GetBaseException().Message -notlike 'Unexpected launcher insertion checks for SiloComponent*') { throw }
            }
        }
        Write-Output "[PASS] $patch launcher branches accept only a shared destination"
    }
    if ($call -eq 'ProduceExtraProducts') {
        $site = $out | Where-Object { $_.opcode.Name -eq 'call' -and $_.operand.Name -eq $call }
        $branch = $out[[array]::IndexOf($out, $site) + 1]
        if ($branch.opcode.Name -ne 'brtrue') { throw 'Extra product accounting must branch on success' }
        $resume = $out | Where-Object { $_.labels.Contains($branch.operand) }
        $i = [array]::IndexOf($out, $resume)
        if ($i -lt 0 -or $out[$i].opcode.Name -ne 'ldarg.0' -or $out[$i+1].opcode.Name -ne 'ldarg.0' -or $out[$i+2].operand.Name -ne 'extraCycleCount') {
            throw 'Extra production skipped the receiver needed by stfld extraCycleCount'
        }
    }
    if ($patchType -like '*Projection' -and $class -ne 'UIStorageCountTip') {
        $filters = @($il | Where-Object { $_.opcode.Name -eq 'ldfld' -and $_.operand.Name -eq 'astroFilter' }).Count
        $guarded = @($out | Where-Object { $_.operand.Name -eq 'AvailableFilter' }).Count
        if (!$filters -or $guarded -ne $filters) { throw "Missing removed-source fallback in $class.$name" }
    }
    if ($patch -eq 'Remote' -and @($out | Where-Object { $_.operand.Name -eq 'ClampStepSpeed' }).Count -ne 1) { throw 'Missing destination clamp' }
    Write-Output "[PASS] $class.$name $sites $call calls, $($labels.Count) labels resolved"
}
# Harmony rebuilds the method from its original instructions when another patch is installed.
$slots = $runtime.GetType('DSPCore.RecipeSlotRuntimePatches',$true)
foreach ($kind in @('Int','UInt')) {
    $pick = @([PlanetFactory].GetMethods() | Where-Object { $_.Name -eq 'PickFrom' -and $_.GetParameters()[0].ParameterType.Name -eq "${kind}32" })
    if ($pick.Count -ne 1) { throw "Missing $kind PickFrom overload" }
    $inputIL = $read.Invoke($null,@($pick[0].PSObject.BaseObject,$null))
    $patch = $slots.GetMethod("PickFrom${kind}Transpiler",$flags)
    if (!$patch) { throw "PickFrom $kind still tests only six bullet needs" }
    $outputIL = @($patch.Invoke($null,(,$inputIL)))
    $sites = @(for ($i = 0; $i -lt $outputIL.Count; $i++) {
        if ($outputIL[$i].operand.Name -eq 'MatchesBulletNeedTail') { $i }
    })
    if ($sites.Count -ne 2) { throw "Unexpected $kind PickFrom bullet sites" }
    foreach ($site in $sites) {
        $branch = $outputIL[$site + 2]
        if ($branch.opcode.Name -notlike 'brfalse*' -or $outputIL[$site + 9].operand.Name -ne 'TakeOneBulletUnsafe' -or
            !$outputIL[$site + 14].labels.Contains($branch.operand)) { throw "Broken $kind PickFrom bullet branch at $site" }
    }
    Write-Output "[PASS] PickFrom $kind extends both bullet checks and preserves failure targets"
}
$click = [UILabWindow].GetMethod('OnItemButtonClick',[Reflection.BindingFlags]'NonPublic,Instance')
$clickIL = $read.Invoke($null,@($click,$null))
$matrixReads = @($clickIL | Where-Object { $_.operand.Name -eq 'matrixProtos' }).Count
$clickOut = @($slots.GetMethod('LabClickTranspiler',$flags).Invoke($null,(,$clickIL)))
$bounds = @(for ($i = 0; $i -lt $clickOut.Count - 1; $i++) {
    if ($clickOut[$i].operand.Name -eq 'itemButtons' -and $clickOut[$i + 1].opcode.Name -eq 'ldlen') { $i }
})
if ($bounds.Count -ne 1 -or @($clickOut | Where-Object { $_.operand.Name -eq 'matrixProtos' }).Count -ne ($matrixReads - 1)) {
    throw 'Unexpected lab button bounds or matrix lookup'
}
Write-Output '[PASS] UILabWindow click uses button count and retains research matrix lookups'
$inserterIL = $read.Invoke($null,@([InserterComponent].GetMethod('InternalUpdate'),$null))
[void]$slots.GetMethod('InserterInternalUpdateTranspiler',$flags).Invoke($null,(,$inserterIL))
$siteCount = $slots.GetField('PatchedInserterNeedCheckCount',$flags).GetValue($null)
if ($siteCount -ne 9) { throw "Inserter sites after repatch: $siteCount" }
Write-Output '[PASS] InserterComponent retains 9 sites after repatching InternalUpdate'
# Check the actual Harmony transforms, including unchanged queue slots and preservation of branch labels.
foreach ($spec in @(
    'UIReplicatorWindow _OnCreate RecipeCapacity 3 0', 'UILootFilter _OnCreate LootCapacity 3 0',
    'UIReplicatorWindow RefreshRecipeIcons Grid 2 0', 'UIReplicatorWindow TestMouseRecipeIndex Grid 2 0',
    'UIReplicatorWindow SetSelectedRecipeIndex Grid 2 0', 'UIReplicatorWindow _OnUpdate Grid 2 0',
    'UILootFilter RefreshIcons Grid 5 1', 'UILootFilter TestMouseIndex Grid 4 0', 'UILootFilter _OnUpdate Grid 2 0',
    'UILootFilter RepositionGridText Grid 2 0', 'UILootFilter OnPickAllButtonClick Grid 0 1',
    'UILootFilter OnPickNoneButtonClick Grid 0 1', 'UIPerformancePanel RefreshCpuStatTexts Refresh 1 0')) {
    $class, $name, $patch, $expectedSites, $expectedPages = $spec.Split(' ')
    $patchType = if ($patch -eq 'Refresh') { 'ProfilerRuntimePatches' } else { 'PickerSurfaceUpgrade' }
    $method = ([TechProto].Assembly.GetType($class, $true)).GetMethod($name, [Reflection.BindingFlags]'Public,NonPublic,Instance')
    $il = $read.Invoke($null, @($method,$null))
    $before = ($il | ForEach-Object { $_.labels.Count } | Measure-Object -Sum).Sum
    if ($patch -eq 'Grid') { $patch = $class + $name }
    $out = @($runtime.GetType("DSPCore.$patchType", $true).GetMethod($patch,$flags).Invoke($null, (,$il)))
    $after = ($out | ForEach-Object { $_.labels.Count } | Measure-Object -Sum).Sum
    $sites = @($out | Where-Object { $_.operand.Name -in 'columns','lootColumns','AppendRows' -or ($_.opcode.Name -eq 'ldc.i4' -and $_.operand -in 891) }).Count
    $rowField = if ($class -eq 'UILootFilter') { 'lootRows' } else { 'rows' }
    $expectedRows = [int]("$class.$name" -in 'UIReplicatorWindow.RefreshRecipeIcons','UIReplicatorWindow.TestMouseRecipeIndex','UILootFilter.RefreshIcons','UILootFilter.TestMouseIndex')
    $rowSites = @($out | Where-Object { $_.opcode.Name -eq 'ldsfld' -and $_.operand.Name -ceq $rowField }).Count
    if ($rowSites -ne $expectedRows) { throw "Unexpected $rowField sites in $class.$name ($rowSites vs $expectedRows)" }
    $pagesChanged = @($out | Where-Object { $_.operand.Name -eq 'LootPage' }).Count
    if ($before -ne $after -or $sites -ne [int]$expectedSites -or $pagesChanged -ne [int]$expectedPages) {
        throw "Unexpected transform $class.$name ($sites sites, $pagesChanged page mappings, $before -> $after labels)"
    }
    Write-Output "[PASS] $class.$name $sites sites, $rowSites row bounds, $pagesChanged page mappings, $after labels preserved"
}
$pickerRuntime = $runtime.GetType('DSPCore.PickerRuntime', $true)
foreach ($class in 'UIItemPicker','UIRecipePicker','UISignalPicker','UISignalTagPicker') {
    $method = ([TechProto].Assembly.GetType($class, $true)).GetMethod('_OnUpdate', [Reflection.BindingFlags]'Public,NonPublic,Instance')
    $il = $read.Invoke($null, @($method,$null))
    $before = ($il | ForEach-Object { $_.labels.Count } | Measure-Object -Sum).Sum
    $columns = @($il | Where-Object { $_.opcode.Name -eq 'ldc.i4.s' -and $_.operand -eq 14 }).Count
    $patch = if ($class -eq 'UISignalTagPicker') { 'ReplaceSignalTagUpdateGridConstants' } else { 'ReplaceUpdateColumnConstants' }
    $out = @($pickerRuntime.GetMethod($patch,$flags).Invoke($null, (,$il)))
    $after = ($out | ForEach-Object { $_.labels.Count } | Measure-Object -Sum).Sum
    $sites = @($out | Where-Object { $_.operand.Name -eq 'GetRuntimeColumnCount' }).Count
    if ($before -ne $after -or !$columns -or $sites -ne $columns) { throw "Unexpected picker transformation in $class" }
    Write-Output "[PASS] $class._OnUpdate $sites dynamic column sites, $after labels preserved"
}
# Exercise each actual tech transpiler against the installed game, including all six picker branches.
$pages = $runtime.GetType('DSPCore.TechPagePatches', $true)
foreach ($spec in 'UITechTree _OnOpen Open 1','UITechTree OnPageChanged ChangePage 1',
    'UITechTree _OnUpdate Update 2','UITechTree _OnLateUpdate LateUpdate 2',
    'UISignalPicker RefreshIcons Signals 3','UISignalTagPicker RefreshIcons Tags 3','GD_GroupUpgrade CheckUpgradeTech UpgradeGoal 1') {
    $class, $name, $patch, $count = $spec.Split(' ')
    $method = ([TechProto].Assembly.GetType($class, $true)).GetMethod($name, [Reflection.BindingFlags]'Public,NonPublic,Instance')
    $il = $read.Invoke($null, @($method,$null))
    $original = @($il | ForEach-Object { $_.ToString() })
    $out = $pages.GetMethod($patch,$flags).Invoke($null, (,$il))
    $sites = 0
    for ($i = 0; $i -lt $il.Count; $i++) {
        if ($out[$i].opcode -ne [Reflection.Emit.OpCodes]::Call -or $out[$i].operand.Name -ne 'PageForId') { continue }
        $sites++
        $limit = if ($count -eq '3' -and $sites -eq 1) { 1999 } else { 2000 }
        $source = if ($patch -in 'Open','ChangePage') { 'get_currentTech' }
            elseif ($patch -in 'Update','LateUpdate') { 'get_Key' }
            elseif ($patch -eq 'UpgradeGoal') { 'ldloc.2' } else { 'Proto::ID' }
        if ($original[$i-1] -notmatch $source) { throw "Unexpected ID source in $class.$name at $i" }
        $jump = if ($limit -eq 1999) { 'bgt' } elseif ($patch -eq 'UpgradeGoal') { 'ble' } else { 'blt' }
        $newJump = if ($limit -eq 1999) { 'brtrue' } else { 'brfalse' }
        if ($original[$i] -notmatch "ldc.i4 $limit" -or $original[$i+1] -notmatch $jump -or
            $out[$i+1].opcode.Name -ne $newJump -or $out[$i+1].ToString() -ne ($original[$i+1] -replace "$jump(\.s)?",$newJump)) {
            throw "Unexpected page branch in $class.$name at $i"
        }
    }
    if ($out.Count -ne $original.Count -or $sites -ne [int]$count) { throw "Unexpected page sites in $class.$name" }
    Write-Output "[PASS] $class.$name $sites page branches with preserved targets"
}
foreach ($target in $targets) {
    $name = $target.DeclaringType.Name
    $il = $read.Invoke($null, @($target,$null))
    $original = $il.ToArray()
    $labels = ($original | ForEach-Object { $_.labels.Count } | Measure-Object -Sum).Sum
    if ($itemFields.ContainsKey($name)) { $before = ($original | ForEach-Object ToString) -join "`n" }
    $out = $type.GetMethod('Plan',$flags).Invoke($null,@($il,$target.DeclaringType))
    $sites = $out.Count - $original.Length
    if ($sites -ne $expected[$name]) { throw "Unexpected $name conversion count $sites" }
    $expected.Remove($name)
    $after = ($out | ForEach-Object { $_.labels.Count } | Measure-Object -Sum).Sum
    if ($labels -ne $after) { throw "Lost labels in $name" }
    if ($itemFields.ContainsKey($name) -and $before -cne (($original | ForEach-Object ToString) -join "`n")) {
        throw "Changed original instructions or branch targets in $name"
    }
    # Break each individual read while leaving the other branches intact.
    $cursor = 0
    $mappedFields = @()
    foreach ($op in $out) {
        if ($cursor -lt $original.Length -and [object]::ReferenceEquals($original[$cursor],$op)) { $cursor++; continue }
        if ($op.opcode -ne [Reflection.Emit.OpCodes]::Call -or $op.operand.DeclaringType -ne $type -or
            $original[$cursor-1].operand.DeclaringType -ne [IO.BinaryReader]) { throw "Unexpected insertion in $name" }
        if ($itemFields.ContainsKey($name)) {
            $store = $original[$cursor]
            if ($op.operand.Name -cne 'Item' -or $store.opcode.Name -ne 'stfld' -or $store.operand.DeclaringType -ne $target.DeclaringType) {
                throw "Unexpected item conversion in $name at $cursor"
            }
            $mappedFields += $store.operand.Name
        }
        $broken = [Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($original)
        $broken[$cursor-1] = [HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Nop, $null)
        if ($name -eq 'LocalDisturbingWave') { $brokenWave = $broken }
        try { [void]$type.GetMethod('Plan',$flags).Invoke($null,@($broken,$target.DeclaringType)); throw "Accepted missing $name read at $cursor" }
        catch [System.Management.Automation.MethodInvocationException] { if ($_.Exception.GetBaseException().Message -notmatch 'matched \d+, expected') { throw } }
    }
    if ($cursor -ne $original.Length) { throw "Replaced original instructions in $name" }
    if ($itemFields.ContainsKey($name) -and ($mappedFields -join ',') -cne ($itemFields[$name] -join ',')) {
        throw "Unexpected mapped fields in $name import: $mappedFields"
    }
    Write-Output "[PASS] $name $sites mapped reads, $labels labels preserved, each missing read rejected"
}
if ($expected.Count) { throw 'Missing import transpiler' }

# Exercise the same mapper across load boundaries, including a failed Harmony rebuild.
$entryType = $runtime.GetType('DSPCore.ProtoIdEntry', $true)
$snapshotType = $runtime.GetType('DSPCore.ProtoIdSnapshot', $true)
function New-ItemSnapshot([int]$first, [int]$second) {
    $ctor = $entryType.GetConstructor([Reflection.BindingFlags]'Instance,NonPublic', $null,
        [type[]]@([DSPCore.ProtoKind],[string],[string],[int],[int],[string]), $null)
    if (!$ctor.IsAssembly) { throw 'Expected internal proto entry construction' }
    $entries = [Array]::CreateInstance($entryType, 2)
    $entries[0] = $ctor.Invoke(@([DSPCore.ProtoKind]::Item,'mod.a','fuel',$first,1,''))
    $entries[1] = $ctor.Invoke(@([DSPCore.ProtoKind]::Item,'mod.b','ammo',$second,1,''))
    [Activator]::CreateInstance($snapshotType, (,$entries))
}
$mapCtor = [DSPCore.ProtoIdRemapTable].GetConstructor([Reflection.BindingFlags]'Instance,NonPublic', $null,
    [type[]]@($snapshotType,$snapshotType), $null)
$swap = $mapCtor.Invoke(@((New-ItemSnapshot 9001 9002),(New-ItemSnapshot 9002 9001)))
$load = $runtime.GetType('DSPCore.ProtoIdLoadContext',$true)
$begin = $load.GetMethod('Begin',$flags)
$clear = $load.GetMethod('Clear',$flags)
$item = $type.GetMethod('Item',$flags)
$unavailable = $load.GetProperty('Unavailable',$flags)
$initial = $unavailable.GetValue($null)
try {
    $unavailable.SetValue($null,$null)
    $begin.Invoke($null,@($swap))
    if ($item.Invoke($null,@(9001)) -ne 9002 -or $item.Invoke($null,@(9002)) -ne 9001 -or
        $item.Invoke($null,@(0)) -ne 0 -or $item.Invoke($null,@(1804)) -ne 1804) { throw 'Incorrect item swap or vanilla mapping' }
    $clear.Invoke($null,$null)
    if ($item.Invoke($null,@(9001)) -ne 9001) { throw 'Item mapping survived load cleanup' }
    try { $type.GetMethod('Rewrite',$flags).Invoke($null,@($brokenWave,[LocalDisturbingWave].GetMethod('Import'))); throw 'Accepted broken wave import' }
    catch [System.Management.Automation.MethodInvocationException] { if ($_.Exception.GetBaseException().Message -notmatch 'LocalDisturbingWave.Import protoId matched 0') { throw } }
    try { $begin.Invoke($null,@($swap)); throw 'Allowed changed load after failed wave rewrite' }
    catch [System.Management.Automation.MethodInvocationException] { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
    $begin.Invoke($null,(,$null))
    Write-Output '[PASS] Item swap and cleanup, broken wave rewrite blocks only changed loads'
}
finally { $clear.Invoke($null,$null); $unavailable.SetValue($null,$initial) }
