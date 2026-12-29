#!/usr/bin/env bash
# Build and inspect both plugins without installing either one.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
core=${BEPINEX_DIR:-"$HOME/.steam/steam/steamapps/common/Among Us/BepInEx"}
android=${ANDROID_INTEROP:-"$HOME/.cache/bepinex/game-libs/AmongUs.GameLibs.Android/2026.9.29/interop/1.4.6-ci.426"}
args=(-v:q -p:AmongUs=)
if [[ ${HT_OFFLINE:-0} == 1 ]]; then
    args+=(-p:RestoreSources="${NUGET_PACKAGES:-$HOME/.nuget/packages}" -p:NuGetAudit=false)
fi
python3 tools/check-presets.py
dotnet build tests/HoryTweaks.Tests -c Release "${args[@]}"
dotnet run --project tests/HoryTweaks.Tests -c Release --no-build
dotnet build tests/HoryTweaks.Interop -c Release "${args[@]}"
for config in Android Release; do
    dotnet build HoryTweaks.csproj -c "$config" "${args[@]}"
done
inspect() { dotnet run --project tests/HoryTweaks.Interop -c Release --no-build -- "$@"; }
inspect bin/Release/net6.0/HT.dll "$core"
inspect bin/Android/net8.0/HT.dll "$core" "$android"
git diff --check
