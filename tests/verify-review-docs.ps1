# Called by verify-public-api after compiling the examples against this module.
param([Parameter(Mandatory)]$Module, [switch]$Update)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$cfg = Split-Path (Split-Path $Module.FileName -Parent) -Leaf

$indexPath = Join-Path $root 'docs/review/index.html'
if (!(Test-Path -LiteralPath $indexPath -PathType Leaf)) { throw 'Missing docs/review/index.html' }

$aiDoc = [IO.File]::ReadAllText((Join-Path $root 'docs/AI-WORKFLOW.md')).Replace("`r`n", "`n")
foreach ($link in [regex]::Matches($aiDoc, '\]\(([^)#]+)(?:#[^)]*)?\)')) {
    $path = $link.Groups[1].Value
    if ($path -notmatch '^https?://' -and !(Test-Path -LiteralPath "$root/docs/$path" -PathType Leaf)) {
        throw "docs/AI-WORKFLOW.md broken link: $path"
    }
}

& "$root/tools/build-review-site.ps1" -Configuration $cfg -Update:$Update
if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "build-review-site failed with exit code $LASTEXITCODE" }

node -e "const fs=require('fs');global.window={};eval(fs.readFileSync(process.argv[1],'utf8'));const d=window.DSPCORE_REVIEW_DATA;for(const k of ['lifecycleStages','decisions','inGameBacklog','legacyCompat','modules'])if(!Array.isArray(d[k]))throw new Error('Not array: '+k);for(const m of d.modules)for(const f of ['decisions','examples','apis','runtimeFlow','limits','positiveTests','negativeTests','backingTests','vanillaTargets','transpilerDetails'])if(!Array.isArray(m[f]))throw new Error('Not array: '+m.id+'.'+f);" "$root/docs/review/review-data.js"
if ($LASTEXITCODE -ne 0) { throw "review-data.js JS shape check failed" }
