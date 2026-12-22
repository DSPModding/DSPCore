# Inspect the shipped surface, including constructors and nested types, without loading Unity.
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
[void][Reflection.Assembly]::LoadFrom((Join-Path $paths.ProfileDir 'BepInEx/core/Mono.Cecil.dll'))
$bin = Join-Path $root "DSPCore/bin/$Configuration"
$module = [Mono.Cecil.ModuleDefinition]::ReadModule("$bin/DSPCore.dll")
$errors = [Collections.Generic.List[string]]::new()
# Compile against the shipped DLL, so internal helpers cannot accidentally leak into examples.
function Test-Examples {
    $sdk = (dotnet --version).Trim()
    $sdkPath = (dotnet --list-sdks | Where-Object { $_.StartsWith("$sdk [") }) -replace '^.+?\[(.+)\]$', '$1'
    $compiler = Join-Path $sdkPath "$sdk/Roslyn/bincore/csc.dll"
    $framework = "${env:ProgramFiles(x86)}/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2"
    if (!(Test-Path "$framework/mscorlib.dll")) {
        $cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE/.nuget/packages" }
        $framework = "$cache/microsoft.netframework.referenceassemblies.net472/1.0.3/build/.NETFramework/v4.7.2"
    }
    $core = "$($paths.ProfileDir)/BepInEx/core"
    $dump = "$($paths.ProfileDir)/BepInEx/DumpedAssemblies/DSPGAME"
    $managed = "$($paths.DSPGameDir)/DSPGAME_Data/Managed"
    $refs = @("$bin/DSPCore.dll", "$framework/mscorlib.dll", "$framework/System.dll", "$framework/System.Core.dll",
        "$framework/System.Runtime.Serialization.dll", "$framework/Facades/netstandard.dll", "$core/BepInEx.dll", "$core/0Harmony.dll",
        "$dump/Assembly-CSharp.dll", "$dump/UnityEngine.CoreModule.dll", "$dump/UnityEngine.UI.dll", "$managed/Newtonsoft.Json.dll",
        "$managed/UnityEngine.dll", "$managed/UnityEngine.UIModule.dll", "$managed/UnityEngine.IMGUIModule.dll",
        "$managed/UnityEngine.TextRenderingModule.dll", "$managed/UnityEngine.AssetBundleModule.dll")
    $examples = @(Get-ChildItem "$root/DSPCore/Authoring" -Recurse -Filter '*.cs' -File | Where-Object { $_.FullName -match '[\\/]Examples[\\/]' })
    if (!$examples.Count) { throw 'No author examples found' }
    $out = "$root/DSPCore/obj/$Configuration/AuthorExamples"
    [void][IO.Directory]::CreateDirectory($out)
    $languages = 'zh-CN','en-US','de-DE','fr-FR','es-ES','ja-JA','ko-KO','ru-RU'
    $baseline = $null
    foreach ($language in $languages) {
        $path = "$root/Templates/Vanilla/$language/Vanilla.cs"
        $text = Get-Content -Raw -Encoding UTF8 $path
        if ($text -notmatch 'internal static class Vanilla\b') { throw "Template must be internal: $language" }
        $ids = [regex]::Matches($text, 'class (Item|Recipe|Tech)\b| = (\d+);') | ForEach-Object Value
        if (!$baseline) { $baseline = $ids -join ',' }
        if ($ids.Count -ne 655 -or ($ids -join ',') -ne $baseline) { throw "Inconsistent vanilla IDs: $language" }
        & dotnet $compiler -nologo -langversion:latest -target:library "-r:$framework/mscorlib.dll" "-out:$out/Vanilla.$language.dll" $path
        if ($LASTEXITCODE) { throw "Invalid vanilla template: $language" }
    }
    Write-Output "[PASS] $($languages.Count) independent vanilla templates"
    $argsFile = @('"' + $root + '/Templates/Vanilla/zh-CN/Vanilla.cs"') + @($refs | ForEach-Object { '-r:"' + $_ + '"' }) + @($examples | ForEach-Object { '"' + $_.FullName + '"' })
    Set-Content "$out.rsp" $argsFile -Encoding UTF8
    & dotnet $compiler -nologo -langversion:latest -nullable:enable -target:library "-out:$out.dll" "@$out.rsp"
    if ($LASTEXITCODE) { throw 'Author examples failed to compile' }
    Write-Output "[PASS] $($examples.Count) author examples against $Configuration"
}

