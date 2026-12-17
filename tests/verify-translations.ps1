param(
    [Parameter(Mandatory = $true)]
    [string]$LocaleDir,
    [string]$BaseLanguage = 'zh-CN',
    [string[]]$RequiredLanguages = @('zh-CN', 'en-US', 'fr-FR', 'de-DE', 'ja-JA', 'ko-KO', 'es-ES', 'ru-RU')
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $LocaleDir)) {
    Write-Error "Locale directory not found: $LocaleDir"
    exit 1
}

function Get-FormatPlaceholderSet {
    param([string]$Text)
    $set = New-Object 'System.Collections.Generic.HashSet[int]'
    if ([string]::IsNullOrEmpty($Text)) { return ,$set }
    $len = $Text.Length
    $i = 0
    while ($i -lt $len) {
        $ch = $Text[$i]
        if ($ch -eq '{') {
            if ($i + 1 -lt $len -and $Text[$i + 1] -eq '{') { $i += 2; continue }
            $j = $i + 1
            $num = 0
            $hasDigit = $false
            while ($j -lt $len -and $Text[$j] -ge '0' -and $Text[$j] -le '9') {
                $hasDigit = $true
                $num = $num * 10 + ([int]$Text[$j] - [int]'0')
                $j++
            }
            if (-not $hasDigit) { throw "Malformed '{' placeholder in: $Text" }
            while ($j -lt $len -and $Text[$j] -ne '}') {
                if ($Text[$j] -eq '{') { throw "Nested '{' placeholder in: $Text" }
                $j++
            }
            if ($j -ge $len -or $Text[$j] -ne '}') { throw "Unclosed '{' placeholder in: $Text" }
            [void]$set.Add($num)
            $i = $j + 1
        }
        elseif ($ch -eq '}') {
            if ($i + 1 -lt $len -and $Text[$i + 1] -eq '}') { $i += 2; continue }
            throw "Unmatched '}' placeholder in: $Text"
        }
        else {
            $i++
        }
    }
    return ,$set
}

$errors = New-Object 'System.Collections.Generic.List[string]'
$tables = @{}

Add-Type -AssemblyName System.Web.Extensions
$serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$serializer.MaxJsonLength = 67108864

foreach ($lang in $RequiredLanguages) {
    $file = Join-Path $LocaleDir "$lang.json"
    if (-not (Test-Path $file)) {
        $errors.Add("Missing language file: $file")
        continue
    }

    try {
        $raw = [System.IO.File]::ReadAllText($file, [System.Text.Encoding]::UTF8)
        $dict = $serializer.Deserialize($raw, [System.Collections.Generic.Dictionary[string, string]])
        if ($null -eq $dict) {
            $errors.Add("Empty or null JSON object: $file")
            continue
        }
        $tables[$lang] = $dict
    }
    catch {
        $errors.Add("Invalid JSON in $file : $($_.Exception.Message)")
    }
}

if (-not $tables.ContainsKey($BaseLanguage)) {
    Write-Error "Base language '$BaseLanguage' failed to load."
    foreach ($err in $errors) { Write-Error $err }
    exit 1
}

$base = $tables[$BaseLanguage]
$baseKeys = $base.Keys

foreach ($lang in $RequiredLanguages) {
    if (-not $tables.ContainsKey($lang)) { continue }
    $cur = $tables[$lang]

    $missingCount = 0
    $blankCount = 0
    $placeholderMismatch = 0

    foreach ($k in $baseKeys) {
        if (-not $cur.ContainsKey($k)) {
            $missingCount++
            if ($missingCount -le 10) { $errors.Add("[$lang] Missing key: $k") }
            continue
        }

        $val = $cur[$k]
        if ([string]::IsNullOrWhiteSpace($val)) {
            $blankCount++
            if ($blankCount -le 10) { $errors.Add("[$lang] Blank value for key: $k") }
            continue
        }

        if ($lang -ne $BaseLanguage) {
            try {
                $basePh = Get-FormatPlaceholderSet $base[$k]
                $curPh = Get-FormatPlaceholderSet $val
                if (-not $basePh.SetEquals($curPh)) {
                    $placeholderMismatch++
                    if ($placeholderMismatch -le 10) { $errors.Add("[$lang] Placeholder mismatch for key '$k'") }
                }
            }
            catch {
                $placeholderMismatch++
                if ($placeholderMismatch -le 10) { $errors.Add("[$lang] Format error for key '$k': $($_.Exception.Message)") }
            }
        }
    }

    $extraCount = 0
    foreach ($k in $cur.Keys) {
        if (-not $base.ContainsKey($k)) {
            $extraCount++
            if ($extraCount -le 10) { $errors.Add("[$lang] Extra key not in $BaseLanguage : $k") }
        }
    }

    if ($missingCount -gt 10) { $errors.Add("[$lang] ... and $($missingCount - 10) more missing keys") }
    if ($blankCount -gt 10) { $errors.Add("[$lang] ... and $($blankCount - 10) more blank values") }
    if ($placeholderMismatch -gt 10) { $errors.Add("[$lang] ... and $($placeholderMismatch - 10) more placeholder mismatches") }
    if ($extraCount -gt 10) { $errors.Add("[$lang] ... and $($extraCount - 10) more extra keys") }
}

if ($errors.Count -gt 0) {
    foreach ($err in $errors) { Write-Host "[FAIL] $err" -ForegroundColor Red }
    exit 1
}

Write-Host "[PASS] $LocaleDir : $($RequiredLanguages.Count) languages x $($base.Count) keys verified (0 missing, 0 blank, 0 extra, 0 placeholder mismatches)." -ForegroundColor Green
exit 0
