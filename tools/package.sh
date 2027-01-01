#!/usr/bin/env bash
# Build every file of a release in bin/release-<version>: both packages, HT.dll and the installers.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' HoryTweaks.csproj | head -n 1)
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "No version in HoryTweaks.csproj" >&2; exit 1; }
loader=785
commit=6abdba4
declare -A sums=(
    [x64]=2a7cbf74d26abe4765c3e662db1721b923bac39849ebfef2ca5dc7de7e2d9b7f
    [x86]=e8f336ff73061eb3bbee8dd73bf4d4b7d3feb5884b30ae3720e3babc9f1ca63b
)
dotnet build HoryTweaks.csproj -c Release -v:q -p:AmongUs= -p:NuGetAudit=false
out="bin/release-$version"
cache=bin/bepinex
mkdir -p "$out" "$cache"
for arch in x64 x86; do
    zip="$cache/BepInEx-be.$loader-$arch.zip"
    [[ -f "$zip" ]] || curl -fL "https://builds.bepinex.dev/projects/bepinex_be/$loader/BepInEx-Unity.IL2CPP-win-$arch-6.0.0-be.$loader%2B$commit.zip" -o "$zip"
    echo "${sums[$arch]}  $zip" | sha256sum -c --quiet
    name="HoryTweaks-$version.zip"
    [[ $arch == x64 ]] || name="HoryTweaks-$version-$arch.zip"
    work=$(mktemp -d)
    unzip -q "$zip" -d "$work"
    mkdir -p "$work/BepInEx/plugins"
    cp bin/Release/net6.0/HT.dll "$work/BepInEx/plugins/"
    cp LICENSE "$work/HoryTweaks-LICENSE.txt"
    rm -f "$out/$name"
    (cd "$work" && zip -qr -X "$OLDPWD/$out/$name" .)
    rm -r "$work"
    declare "sha_$arch=$(sha256sum "$out/$name" | cut -d' ' -f1)"
done
cp bin/Release/net6.0/HT.dll "$out/"
for script in install.sh install.ps1 install.cmd; do
    sed "s/@VERSION@/$version/g; s/@SHA_X64@/$sha_x64/g; s/@SHA_X86@/$sha_x86/g; s/@LOADER@/$loader/g" "installer/$script" >"$out/$script"
done
# Command Prompt misreads labels and blocks in files with Unix line endings.
sed -i 's/$/\r/' "$out/install.cmd"
chmod +x "$out/install.sh"
bash -n "$out/install.sh"
(cd "$out" && sha256sum -- *.zip HT.dll install.* >SHA256SUMS)
ls -l "$out"
