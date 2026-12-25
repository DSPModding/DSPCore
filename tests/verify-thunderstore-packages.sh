#!/usr/bin/env bash
set -euo pipefail
export LC_ALL=C

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
configuration="${1:-Release}"
if [[ $# -gt 1 || ( "$configuration" != Release && "$configuration" != Debug ) ]]; then
    echo 'Usage: verify-thunderstore-packages.sh [Release|Debug]' >&2
    exit 1
fi
version="$(sed -nE 's/.*"version_number"[[:space:]]*:[[:space:]]*"([0-9]+\.[0-9]+\.[0-9]+)".*/\1/p' "$repo_root/manifest.json")"
core_zip="$repo_root/artifacts/thunderstore/DSPModding-DSPCore-$version.zip"
legacy_adapter_zip="$repo_root/artifacts/thunderstore/DSPModding-DSPCore_NebulaAdapter-$version.zip"

if [[ ! -f "$core_zip" ]]; then
    echo "Missing core package zip: $core_zip" >&2
    exit 1
fi

if [[ -f "$legacy_adapter_zip" ]]; then
    echo "Legacy standalone Nebula adapter zip must not be generated: $legacy_adapter_zip" >&2
    exit 1
fi

core_listing="$(unzip -Z1 "$core_zip")"
require_entry() {
    grep -Fxq "$1" <<<"$core_listing" || { echo "Missing package entry: $1" >&2; exit 1; }
}
require_copy() {
    require_entry "$1"
    if ! unzip -p "$core_zip" "$1" | cmp -s - "$repo_root/$2"; then
        echo "Package entry $1 differs from $2" >&2
        exit 1
    fi
}

require_copy manifest.json manifest.json
require_entry icon.png
require_copy plugins/DSPCore/DSPCore.dll "DSPCore/bin/$configuration/DSPCore.dll"
require_copy plugins/DSPCore/DSPCore.xml "DSPCore/bin/$configuration/DSPCore.xml"
require_copy plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge "DSPCore.NebulaAdapter/bin/$configuration/DSPCore.NebulaAdapter.dll"
require_copy patchers/DSPCore.Preloader.dll "DSPCore.Preloader/bin/$configuration/DSPCore.Preloader.dll"
non_manual_entries="$(grep -Fxv 'plugins/DSPCore/Developer/tests/DSPCore.SmokeMod/README.md' <<<"$core_listing")"
if [[ $(grep -Eic '\.(dll|bridge)$' <<<"$core_listing") -ne 3 ]] ||
    grep -Eiq '(^|/)(bin|obj|tests)/|DefaultPath\.props$|\.pdb$|DSPCore\.SmokeMod' <<<"$non_manual_entries"; then
    echo 'Unexpected runtime binary, local file or test artifact in package' >&2
    exit 1
fi

store="$(unzip -p "$core_zip" README.md)"
grep -Fq '<summary>简体中文</summary>' <<<"$store"
grep -Fq '<summary>English</summary>' <<<"$store"
if grep -Fq '<!-- thunderstore:' <<<"$store"; then
    echo 'Store README contains source section markers' >&2
    exit 1
fi

editor=plugins/DSPCore/LayoutEditor
require_copy "$editor/index.html" tools/DSPCore.LayoutEditor/index.html
for asset in $(grep -oE '(js/[a-z-]+\.js|styles\.css)' "$repo_root/tools/DSPCore.LayoutEditor/index.html"); do
    require_copy "$editor/$asset" "tools/DSPCore.LayoutEditor/$asset"
done

dev=plugins/DSPCore/Developer
for file in README.md README-EN.md tests/DSPCore.SmokeMod/README.md \
    DSPCore/{Compatibility/Takeover,Systems/Interface/RecipeSurfaces}/{README.md,README-EN.md} \
    DSPCore/Authoring/AI.md DSPCore/Authoring/Content/Builders/Examples/PrecisionAssemblyExample.cs \
    tools/DSPCore.LayoutEditor/{README.md,README-EN.md} \
    DSPCore/Authoring/Content/DataPhases/Examples/content.json Templates/Starter/{Starter.csproj,Plugin.cs,README.md,README-EN.md} \
    Templates/Resource/{Resource.csproj,Locale/zh-CN.json,Locale/en-US.json} \
    Templates/Vanilla/{zh-CN,en-US,de-DE,fr-FR,es-ES,ja-JA,ko-KO,ru-RU}/Vanilla.cs; do
    require_copy "$dev/$file" "$file"
done
while IFS= read -r -d '' source; do
    require_entry "$dev/${source#"$repo_root/"}"
done < <(find "$repo_root/DSPCore/Authoring" \( -name bin -o -name obj \) -prune -o -type f \( -name '*.md' -o -path '*/Examples/*.cs' -o -path '*/Examples/*.json' \) -print0)
if [[ $(grep -Ec "^$dev/docs/[^/]+\.pdf$" <<<"$core_listing") -ne 2 ]]; then
    echo 'Expected both developer PDF guides' >&2
    exit 1
fi

echo "[PASS] DSPCore $version ($configuration), single package, editor and developer files"
