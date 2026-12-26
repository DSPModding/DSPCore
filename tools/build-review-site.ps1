# Builds or verifies docs/review/review-data.js from compiled DSPCore.dll, DSPCore.xml, real examples, hooks and tests.
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [switch]$Update
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
[void][Reflection.Assembly]::LoadFrom((Join-Path $paths.ProfileDir 'BepInEx/core/Mono.Cecil.dll'))

$binDir = Join-Path $root "DSPCore/bin/$Configuration"
$dllPath = Join-Path $binDir 'DSPCore.dll'
$xmlPath = Join-Path $binDir 'DSPCore.xml'
$modulesPath = Join-Path $root 'docs/review/modules.json'
$reviewItemsPath = Join-Path $root 'docs/review/review-items.json'
$indexHtmlPath = Join-Path $root 'docs/review/index.html'

function Read-Utf8($path) {
    [IO.File]::ReadAllText($path).Replace("`r`n", "`n")
}

function As-List($items) {
    $list = [Collections.Generic.List[object]]::new()
    if ($null -ne $items) {
        if ($items -is [string] -or $items -is [Collections.IDictionary]) {
            $list.Add($items)
        } else {
            foreach ($item in $items) {
                if ($null -ne $item) { $list.Add($item) }
            }
        }
    }
    return ,$list
}

$xmlSummaries = [System.Collections.Generic.SortedDictionary[string,string]]::new([StringComparer]::Ordinal)
if (Test-Path $xmlPath) {
    $xmlDoc = [xml](Get-Content -Raw -Encoding UTF8 $xmlPath)
    foreach ($member in $xmlDoc.doc.members.member) {
        if ($member.name -and $member.summary) {
            $raw = if ($member.summary -is [string]) { $member.summary } else { $member.summary.InnerText }
            if ($raw) {
                $lines = @($raw.Replace("`r`n", "`n").Split("`n") | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -gt 0 })
                if ($lines.Count -gt 0) {
                    $first = $lines[0]
                    # If bilingual on one line ("中文。English."), keep Chinese sentence cleanly.
                    if ($first -match '^([^。]+。)\s*[A-Za-z]') { $first = $Matches[1] }
                    $xmlSummaries[$member.name] = $first
                }
            }
        }
    }
}

