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

node -e "const fs=require('fs');const html=fs.readFileSync(process.argv[1],'utf8');const m=html.match(/\/\* REVIEW_DATA_START \*\/([\s\S]*?)\/\* REVIEW_DATA_END \*\//);if(!m)throw new Error('Missing embedded data block');global.window={};eval(m[1]);const d=window.DSPCORE_REVIEW_DATA;if('reviewItems' in d || /review-items|ratePop|drawerBtn|proposal-banner|data-approve|window\.getSelection/.test(html))throw new Error('Unexpected feedback UI or data');for(const k of ['lifecycleStages','decisions','inGameBacklog','modules'])if(!Array.isArray(d[k]))throw new Error('Not array: '+k);for(const mod of d.modules)for(const f of ['decisions','examples','apis','runtimeFlow','limits','positiveTests','negativeTests','backingTests','vanillaTargets','transpilerDetails'])if(!Array.isArray(mod[f]))throw new Error('Not array: '+mod.id+'.'+f);" "$root/docs/review/index.html"
if ($LASTEXITCODE -ne 0) { throw "docs/review/index.html embedded JS shape check failed" }
