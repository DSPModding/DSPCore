# Read the installed game assembly without loading the game or executing Unity code.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
[void][Reflection.Assembly]::LoadFrom((Join-Path $paths.ProfileDir 'BepInEx/core/Mono.Cecil.dll'))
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
    Assert-IL 'Battle base filter bank and fighter offset' $paramsIL 'StorageComponent/GRID::filter.*ldc.i4.s 70.*ldc.i4.s 10.*ldc.i4.7\n[^\n]*: add.*ModuleFighter::itemId'
    Assert-IL 'Station item stride' $paramsIL 'ldc.i4.6\n[^\n]*: mul\n[^\n]*: add\n[^\n]*\n[^\n]*StationComponent::storage.*StationStore::itemId'
    $save = Get-MethodIL GameSave SaveCurrentGame
    Assert-IL 'Save footer precedes length backfill' $save 'ldloc.s (V_\d+)\n[^\n]*GameData::Export\(System.IO.BinaryWriter\)(?:\n[^\n]*){1,6}Stream::get_Position.*Stream::Seek.*ldloc.s \1\n[^\n]*\n[^\n]*BinaryWriter::Write\(System.Int64\)'
    if ([regex]::Matches($save, 'GameData::Export\(').Count -ne 1) { throw 'Ambiguous save site' }
    $header = Get-MethodIL GameSave ReadHeaderAndDescAndProperty
    Assert-IL 'Header checks length then reads metadata' $header 'Stream::get_Length.*BinaryReader::ReadInt64.*GameData::ImportGameDesc.*GameData::ImportGamePropertyData'
    if (($header -split 'GameData::ImportGamePropertyData')[-1] -match 'get_Length|get_Position|BinaryReader::Read') { throw 'Re-audit header EOF check' }
    Assert-IL 'Load path precedes world import' (Get-MethodIL GameSave LoadCurrentGame) 'ValidPathedFileName.*ValidFileName.*get_gameSaveFolder.*GameSave::saveExt.*GameData::Import\('
}
finally { $game.Dispose() }
