# Verify installed targets independently of the logic-test doubles.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
$bep = Join-Path $paths.ProfileDir 'BepInEx'
[void][Reflection.Assembly]::LoadFrom("$bep/core/Mono.Cecil.dll")
function Verify-Library($path, $contracts) {
    $module = [Mono.Cecil.ModuleDefinition]::ReadModule("$bep/plugins/$path")
    try {
        foreach ($name in $contracts.Keys) {
            $type = $module.GetType($name)
            if (!$type) { throw "Missing $name" }
            foreach ($member in $contracts[$name]) {
                if ($member -notmatch '\(') {
                    if ($type.Fields.Name -notcontains $member) { throw "Missing $name.$member" }
                    continue
                }
                $matches = @($type.Methods | Where-Object {
                    ($_.Name + '(' + (($_.Parameters | ForEach-Object { $_.ParameterType.Name }) -join ',') + ')') -ceq $member
                })
                if ($matches.Count -ne 1) { throw "Changed $name.$member" }
            }
        }
        Write-Output "[PASS] $($module.Assembly.Name.FullName)"
    } finally { $module.Dispose() }
}
Verify-Library 'CommonAPI-CommonAPI/CommonAPI.dll' @{
    'CommonAPI.Systems.TabSystem' = 'tabsRegistry','RegisterTab(String,TabData)','GetTabId(String)','GetAllTabs()'
    'CommonAPI.Systems.PressKeyBind' = 'Init(BuiltinKey)'
    'CommonAPI.Patches.KeyBindPatches' = 'AddKeyBind(UIOptionWindow)'
    'CommonAPI.Systems.ModLocalization.LocalizationModule' = 'RegisterTranslation(String,String)','RegisterTranslation(String,String,String,String)'
}
Verify-Library 'xiaoye97-LDBTool/LDBTool.dll' @{
    'xiaoye97.LDBTool' = 'Finshed','PreToAdd','PostToAdd','EditDataAction','PreAddDataAction','PostAddDataAction','AddProtos(List`1)','SetBuildBar()','SetBuildBar(Int32,Int32,Int32)'
    'xiaoye97.Patches.VFPreload_Patch' = 'VFPreloadPrePatch()','VFPreloadPostPatch()'
}
Verify-Library 'jinxOAO-BuildBarTool/BuildBarTool.dll' @{
    'BuildBarTool.BuildBarToolPlugin' = 'PostLoadData()','protoIds','protos','extendedCategories','forceShowAllButtons','RebindBuildBarCompatibility'
}
Verify-Library 'CommonAPI-DSPModSave/DSPModSave.dll' @{
    'crecheng.DSPModSave.DSPModSavePlugin' = 'allModData','RegisterModSaveHandler(BaseUnityPlugin)','RemoveModSaveManually(BaseUnityPlugin)'
    'crecheng.DSPModSave.IModCanSave' = 'Export(BinaryWriter)','Import(BinaryReader)','IntoOtherSave()'
}