function Check-Attributes($member) {
    foreach ($attribute in $member.CustomAttributes) {
        if ($attribute.AttributeType.FullName -eq 'System.ObsoleteAttribute') { $errors.Add("Obsolete: $member") }
    }
}
# Count the business inputs a caller actually has to supply. Extension receivers,
# outputs, compiler-generated records and delegate plumbing are not inputs.
function Check-Shape($type, $method) {
    if (($method.IsSpecialName -and !$method.IsConstructor) -or $method.Name -eq 'Deconstruct' -or
        $type.BaseType.FullName -eq 'System.MulticastDelegate') { return }
    $id = "$($type.Name).$($method.Name)"
    $parameters = $method.Parameters
    $start = [int]($method.CustomAttributes.AttributeType.FullName -contains 'System.Runtime.CompilerServices.ExtensionAttribute')
    $required = 0
    for ($i = $start; $i -lt $parameters.Count; $i++) {
        $p = $parameters[$i]
        $variadic = $p.CustomAttributes.AttributeType.FullName -contains 'System.ParamArrayAttribute'
        if (!$p.IsOptional -and !$p.IsOut -and !$variadic) { $required++ }
        if ($i -eq $start) { continue }
        $previous = $parameters[$i-1]
        if ($previous.ParameterType.FullName -eq 'System.Boolean' -and $p.ParameterType.FullName -eq 'System.Boolean') {
            $errors.Add("Adjacent boolean switches: $method")
        }
        if ($variadic -and $previous.IsOptional) { $errors.Add("Optional argument before params: $method") }
    }
    if ($type.Name -eq 'ProtoPhaseContext') {
        $minimum = @{ CreateItem=6; CreateBuilding=6; CreateRecipe=3; CreateTech=2 }
        if ($minimum.ContainsKey($method.Name) -and $required -ne $minimum[$method.Name]) {
            $errors.Add("Incomplete or redundant creation arguments: $method")
        }
    }
    if ($required -gt 3 -and $required -gt $groupedInputs[$id]) { $errors.Add("Explain $required required business arguments: $id") }
    if ($type.Name -like '*Builder' -and $method.Name -in 'Finish','Complete','Commit') { $errors.Add("Unexpected builder terminator: $method") }
    if ($method.Name -in 'ClaimExclusiveDomain','DeclareDomainCompatibleWith','PatchForPlugin','InteropId','IconFromFile','IconFromResources') {
        $errors.Add("Retired path: $method")
    }
    if ($type.Name -eq 'Interop' -and $method.Name -in 'Publish','Subscribe','RegisterCommand','PublishService' -and $start -ne 1) {
        $errors.Add("Expected a scoped interop operation: $method")
    }
    if ($method.IsConstructor -or $method.IsSpecialName) { return }
    # Every pair of named parameters shared by overloads must retain its order.
    for ($i = $start; $i -lt $parameters.Count; $i++) {
        for ($j = $i+1; $j -lt $parameters.Count; $j++) {
            $a = $parameters[$i].Name
            $b = $parameters[$j].Name
            if ($order.ContainsKey("$id/$b/$a")) { $errors.Add("Inconsistent order of $a and $b in $id") }
            $order["$id/$a/$b"] = $true
        }
    }
}
$order = @{}
# Upper bounds count the receiver separately. Each exception is a specific family of inseparable inputs.
$groupedInputs = @{
    'VeinExtensions.CreateVein'=4
    # Identity, item profile, icon/tag and location must be valid together before registration.
    'ProtoPhaseContext.CreateItem'=6; 'ProtoPhaseContext.CreateBuilding'=6
    # A rectangle, its parent and the value or rendering callback displayed inside it.
    'GridDsl.Inset'=4; 'LayoutInsets..ctor'=4; 'LayoutRect..ctor'=4
    'Ui.InputField'=5; 'Ui.NumberField'=4; 'Ui.Pager'=4; 'Ui.ScrollView'=5; 'Ui.PagedList'=7; 'Ui.CardBrowser'=8
    'UiCheckBox.CreateCheckBox'=4; 'UiCheckButton.CreateCheckButton'=4; 'UiImageButton.CreateImageButton'=4
    'UiProgressBar.CreateProgressBar'=6; 'UiSideSlider.CreateSlider'=6; 'UiSlider.CreateSlider'=6
    'UiRectTransformUtils.Clone'=4; 'UiRectTransformUtils.NormalizeRectWithMargin'=5
    'UiWindow.AddCheckBox'=4; 'UiWindow.AddColumnButton'=4; 'UiWindow.AddText'=4
    'UiWindow.AddSlider'=6; 'UiWindow.AddSideSlider'=6; 'UiWindow.AddTipsButton'=5
    'UiPageLayout.AddCardSummary'=4; 'UiPageLayout.AddCardTitle'=5; 'UiPageLayout.AddCenteredText'=10
    'UiPageLayout.AddEmptyStateHint'=6; 'UiPageLayout.AddHorizontalDivider'=4; 'UiPageLayout.AddVerticalDivider'=4
    'UiPageLayout.CreateCard'=8; 'UiPageLayout.CreateContentCard'=6; 'UiPageLayout.CreateFlatPanel'=6
    'UiPageLayout.CreateNavRow'=8; 'UiPageLayout.CreateScrollableArea'=7; 'UiPageLayout.CreateScrollableContentCard'=7
    'UiPageLayout.CreateSectionHeader'=5; 'UiPageLayout.CreatePageHeader'=6; 'UiPageLayout.CreateFooterCard'=5
    # World geometry, vertex channels and reusable destination buffers on rendering paths.
    'StellarVirtualMapping.MapPoint'=6; 'StellarVirtualMapping.TransformVertices'=8; 'VirtualMappedMesh.Draw'=6
    # Asset source (bundle + name), binding identity and destination (kind + ID).
    'ItemProtoAuthoringExtensions.BindAssetBundleIcon'=4; 'RecipeProtoAuthoringExtensions.BindAssetBundleIcon'=4
    # A request and its sender, room and handler. Migration requires both identities and the migration key.
    'HostRequestStream.Dispatch'=4; 'ProtoPhaseContext.RegisterLegacyBuildingModel'=4; 'ProtoPhaseContext.RegisterLegacyId'=4
    # Distribution coefficients and separate production input/output and active/idle energy figures.
    'ThemeProtoAuthoringExtensions.SetRareVein'=5; 'ThemeProtoAuthoringExtensions.SetVeinDistribution'=4
    'ProductionRateResult..ctor'=4
    # ID, display name, domain and default value, or input plus callback.
    'NewGameOptionContext.FloatRange'=4; 'NewGameOptionContext.IntRange'=4
    'ProductionParameterSpec.CreateEnum'=4; 'ProductionParameterSpec.CreateIntRange'=4
    'UiDialogs.Input'=4; 'KeyBinds.BindKey'=4
}