function Type-Label($type, $annotations = $null) {
    $suffix = ''
    if ($annotations -and (!$type.IsValueType -or $type.IsGenericInstance)) {
        $index = $annotations.Index++
        $flag = if ($index -lt $annotations.Flags.Count) { $annotations.Flags[$index] } else { $annotations.Default }
        if ($flag -eq 2) { $suffix = '?' }
    }
    if ($type.IsByReference) { return 'out ' + (Type-Label $type.ElementType $annotations) }
    if ($type.IsArray) { return (Type-Label $type.ElementType $annotations) + '[]' + $suffix }
    $aliases = @{
        'System.Int32'='int'; 'System.UInt16'='ushort'; 'System.Int64'='long';
        'System.Single'='float'; 'System.Double'='double'; 'System.String'='string';
        'System.Boolean'='bool'; 'System.Byte'='byte'; 'System.Void'='void'; 'System.Object'='object'
    }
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

function Xml-Param-Type($t) {
    if ($t.IsByReference) { return (Xml-Param-Type $t.ElementType) + '@' }
    if ($t.IsArray) { return (Xml-Param-Type $t.ElementType) + '[]' }
    if ($t.IsGenericInstance) {
        $base = ($t.ElementType.FullName -replace '/','.') -replace '`\d+$',''
        $args = ($t.GenericArguments | ForEach-Object { Xml-Param-Type $_ }) -join ','
        return "$base{$args}"
    }
    if ($t.IsGenericParameter) { return "``" + $t.Position }
    $t.FullName.Replace('/', '.')
}

function Xml-Method-Summary($method) {
    $prefix = "M:$($method.DeclaringType.FullName.Replace('/','.')).$($method.Name)"
    if ($method.HasGenericParameters) { $prefix += "````$($method.GenericParameters.Count)" }
    if ($method.Parameters.Count -gt 0) {
        $pStr = ($method.Parameters | ForEach-Object { Xml-Param-Type $_.ParameterType }) -join ','
        $exact = "$prefix($pStr)"
        if ($xmlSummaries.ContainsKey($exact)) { return $xmlSummaries[$exact] }
    } elseif ($xmlSummaries.ContainsKey($prefix)) {
        return $xmlSummaries[$prefix]
    }
    foreach ($k in $xmlSummaries.Keys) {
        if ($k -eq $prefix -or $k.StartsWith("$prefix(", [StringComparison]::Ordinal)) {
            return $xmlSummaries[$k]
        }
    }
    return ''
}

$module = [Mono.Cecil.ModuleDefinition]::ReadModule($dllPath)
try {
    $config = Get-Content -Raw -Encoding UTF8 $modulesPath | ConvertFrom-Json

    $pluginSrc = Read-Utf8 (Join-Path $root 'DSPCore/Systems/Foundation/Lifecycle/DSPCorePlugin.cs')
    $hookCount = 0; $lazyCount = 0
    foreach ($line in $pluginSrc.Split("`n")) {
        if ($line -cmatch '^\s*(\w+\.OnFirst\w+)\(\(\) => harmony\.PatchAll\(typeof\(([\w.]+)\)\)') { $hookCount++; $lazyCount++ }
        elseif ($line -cmatch '^\s*harmony\.PatchAll\(typeof\(([\w.]+)\)\)') { $hookCount++ }
        elseif ($line -cmatch '^\s*(\w+)\.Install\(harmony\);') { $hookCount++ }
        elseif ($line -match 'harmony\.PatchAll') { throw "Unrecognized patch registration in DSPCorePlugin.cs: $line" }
    }
    $eagerCount = $hookCount - $lazyCount

    $transpilersByType = @{}
    $transpilerTotal = 0
    foreach ($t in $module.GetTypes()) {
        foreach ($m in $t.Methods) {
            if ($m.CustomAttributes.AttributeType.FullName -contains 'HarmonyLib.HarmonyTranspiler') {
                $shortName = $t.FullName -replace '^DSPCore\.',''
                if (!$transpilersByType.ContainsKey($shortName)) { $transpilersByType[$shortName] = 0 }
                $transpilersByType[$shortName]++
                $transpilerTotal++
            }
        }
    }

    $publicTopTypes = @($module.Types | Where-Object { $_.IsPublic -and -not $_.IsNested }).Count
    $allExampleCount = @(Get-ChildItem (Join-Path $root 'DSPCore/Authoring') -Recurse -Filter '*.cs' -File | Where-Object { $_.FullName -match '[\\/]Examples[\\/]' }).Count

    $logicSrc = Read-Utf8 (Join-Path $root 'tests/DSPCore.LogicTests/Program.cs')
    $uiSrc = Read-Utf8 (Join-Path $root 'tests/DSPCore.UiLayoutTests/Program.cs')
    $logicEntries = @([regex]::Matches($logicSrc, '(?m)^\s*Run\("[^"]+", ([\w.]+)\);') | ForEach-Object { $_.Groups[1].Value })
    $uiEntries = @([regex]::Matches($uiSrc, '(?m)^\s*([A-Z]\w+)\(\);') | ForEach-Object { $_.Groups[1].Value })

    $verifiedApiCount = 0
    $coveredTranspilerTotal = 0
    $builtModules = @()

    foreach ($m in $config.modules) {
        $builtExamples = @()
        if ($m.examples) {
            foreach ($rel in $m.examples) {
                $full = Join-Path $root $rel
                if (!(Test-Path -LiteralPath $full -PathType Leaf)) { throw "Missing example referenced by $($m.id): $rel" }
                $ext = [IO.Path]::GetExtension($rel).TrimStart('.').ToLowerInvariant()
                $builtExamples += [ordered]@{
                    name = [IO.Path]::GetFileName($rel)
                    path = $rel
                    lang = if ($ext -eq 'json') { 'json' } else { 'csharp' }
                    code = (Read-Utf8 $full).TrimEnd()
                }
            }
        }

        $builtApis = @()
        if ($m.apis) {
            foreach ($group in $m.apis) {
                $t = $module.GetType("DSPCore.$($group.class)")
                if (!$t) { throw "Missing public type DSPCore.$($group.class) in $($m.id)" }
                foreach ($mName in $group.methods) {
                    $overloads = @($t.Methods | Where-Object { $_.IsPublic -and $_.Name -ceq $mName })
                    if (!$overloads.Count) { throw "Missing public method $($group.class).$mName in $($m.id)" }
                    $verifiedApiCount++
                    $sigItems = @()
                    foreach ($ov in $overloads) {
                        $argsText = @()
                        $startIdx = 0
                        $receiver = $group.class
                        if ($ov.CustomAttributes.AttributeType.FullName -contains 'System.Runtime.CompilerServices.ExtensionAttribute') {
                            $receiver = $ov.Parameters[0].Name
                            $startIdx = 1
                        }
                        for ($i = $startIdx; $i -lt $ov.Parameters.Count; $i++) {
                            $p = $ov.Parameters[$i]
                            $s = (Parameter-Label $ov $p) + ' ' + $p.Name
                            if ($p.CustomAttributes.AttributeType.FullName -contains 'System.ParamArrayAttribute') { $s = 'params ' + $s }
                            if ($p.IsOptional) {
                                $s += ' = '
                                if ($null -eq $p.Constant) { $s += 'null' }
                                elseif ($p.Constant -is [string]) { $s += '"' + $p.Constant + '"' }
                                else { $s += $p.Constant }
                            }
                            $argsText += $s
                        }
                        $sig = (Type-Label $ov.ReturnType) + " $receiver.$mName(" + ($argsText -join ', ') + ')'
                        $sigItems += [ordered]@{
                            signature = $sig
                            summary   = Xml-Method-Summary $ov
                        }
                    }
                    $builtApis += @($sigItems | Sort-Object { $_.signature })
                }
            }
        }

        $modTranspilers = 0
        $modTranspilerDetails = @()
        if ($m.transpilerTypes) {
            foreach ($tt in $m.transpilerTypes) {
                if (!$transpilersByType.ContainsKey($tt)) { throw "Transpiler type $tt not found in compiled DSPCore.dll ($($m.id))" }
                $modTranspilers += $transpilersByType[$tt]
                $modTranspilerDetails += "$tt ($($transpilersByType[$tt]))"
            }
        }
        $coveredTranspilerTotal += $modTranspilers

        foreach ($tc in $m.backingTests) {
            if ($tc.StartsWith('UI.')) {
                if ($tc.Substring(3) -cnotin $uiEntries) { throw "Missing UI layout test $tc in $($m.id)" }
            } elseif ($tc -cnotin $logicEntries) {
                throw "Missing logic test $tc in $($m.id)"
            }
        }

        $builtModules += [ordered]@{
            id                = $m.id
            domain            = $m.domain
            name              = $m.name
            summary           = $m.summary
            patchMode         = $m.patchMode
            transpilerCount   = $modTranspilers
            transpilerDetails = (As-List $modTranspilerDetails)
            vanillaTargets    = (As-List $m.vanillaTargets)
            decisions         = (As-List $m.decisions)
            examples          = (As-List $builtExamples)
            apis              = (As-List $builtApis)
            runtimeFlow       = (As-List $m.runtimeFlow)
            multiMod          = $m.multiMod
            legacyNote        = $m.legacyNote
            limits            = (As-List $m.limits)
            positiveTests     = (As-List $m.positiveTests)
            negativeTests     = (As-List $m.negativeTests)
            evidence          = $m.evidence
            inGameGap         = $m.inGameGap
            backingTests      = (As-List $m.backingTests)
        }
    }

    if ($coveredTranspilerTotal -ne $transpilerTotal) {
        throw "modules.json transpiler sum ($coveredTranspilerTotal) != compiled DSPCore.dll total ($transpilerTotal)"
    }

    $reviewItems = @()
    if (Test-Path -LiteralPath $reviewItemsPath -PathType Leaf) {
        $rawItems = (Read-Utf8 $reviewItemsPath).Trim()
        if ($rawItems.Length -gt 0 -and $rawItems -ne '[]') {
            $parsedItems = ConvertFrom-Json $rawItems
            if ($null -ne $parsedItems) { $reviewItems = @($parsedItems) }
        }
    }

    $payload = [ordered]@{
        stats = [ordered]@{
            publicTopTypes   = $publicTopTypes
            compiledExamples = $allExampleCount
            hookCount        = $hookCount
            eagerHooks       = $eagerCount
            lazyHooks        = $lazyCount
            transpilerCount  = $transpilerTotal
            logicTestCount   = $logicEntries.Count
            moduleCount      = $builtModules.Count
            verifiedApis     = $verifiedApiCount
        }
        lifecycleStages = (As-List $config.lifecycleStages)
        decisions       = (As-List $config.decisions)
        inGameBacklog   = (As-List $config.inGameBacklog)
        reviewItems     = (As-List $reviewItems)
        modules         = (As-List $builtModules)
    }

    Add-Type -AssemblyName System.Web.Extensions
    $ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
    $ser.MaxJsonLength = 67108864
    function To-Plain($v) {
        if ($null -eq $v) { return $null }
        if ($v -is [string] -or $v -is [ValueType]) { return $v }
        if ($v -is [Collections.IDictionary]) {
            $d = [Collections.Generic.Dictionary[string,object]]::new()
            foreach ($k in $v.Keys) { $d[[string]$k] = To-Plain $v[$k] }
            return $d
        }
        if ($v -is [System.Management.Automation.PSCustomObject]) {
            $d = [Collections.Generic.Dictionary[string,object]]::new()
            foreach ($p in $v.PSObject.Properties) { $d[$p.Name] = To-Plain $p.Value }
            return $d
        }
        if ($v -is [Collections.IEnumerable]) {
            $l = [Collections.Generic.List[object]]::new()
            foreach ($x in $v) { $l.Add((To-Plain $x)) }
            return ,$l
        }
        return [string]$v
    }
    $json = $ser.Serialize((To-Plain $payload)) -replace '</script', '<\/script'
    $indexText = Read-Utf8 $indexHtmlPath
    $begin = '/* REVIEW_DATA_START */'
    $end = '/* REVIEW_DATA_END */'
    $i = $indexText.IndexOf($begin, [StringComparison]::Ordinal)
    $j = $indexText.IndexOf($end, [StringComparison]::Ordinal)
    if ($i -lt 0 -or $j -le $i) { throw 'docs/review/index.html missing REVIEW_DATA markers' }
    $expectedHtml = $indexText.Substring(0, $i + $begin.Length) + "`nwindow.DSPCORE_REVIEW_DATA = $json;`n" + $indexText.Substring($j)

    if (![string]::Equals($expectedHtml, $indexText, [StringComparison]::Ordinal)) {
        if (!$Update) {
            throw "docs/review/index.html embedded data drifted. Run: powershell -NoProfile -File tests/verify-public-api.ps1 -Configuration Release -UpdateReview"
        }
        [IO.File]::WriteAllText($indexHtmlPath, $expectedHtml, [Text.UTF8Encoding]::new($false))
    }

    Write-Output "[PASS] Review site data: $($builtModules.Count) modules, $verifiedApiCount APIs, $hookCount hooks ($eagerCount eager/$lazyCount lazy), $transpilerTotal transpilers"
} finally {
    $module.Dispose()
}
