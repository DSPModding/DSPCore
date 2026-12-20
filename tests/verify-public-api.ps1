# Inspect the shipped surface, including constructors and nested types, without loading Unity.
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
[void][Reflection.Assembly]::LoadFrom((Join-Path $paths.ProfileDir 'BepInEx/core/Mono.Cecil.dll'))
$bin = Join-Path $root "DSPCore/bin/$Configuration"
$module = [Mono.Cecil.ModuleDefinition]::ReadModule("$bin/DSPCore.dll")
$errors = [Collections.Generic.List[string]]::new()
function Check-Attributes($member) {
    foreach ($attribute in $member.CustomAttributes) {
        if ($attribute.AttributeType.FullName -eq 'System.ObsoleteAttribute') { $errors.Add("Obsolete: $member") }
    }
}
function Check-Type($type) {
    Check-Attributes $type
    if ($type.Name -match '(Registry|Facade|Reporter|DataView)(`\d+)?$' -or
        $type.Name -in @('Features','FeatureDescriptor','ProtoRegistration','Protos','RecipeTypes','KeyBindPlacement',
        'OptionVersionDescriptor','AmmoTypeDescriptor','UiNodeFactory','UiButtonDescriptor','PickerRequest','Pickers','FixedProtoExtensions')) {
        $errors.Add("Internal or retired type: $type")
    }
    foreach ($method in $type.Methods) {
        if (!$method.IsPublic -and !$method.IsFamily -and !$method.IsFamilyOrAssembly) { continue }
        Check-Attributes $method
        if ($type.Name -eq 'ModContext' -and !$method.IsSpecialName -and $method.Name -notin @(
            'SetDisplayName','ClaimExclusiveDomain','DeclareDomainCompatibleWith')) {
            $errors.Add("Use an extension in the owning capability: $method")
        }
        if ($type.Name -in @('Lifecycle','Techs','Multiplayer') -and $method.Name -match '^On[A-Z]' -and
            $method.ReturnType.FullName -ne 'System.IDisposable') { $errors.Add("Missing subscription handle: $method") }
        if ($type.Name -in @('OptionSection','OptionPage') -and $method.Name.StartsWith('Bind')) {
            $names = @($method.Parameters | ForEach-Object Name)
            if ($method.ReturnType.Name -ne 'OptionEntry`1' -or ($names -contains 'step' -and $names[-1] -ne 'ui')) {
                $errors.Add("Unexpected option signature: $method")
            }
        }
        foreach ($p in $method.Parameters) {
            if (!$p.IsOut -and $p.Name -match '^(ownerModGuid|modGuid|consumerModGuid)$') { $errors.Add("Review identity $($p.Name): $method") }
        }
    }
    foreach ($field in $type.Fields) { if ($field.IsPublic) { Check-Attributes $field } }
    foreach ($property in $type.Properties) {
        if ($property.GetMethod.IsPublic -or $property.SetMethod.IsPublic) { Check-Attributes $property }
    }
    foreach ($event in $type.Events) { if ($event.AddMethod.IsPublic) { Check-Attributes $event } }
    foreach ($nested in $type.NestedTypes) { if ($nested.IsNestedPublic) { Check-Type $nested } }
}
try {
    foreach ($type in $module.Types) { if ($type.IsPublic) { Check-Type $type } }
    $nodes = @($module.GetType('DSPCore.GridDsl').Methods | Where-Object {
        $_.Name -in 'CheckBoxNode','LabeledSliderNode','LabeledComboBoxNode' -and $_.IsPublic -and
        ($_.Parameters | Where-Object { $_.ParameterType.Name -eq 'OptionEntry`1' })
    })
    if ($nodes.Count -ne 4) { $errors.Add('Expected four option-bound grid overloads') }
    foreach ($node in $nodes) {
        $tail = @($node.Parameters)[-4..-1]
        if (($tail.Name -join ',') -cne 'onChanged,tipTitle,tipContent,onTipBuilt' -or
            ($tail | Where-Object { !$_.IsOptional -or $null -ne $_.Constant })) { $errors.Add("Grid parameters: $node") }
    }
    $labels = $module.GetType('DSPCore.MegaStructurePowerLabels').Methods | Where-Object { $_.IsConstructor -and $_.IsPublic }
    if (($labels.Parameters.Name -join ',') -cne 'Label1,Label2,Label3,Label4,CircleLabel,ShowLegend4' -or
        ($labels.Parameters | Where-Object { !$_.IsOptional -or $null -ne $_.Constant })) { $errors.Add('Power label order or defaults') }
    $ctor = @($module.GetType('DSPCore.OptionDescriptor').Methods | Where-Object { $_.IsConstructor -and $_.Parameters.Count -eq 11 })
    if ($ctor.Count -ne 1 -or !$ctor[0].IsAssembly) { $errors.Add('Expected an internal option descriptor constructor') }
    if ($module.GetType('DSPCore.LocalizationTable')) { $errors.Add('Retired LocalizationTable type') }
    foreach ($pair in 'TechProtoAuthoringExtensions SetAddItems GrantItems','VeinBuilder Build Register') {
        $class,$retired,$replacement = $pair.Split(' ')
        $methods = $module.GetType("DSPCore.$class").Methods | Where-Object IsPublic
        if ($retired -in $methods.Name -or $replacement -notin $methods.Name) { $errors.Add("Expected $class.$replacement only") }
    }
    $xml = [xml](Get-Content -Raw -Encoding UTF8 "$bin/DSPCore.xml")
    if ($xml.doc.assembly.name -ne 'DSPCore' -or !$xml.doc.members.member) { throw 'Missing DSPCore documentation' }
    foreach ($member in $xml.doc.members.member) {
        $summary = $member.SelectSingleNode('summary').InnerText
        if ($summary -notmatch '[\u4e00-\u9fff]' -or $summary -notmatch '[a-zA-Z]{2}') {
            $errors.Add("Missing bilingual summary: $($member.name)")
        }
    }
    foreach ($errorText in $errors) { Write-Output $errorText }
    if ($errors.Count) { throw "$($errors.Count) public API issues" }
    Write-Output "[PASS] DSPCore $Configuration public API and documentation"
} finally { $module.Dispose() }
