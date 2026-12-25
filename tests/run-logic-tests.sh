#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DSPCORE_LAYOUT_EDITOR_CONTENT="$(node "$repo_root/tests/verify-layout-editor.js" --emit-content)"
export DSPCORE_LAYOUT_EDITOR_CONTENT
dotnet run --project "$repo_root/tests/DSPCore.LogicTests/DSPCore.LogicTests.csproj"
dotnet run --no-build --project "$repo_root/tests/DSPCore.LogicTests/DSPCore.LogicTests.csproj" -- --reverse
dotnet run --project "$repo_root/tests/DSPCore.UiLayoutTests/DSPCore.UiLayoutTests.csproj"
