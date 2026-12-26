# Called by verify-public-api after compiling the examples against this module.
param([Parameter(Mandatory)]$Module, [switch]$Update)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
function Read-Source($path) {
    [IO.File]::ReadAllText((Join-Path $root $path)).Replace("`r`n", "`n")
}

# 1. Verify all relative markdown links across the four docs.
$docs = @{}
foreach ($name in 'DESIGN', 'RUNTIME', 'ACCEPTANCE', 'AI-WORKFLOW') {
    $docs[$name] = Read-Source "docs/$name.md"
    foreach ($link in [regex]::Matches($docs[$name], '\]\(([^)#]+)(?:#[^)]*)?\)')) {
        $path = $link.Groups[1].Value
        if ($path -notmatch '^https?://' -and !(Test-Path -LiteralPath "$root/docs/$path" -PathType Leaf)) {
            throw "docs/$name.md broken link: $path"
        }
    }
}

# 2. Verify every key public API showcased in docs/DESIGN.md exists on compiled DSPCore.dll.
$apiChecks = @{
    DspCore           = 'Bind'
    ModContext        = 'SetDisplayName'
    ModExtensions     = 'AsVanillaOverhaul Exclusive CompatibleWith Data DataUpdates DataFinalFixes DataPostLoad ImportContentFile RegisterTab RegisterRecipeType RegisterMatrix CreateVein SetVeinColor ModifyPlanetTheme ModifyAllPlanetThemes OptionsSection BindKey BindBuildBar PickItem PickRecipe PickSignal CreateWindow BindBuildingWindow AddHudEntry RegisterBlueprint RegisterStackModifier RegisterProliferatorModifier RegisterLogisticsShipModifier RegisterCombatHooks RegisterVirtualStatSource RegisterProfilerEntry CreateMegaStructure RegisterModSync RegisterAutoSync RegisterSyncedValue RegisterHostCommand RegisterPacket RegisterHostRelay RegisterStateChange RegisterPlanetData TakeLocalItem RequestGivePlayerItem Patch Warn ReportException'
    ModResources      = 'UseResourceAssembly'
    ModResourcePack   = 'MountIconDirectory MountResourceAssembly MountAssetBundle AudioBank'
    ModLocalization   = 'SetDefaultLanguage Load SetText'
    Achievements      = 'SetCompetitiveUploadBlocked SetVanillaAchievementsEnabled'
    ProtoPhaseContext = 'CreateItem CreateHiddenItem CloneBuilding CreateBuilding CreateRecipe CreateTech'
    ItemProtoBuilder  = 'AssemblerRecipeType'
    GameExtensions    = 'CloneModel RecolorModel ImportModel RegisterComponentForItem TryGetComponent OnBeforeFactoryTick OnFactoryTick OnAfterLabOutput OnPowerTick OnStarTick OnGalaxyTick'
    GameEnums         = 'CanMachineUseRecipe CanAssemblerUseRecipe TryGetRecipeType TryGetAssemblerRecipeTypes'
    ProtoIds          = 'TryGetItemId TryGetRecipeId TryGetTechId TryGetVeinId TryGetStableKey'
    Matrices          = 'SetResearchSpeedMultiplier TryGetItemId'
    Options           = 'OpenWindow ExportText ImportText'
    OptionSection     = 'ShowInSettings BindIntRange BindBool BindExisting AddButton'
    NewGameOptionContext = 'Toggle Choice IntRange FloatRange'
    TabSlot           = 'Vanilla GridIndex TryGet'
    Ui                = 'InputField ComboBox Slider CheckBox CardBrowser PagedList ApplyLayout'
    UiDialogs         = 'Confirm Input Message'
    GridDsl           = 'Grid'
    MegaStructures    = 'AssignMegaStructure'
    Production        = 'GetProcesses'
    SaveContext       = 'Register OnProtoIdsRemapped'
    GlobalDataContext = 'Load Save'
    Lifecycle         = 'OnBeforeSave OnAfterLoad OnNewGame OnLoadFinished OnUpdate OnDestroyed'
    Interop           = 'TryGetService TryInvoke'
    Errors            = 'BuildDiagnosticText'
}
$checkedApis = 0
foreach ($class in $apiChecks.Keys) {
    $type = $Module.GetType("DSPCore.$class")
    if (!$type) { throw "Missing public type referenced by docs/DESIGN.md: DSPCore.$class" }
    foreach ($name in $apiChecks[$class].Split(' ')) {
        $exists = @($type.Methods | Where-Object { $_.IsPublic -and $_.Name -ceq $name }).Count -gt 0
        if (!$exists) { throw "Missing public method referenced by docs/DESIGN.md: $class.$name" }
        $checkedApis++
    }
}