function Check-Type($type) {
    Check-Attributes $type
    if ($type.Name -match '(Registry|Facade|Reporter|DataView)(`\d+)?$' -or
        $type.Name -in @('Features','FeatureDescriptor','ProtoRegistration','Protos','RecipeTypes','KeyBindPlacement',
        'OptionVersionDescriptor','AmmoTypeDescriptor','UiNodeFactory','UiButtonDescriptor','PickerRequest','Pickers','FixedProtoExtensions','UiWindowManager','OptionUi','NewGameOptionDescriptor')) {
        $errors.Add("Internal or retired type: $type")
    }
    foreach ($method in $type.Methods) {
        if (!$method.IsPublic -and !$method.IsFamily -and !$method.IsFamilyOrAssembly) { continue }
        Check-Attributes $method
        Check-Shape $type $method
        if ($type.Name -eq 'UiDialogWindow' -and $method.IsConstructor) { $errors.Add("Create dialogs via UiDialogs: $method") }
        if ($type.Name -match '^(Ui|GridDsl)' -and ($method.Parameters | Where-Object { $_.ParameterType.FullName -like 'BepInEx.Configuration.ConfigEntry*' })) {
            $errors.Add("Bind existing config entries through OptionSection: $method")
        }
        if ($type.Name -eq 'ModContext' -and !$method.IsSpecialName -and $method.Name -notin @(
            'SetDisplayName')) {
            $errors.Add("Use an extension in the owning capability: $method")
        }
        if ($type.Name -in @('Lifecycle','Techs','Multiplayer') -and $method.Name -match '^On[A-Z]' -and
            $method.ReturnType.FullName -ne 'System.IDisposable') { $errors.Add("Missing subscription handle: $method") }
        if ($type.Name -in @('OptionSection','OptionPage') -and $method.Name.StartsWith('Bind')) {
            $names = @($method.Parameters | ForEach-Object Name)
            if ($method.ReturnType.Name -ne 'OptionEntry`1' -or $names -contains 'ui' -or ($names -contains 'step' -and $names[-1] -ne 'step')) {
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
    if ($module.GetType('DSPCore.Vanilla')) { $errors.Add('Vanilla templates must stay out of DSPCore.dll') }
    foreach ($spec in 'TechProtoBuilder Matrix HashNeeded','NewGameOptionContext SetModTitle','UiWindow AddInputField',
        'UiPageLayout SetProgress','UiCornerComboBox UpdateLabelText','UiImageButton WithSelected',
        'ModContextStatistics CreateVirtualStatSource','ModResourcePack BindIconToProto BindEmbeddedIconToProto BindAssetBundleIconToProto') {
        $class, $retired = $spec.Split(' ')
        foreach ($method in $module.GetType("DSPCore.$class").Methods) {
            if ($method.IsPublic -and $method.Name -in $retired) { $errors.Add("Retired public member: $method") }
        }
    }
    $dispatch = $module.GetType('DSPCore.HostRequestStream').Methods | Where-Object Name -eq 'Dispatch'
    if ($dispatch.Parameters.Count -ne 4) { $errors.Add('Set the request length limit at stream creation only') }
    $bind = @($module.GetType('DSPCore.DspCore').Methods | Where-Object { $_.Name -eq 'Bind' -and $_.IsPublic })
    if ($bind.Count -ne 1 -or $bind[0].Parameters.Count -ne 1 -or $bind[0].Parameters[0].IsOptional -or
        $bind[0].Parameters[0].ParameterType.FullName -cne 'BepInEx.BaseUnityPlugin' -or
        $bind[0].ReturnType.FullName -cne 'DSPCore.ModContext' -or $module.GetType('DSPCore.ModBinding')) {
        $errors.Add('Expected only Bind(plugin) returning ModContext')
    }
    $nodes = @($module.GetType('DSPCore.GridDsl').Methods | Where-Object {
        $_.Name -in 'CheckBoxNode','LabeledSliderNode','LabeledComboBoxNode' -and $_.IsPublic -and
        ($_.Parameters | Where-Object { $_.ParameterType.Name -eq 'OptionEntry`1' })
    })
    if ($nodes.Count -ne 4) { $errors.Add('Expected four option-bound grid overloads') }
    foreach ($node in $nodes) {
        $callback = $node.Parameters | Where-Object Name -eq 'onChanged'
        $tooltip = $node.Parameters | Where-Object Name -eq 'tooltip'
        if (!$callback.IsOptional -or !$tooltip.IsOptional -or $tooltip.Index -ne $callback.Index+1 -or
            $tooltip.ParameterType.Name -ne 'UiGridTooltip' -or $null -ne $callback.Constant -or $null -ne $tooltip.Constant) {
            $errors.Add("Grid parameters: $node")
        }
    }
    $labels = $module.GetType('DSPCore.MegaStructurePowerLabels')
    foreach ($name in 'Label1','Label2','Label3','Label4','CircleLabel','ShowLegend4') {
        $property = $labels.Properties | Where-Object Name -eq $name
        if (!$property.SetMethod.IsPublic -or !$property.GetMethod.IsPublic) { $errors.Add("Missing power label $name") }
    }
    $ctor = @($module.GetType('DSPCore.OptionDescriptor').Methods | Where-Object { $_.IsConstructor -and $_.Parameters.Count -eq 11 })
    if ($ctor.Count -ne 1 -or !$ctor[0].IsAssembly) { $errors.Add('Expected an internal option descriptor constructor') }
    foreach ($name in 'Modules','ModuleDescriptor','ModuleOptions','ModuleRegistry') {
        if ($module.GetType("DSPCore.$name")) { $errors.Add("Retired startup type $name") }
    }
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
    Test-Examples
    Write-Output "[PASS] DSPCore $Configuration public API and documentation"
} finally { $module.Dispose() }
