# Run with Windows PowerShell against a built preloader and the unpatched game assembly.
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
$core = Join-Path $paths.ProfileDir 'BepInEx/core'
$managed = Join-Path $paths.DSPGameDir 'DSPGAME_Data/Managed'
[void][Reflection.Assembly]::LoadFrom("$core/Mono.Cecil.dll")
[void][Reflection.Assembly]::LoadFrom("$core/BepInEx.dll")
[void][Reflection.Assembly]::LoadFrom("$root/DSPCore.Preloader/bin/$Configuration/DSPCore.Preloader.dll")
if (([DSPCore.Preloader.Preloader]::TargetDLLs -join ',') -cne 'Assembly-CSharp.dll') { throw 'Unexpected preloader targets' }

function Get-GameField($module, [string]$type, [string]$name) {
    $fields = @($module.GetType($type).Fields | Where-Object Name -CEQ $name)
    if ($fields.Count -ne 1) { throw "Expected one $type.$name, found $($fields.Count)" }
    return $fields[0]
}

function Get-EntityLayout($module) {
    $fields = $module.GetType('EntityData').Fields
    if (!$fields.Count) { throw 'Missing vanilla EntityData fields' }
    return ($fields | ForEach-Object { "$($_.Attributes) $($_.FullName)" }) -join "`n"
}

function Assert-Injections($module, [string]$entityLayout, [bool]$defer) {
    if ((Get-EntityLayout $module) -cne $entityLayout) { throw 'EntityData layout changed' }
    $pointType = (Get-GameField $module PlanetData birthResourcePoint0).FieldType.FullName
    foreach ($index in 2..4) {
        $point = Get-GameField $module PlanetData "birthResourcePoint$index"
        if (!$point.IsPublic -or $point.IsStatic -or $point.FieldType.FullName -cne $pointType) {
            throw "PlanetData.birthResourcePoint$index must match the vanilla point type"
        }
    }
    $enums = @{ EItemType = 100; EAmmoType = 100 }
    if ($defer) {
        if ($module.GetType('PrefabDesc').Fields.Name -ccontains 'customData' -or
            $module.GetType('ERecipeType').Fields.Name -ccontains 'Custom') {
            throw 'DSPCore took a field owned by the active CommonAPIPreloader'
        }
    } else {
        $data = Get-GameField $module PrefabDesc customData
        if (!$data.IsPublic -or $data.IsStatic -or $data.FieldType.FullName -cne 'System.Collections.Generic.Dictionary`2<System.String,System.Object>') {
            throw 'Unexpected PrefabDesc.customData signature'
        }
        $enums.ERecipeType = 20
    }
    foreach ($name in $enums.Keys) {
        $field = Get-GameField $module $name Custom
        $underlying = (Get-GameField $module $name 'value__').FieldType.FullName
        if (!$field.IsPublic -or !$field.IsLiteral -or !$field.IsStatic -or $field.FieldType.FullName -cne $name -or
            !$field.HasConstant -or $field.Constant.GetType().FullName -cne $underlying -or $field.Constant -ne $enums[$name]) {
            throw "Unexpected $name.Custom literal or storage type"
        }
    }
}

function Test-Injections([bool]$defer) {
    $resolver = [Mono.Cecil.DefaultAssemblyResolver]::new()
    $resolver.AddSearchDirectory($managed)
    $resolver.AddSearchDirectory($core)
    $options = [Mono.Cecil.ReaderParameters]::new()
    $options.AssemblyResolver = $resolver
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$managed/Assembly-CSharp.dll", $options)
    $stream = [IO.MemoryStream]::new()
    try {
        $module = $assembly.MainModule
        $layout = Get-EntityLayout $module
        foreach ($name in 'PrefabDesc','ERecipeType','EItemType','EAmmoType','PlanetData') {
            if (!$module.GetType($name)) { throw "Missing game type $name" }
        }
        if ($module.GetType('PrefabDesc').Fields.Name -ccontains 'customData' -or
            $module.GetType('PlanetData').Fields.Name -cmatch '^birthResourcePoint[234]$' -or
            ($module.GetType('ERecipeType').Fields.Name + $module.GetType('EItemType').Fields.Name + $module.GetType('EAmmoType').Fields.Name) -ccontains 'Custom') {
            throw 'The game assembly already contains preloader fields. Use the original Managed directory.'
        }
        [DSPCore.Preloader.Preloader]::Patch($assembly)
        Assert-Injections $module $layout $defer
        [DSPCore.Preloader.Preloader]::Patch($assembly)
        $assembly.Write($stream)
        $stream.Position = 0
        $saved = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($stream)
        try { Assert-Injections $saved.MainModule $layout $defer } finally { $saved.Dispose() }
        Write-Output "[PASS] $Configuration preloader, active CommonAPI=$defer, repeated patch and in-memory round trip"
    } finally {
        $stream.Dispose()
        $assembly.Dispose()
        $resolver.Dispose()
    }
}

# Exercise the real patcher discovery code in a private directory, independent of installed patchers.
$property = [BepInEx.Paths].GetProperty('PatcherPluginPath')
if (!$property.GetSetMethod($true)) { $property = [BepInEx.Paths].GetProperty('BepInExRootPath') }
$setter = $property.GetSetMethod($true)
if (!$setter) { throw 'Cannot isolate BepInEx.Paths.PatcherPluginPath in this BepInEx version' }
$previous = $property.GetValue($null, $null)
$temp = [IO.Path]::Combine($root, '.codex', 'tmp', [Guid]::NewGuid().ToString('N'))
try {
    [void]$setter.Invoke($null, [object[]]@($temp))
    $patchers = [BepInEx.Paths]::PatcherPluginPath
    if ($patchers -ne $temp -and $patchers -ne (Join-Path $temp 'patchers')) { throw 'Patcher directory was not isolated' }
    [void][IO.Directory]::CreateDirectory("$patchers/CommonAPI")
    $marker = "$patchers/CommonAPI/CommonAPIPreloader.dll"
    [IO.File]::WriteAllBytes("$marker.old", [byte[]]@())
    Test-Injections $false
    [IO.File]::Move("$marker.old", $marker)
    Test-Injections $true
} finally {
    [void]$setter.Invoke($null, [object[]]@($previous))
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
