#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
version="$(sed -nE 's/.*"version_number"[[:space:]]*:[[:space:]]*"([^"]+)".*/\1/p' "$repo_root/manifest.json")"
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

editor=plugins/DSPCore/LayoutEditor
grep -Fxq "$editor/index.html" <<<"$core_listing"
for asset in $(grep -oE '(js/[a-z-]+\.js|styles\.css)' "$repo_root/tools/DSPCore.LayoutEditor/index.html"); do
    grep -Fxq "$editor/$asset" <<<"$core_listing" || { echo "Missing editor asset: $asset" >&2; exit 1; }
done

grep -qx "plugins/DSPCore/DSPCore.dll" <<<"$core_listing"
grep -Fxq "plugins/DSPCore/DSPCore.xml" <<<"$core_listing"
grep -qx "plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge" <<<"$core_listing"
grep -qx "patchers/DSPCore.Preloader.dll" <<<"$core_listing"

if grep -qx "plugins/DSPCore/DSPCore.NebulaAdapter.dll" <<<"$core_listing"; then
    echo "Core package must bundle NebulaAdapter as a lazy-loaded .bridge file, not a BepInEx-scanned .dll." >&2
    exit 1
fi
