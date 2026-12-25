# Called by verify-public-api after compiling the examples against this module.
param([Parameter(Mandatory)]$Module, [switch]$Update)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
function Read-Source($path) {
    [IO.File]::ReadAllText((Join-Path $root $path)).Replace("`r`n", "`n")
}
function Set-Section($text, $name, $lines) {
    $begin = "<!-- $name -->"
    $end = "<!-- /$name -->"
    $i = $text.IndexOf($begin, [StringComparison]::Ordinal)
    $j = $text.IndexOf($end, [StringComparison]::Ordinal)
    if ($i -lt 0 -or $j -le $i -or $text.LastIndexOf($begin) -ne $i -or $text.LastIndexOf($end) -ne $j) {
        throw "Expected one ordered pair of section markers: $name"
    }
    $fence = if ($name -eq 'example') { '```csharp' } else { '```text' }
    $text.Substring(0, $i + $begin.Length) + "`n" + $fence + "`n" + ($lines -join "`n") + "`n" + '```' + "`n" + $text.Substring($j)
}
# NullableAttribute records reference annotations in preorder, including generic arguments.
function Type-Label($type, $annotations = $null) {
    $suffix = ''
    if ($annotations -and (!$type.IsValueType -or $type.IsGenericInstance)) {
        $index = $annotations.Index++
        $flag = if ($index -lt $annotations.Flags.Count) { $annotations.Flags[$index] } else { $annotations.Default }
        if ($flag -eq 2) { $suffix = '?' }
    }
    if ($type.IsArray) { return (Type-Label $type.ElementType $annotations) + '[]' + $suffix }
    $aliases = @{ 'System.Int32'='int'; 'System.Double'='double'; 'System.String'='string'; 'System.Boolean'='bool'; 'System.Void'='void' }
    if ($aliases.ContainsKey($type.FullName)) { return $aliases[$type.FullName] + $suffix }
    $label = $type.Name -replace '`\d+$',''
    if ($type.IsGenericInstance) {
        $label += '<' + (($type.GenericArguments | ForEach-Object { Type-Label $_ $annotations }) -join ', ') + '>'
    }
    $label + $suffix
}
function Parameter-Label($method, $p) {
    $annotations = @{Index=0; Flags=@(); Default=0}
    foreach ($scope in $method.DeclaringType, $method, $p) {
        foreach ($a in $scope.CustomAttributes) {
            if ($a.AttributeType.Name -eq 'NullableContextAttribute') { $annotations.Default = $a.ConstructorArguments[0].Value }
            if ($scope -eq $p -and $a.AttributeType.Name -eq 'NullableAttribute') {
                $flags = $a.ConstructorArguments[0].Value
                if ($flags -is [array]) { $annotations.Flags = @($flags.Value) } else { $annotations.Default = $flags }
            }
        }
    }
    Type-Label $p.ParameterType $annotations
}
function Get-Signatures($class, $names) {
    foreach ($name in $names.Split(' ')) {
        $methods = @($Module.GetType("DSPCore.$class").Methods | Where-Object { $_.IsPublic -and $_.Name -ceq $name })
        if (!$methods.Count) { throw "Review retired or renamed entry: $class.$name" }
        foreach ($method in $methods) {
            $argsText = foreach ($p in $method.Parameters) {
                $s = (Parameter-Label $method $p) + ' ' + $p.Name
                if ($p.CustomAttributes.AttributeType.FullName -contains 'System.ParamArrayAttribute') { $s = 'params ' + $s }
                if ($p.IsOptional) {
                    $s += ' = '
                    if ($null -eq $p.Constant) { $s += 'null' }
                    elseif ($p.Constant -is [string]) { $s += '"' + $p.Constant + '"' }
                    else { $s += $p.Constant }
                }
                $s
            }
            $receiver = $class
            if ($method.CustomAttributes.AttributeType.FullName -contains 'System.Runtime.CompilerServices.ExtensionAttribute') {
                $receiver = $method.Parameters[0].Name
                $argsText = @($argsText | Select-Object -Skip 1)
            }
            (Type-Label $method.ReturnType) + " $receiver.$name(" + ($argsText -join ', ') + ')'
        }
    }
}
$files = @{}
foreach ($name in 'DESIGN','RUNTIME','ACCEPTANCE') {
    $files[$name] = Read-Source "docs/$name.md"
    foreach ($link in [regex]::Matches($files[$name], '\]\(([^)#]+)(?:#[^)]*)?\)')) {
        $path = $link.Groups[1].Value
        if ($path -notmatch '^https?://' -and !(Test-Path -LiteralPath "$root/docs/$path" -PathType Leaf)) { throw "$name broken link: $path" }
    }
}
$example = Read-Source 'DSPCore/Authoring/Content/Builders/Examples/PrecisionAssemblyExample.cs'
$body = [regex]::Match($example, '(?ms)^    private static void Register\(ProtoPhaseContext data\).*?^    }$')
if (!$body.Success) { throw 'Review the precision assembly example entry point' }
$design = Set-Section $files.DESIGN 'example' ($body.Value -replace '(?m)^    ','')
$signatures = @(
    Get-Signatures DspCore 'Bind'
    Get-Signatures ModExtensions 'Data DataUpdates DataFinalFixes DataPostLoad RegisterTab RegisterRecipeType RegisterBlueprint'
    Get-Signatures ProtoPhaseContext 'CreateItem CreateHiddenItem CloneBuilding CreateBuilding CreateRecipe CreateTech'
    Get-Signatures ItemProtoBuilder 'AssemblerRecipeType'
    Get-Signatures SaveContext 'Register'
    Get-Signatures GlobalDataContext 'Load Save'
)
$design = Set-Section $design 'signatures' $signatures