# 3. Verify RUNTIME.md hook & transpiler totals stay synced with DSPCorePlugin.cs and compiled metadata.
$plugin = Read-Source 'DSPCore/Systems/Foundation/Lifecycle/DSPCorePlugin.cs'
$hookCount = 0; $lazyCount = 0
foreach ($line in $plugin.Split("`n")) {
    if ($line -cmatch '^\s*(\w+\.OnFirst\w+)\(\(\) => harmony\.PatchAll\(typeof\(([\w.]+)\)\)') { $hookCount++; $lazyCount++ }
    elseif ($line -cmatch '^\s*harmony\.PatchAll\(typeof\(([\w.]+)\)\)') { $hookCount++ }
    elseif ($line -cmatch '^\s*(\w+)\.Install\(harmony\);') { $hookCount++ }
    elseif ($line -match 'harmony\.PatchAll') { throw "Unrecognized patch registration in DSPCorePlugin.cs: $line" }
}
$eagerCount = $hookCount - $lazyCount
$transpilerCount = 0
foreach ($type in $Module.GetTypes()) {
    foreach ($method in $type.Methods) {
        if ($method.CustomAttributes.AttributeType.FullName -contains 'HarmonyLib.HarmonyTranspiler') { $transpilerCount++ }
    }
}
$runtimeSummary = "当前 ``DSPCorePlugin`` 共 **$hookCount 处补丁安装调用**（$eagerCount 处启动常驻 + $lazyCount 处首次登记安装），编译产物含 **$transpilerCount 个 ``[HarmonyTranspiler]`` 方法**："
if ($docs.RUNTIME -notmatch [regex]::Escape($runtimeSummary)) {
    if ($Update) {
        $updated = [regex]::Replace($docs.RUNTIME, '当前 `DSPCorePlugin` 共 \*\*\d+ 处补丁安装调用\*\*（\d+ 处启动常驻 \+ \d+ 处首次登记安装），编译产物含 \*\*\d+ 个 `\[HarmonyTranspiler\]` 方法\*\*：', $runtimeSummary)
        if ($updated -ceq $docs.RUNTIME) { throw 'docs/RUNTIME.md missing hook/transpiler summary line' }
        [IO.File]::WriteAllText("$root/docs/RUNTIME.md", $updated, [Text.UTF8Encoding]::new($false))
        $docs.RUNTIME = $updated
    } else {
        throw "docs/RUNTIME.md patch summary drifted (expected $hookCount hooks / $eagerCount eager / $lazyCount lazy / $transpilerCount transpilers). Update docs/RUNTIME.md or run with -UpdateReview"
    }
}
$tableSum = ($docs.RUNTIME.Split("`n") | Where-Object { $_ -match '^\|[^|]+\|[^|]+\|\s*(\d+)\s*\|' } | ForEach-Object { [int]$Matches[1] } | Measure-Object -Sum).Sum
if ($tableSum -ne $transpilerCount) {
    throw "docs/RUNTIME.md transpiler table sum ($tableSum) != compiled count ($transpilerCount)"
}

# 4. Verify ACCEPTANCE.md table has non-empty positive/negative/gap columns and backing test suites exist.
$logic = Read-Source 'tests/DSPCore.LogicTests/Program.cs'
$layout = Read-Source 'tests/DSPCore.UiLayoutTests/Program.cs'
$logicEntries = [regex]::Matches($logic, '(?m)^\s*Run\("[^"]+", ([\w.]+)\);') | ForEach-Object { $_.Groups[1].Value }
$uiEntries = [regex]::Matches($layout, '(?m)^\s*([A-Z]\w+)\(\);') | ForEach-Object { $_.Groups[1].Value }
$requiredLogic = @(
    'RecipeExampleRegistration', 'TutorialExampleRegistration', 'ProtoPipelinePhaseTests',
    'CompleteRecipeOrNothing', 'ProtoPipelineInvalidUnlockTests', 'RecipeContentFileTests',
    'RecipeCategoryTests', 'RecipeTypeAuthoringTests', 'GroupedBuildBarTests',
    'BuildBarConflictsAndOverrides', 'BlueprintOtherPaste', 'BlueprintVetoAndCount',
    'EntityUpgrades', 'ParallelFactoryTicks', 'ProliferatorStackBoundaryTests.Run',
    'SaveContextRegistrations', 'StrictSaveImports', 'GlobalSaveOverview',
    'VirtualStatsPendingRoundTrip', 'VirtualStatsMutationBoundary', 'MegaReceiverAuthority',
    'MegaTickIsolation', 'MenuWindowUpdateAndDialogEscape', 'ReleaseOnlyOwnedInputFocus',
    'ReinspectClosedBuildingWindow', 'LegacyTabRouting', 'ProtoPipelineLegacyLifecycleTests',
    'LegacyBuildBarRouting', 'LegacySaveRouting', 'MultiplayerDeliveryOwnership',
    'NebulaScopedClientDelivery', 'IconSetAtlasExpansionAndDxbcPatching', 'VeinsPlanetThemesAndTechHooks',
    'MatrixTests', 'RecipeSlotTests', 'MultiProductTests'
)
foreach ($id in $requiredLogic) {
    if ($id -cnotin $logicEntries) { throw "Missing logic test backing docs/ACCEPTANCE.md: $id" }
}
foreach ($id in @('PublicLayoutApiRoundTrip', 'PreviewFailureRestoresPreviousStateAndCleansPartialControls')) {
    if ($id -cnotin $uiEntries) { throw "Missing UI layout test backing docs/ACCEPTANCE.md: $id" }
}
$rows = @($docs.ACCEPTANCE.Split("`n") | Where-Object { $_.StartsWith('| **') })
if ($rows.Count -lt 12) { throw "Expected >= 12 capability rows in docs/ACCEPTANCE.md, found $($rows.Count)" }
foreach ($row in $rows) {
    $cells = $row.Split('|')
    if ($cells.Count -ne 6 -or $cells[2].Trim().Length -eq 0 -or $cells[3].Trim().Length -eq 0 -or $cells[4].Trim().Length -eq 0) {
        throw "Incomplete acceptance row in docs/ACCEPTANCE.md: $row"
    }
}

Write-Output "[PASS] Review docs: $checkedApis verified APIs, $hookCount hooks ($eagerCount eager/$lazyCount lazy), $transpilerCount transpilers, $($rows.Count) test capability rows"