# Count methods carrying the Harmony attribute, not the number of game targets or calls.
$plugin = Read-Source 'DSPCore/Systems/Foundation/Lifecycle/DSPCorePlugin.cs'
$phase = $null
$hooks = foreach ($line in $plugin.Split("`n")) {
    if ($line -cmatch '^    private void (\w+)\(') { $phase = $Matches[1] }
    if ($line -cmatch '^\s*(?:(\w+\.OnFirst\w+)\(\(\) => )?harmony\.PatchAll\(typeof\(([\w.]+)\)\)') {
        if ($Matches[1]) { "$($Matches[1]) -> $($Matches[2])" } else { "$phase -> $($Matches[2])" }
    } elseif ($line -cmatch '^\s*(\w+)\.Install\(harmony\);') { "$phase -> $($Matches[1]).Install" }
    elseif ($line -match 'harmony\.PatchAll') { throw "Review new patch registration form: $line" }
}
$transpilers = foreach ($type in $Module.GetTypes()) {
    foreach ($method in $type.Methods) {
        if ($method.CustomAttributes.AttributeType.FullName -contains 'HarmonyLib.HarmonyTranspiler') {
            $type.FullName -replace '^DSPCore\.',''
        }
    }
}
if (!$hooks -or !$transpilers) { throw 'Missing Harmony sources or metadata' }
$distribution = $transpilers | Group-Object | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Count)" }
$runtime = Set-Section $files.RUNTIME 'hooks' $hooks
$runtime = Set-Section $runtime 'transpilers' $distribution

# Each row names registered test delegates. Check exact names in the respective runners.
$logic = Read-Source 'tests/DSPCore.LogicTests/Program.cs'
$layout = Read-Source 'tests/DSPCore.UiLayoutTests/Program.cs'
$entries = [regex]::Matches($logic, '(?m)^\s*Run\("[^"]+", ([\w.]+)\);') | ForEach-Object { $_.Groups[1].Value }
$ui = [regex]::Match($layout, '(?ms)private static int Main\(\).*?^    }').Value
$rows = @($files.ACCEPTANCE.Split("`n") | Where-Object { $_.StartsWith('| `') })
if (!($rows -cmatch '^\| `UI\.') -or !($rows -cnotmatch '^\| `UI\.')) { throw 'No review scenarios' }
foreach ($row in $rows) {
    $cells = $row.Split('|')
    if ($cells.Count -ne 6 -or $cells[2].Trim().Length -eq 0 -or $cells[3].Trim().Length -eq 0 -or $cells[4].Trim().Length -eq 0) { throw "Missing positive or negative case: $row" }
    foreach ($case in $cells[1].Trim().Split(' ')) {
        $id = $case.Trim('`')
        if ($id.StartsWith('UI.')) {
            if ($ui -cnotmatch ('(?m)^\s*' + [regex]::Escape($id.Substring(3)) + '\(\);')) { throw "Missing layout case: $id" }
        } elseif ($id -cnotin $entries) { throw "Missing logic case: $id" }
    }
}
foreach ($pair in @(@('DESIGN',$design),@('RUNTIME',$runtime))) {
    $name, $expected = $pair
    if ([string]::Equals($expected, $files[$name], [StringComparison]::Ordinal)) { continue }
    if (!$Update) { throw "docs/$name.md drifted. Review changes and run verify-public-api.ps1 -Configuration Release -UpdateReview" }
    [IO.File]::WriteAllText("$root/docs/$name.md", $expected, [Text.UTF8Encoding]::new($false))
}
Write-Output "[PASS] Review docs: $($signatures.Count) signatures, compiled example, $($hooks.Count) hook sites, $($transpilers.Count) marked methods, $($rows.Count) scenario rows"
