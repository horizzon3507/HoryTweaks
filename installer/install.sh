#!/usr/bin/env bash
# HoryTweaks installer for Linux (Steam with Proton, Heroic, Wine).
#   curl -fsSL https://github.com/horizzon3507/HoryTweaks/releases/latest/download/install.sh | bash
set -euo pipefail

VERSION='@VERSION@'
SHA_X64='@SHA_X64@'
SHA_X86='@SHA_X86@'
LOADER=@LOADER@
APP=945360
EPIC=963137e4c29d4c79a81323b8fab03a40
LAUNCH='WINEDLLOVERRIDES="winhttp=n,b" %command%'

say() { printf '%s\n' "$*"; }
step() { printf '\033[1;36m==>\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33mWarning:\033[0m %s\n' "$*" >&2; }
die() { printf '\033[1;31mError:\033[0m %s\n' "$*" >&2; exit 1; }

usage() {
    cat <<'TEXT'
HoryTweaks installer

  --dir PATH      Among Us folder, when it is not found on its own
  --prefix PATH   Wine prefix of that folder (the one with user.reg)
  --uninstall     remove HoryTweaks and keep BepInEx and your other mods
  --force         install even if Among Us looks open
  --help          show this text

Through curl, pass options after "bash -s --":
  curl -fsSL <address>/install.sh | bash -s -- --uninstall
TEXT
}

games=() prefixes=()

add_game() {
    local dir=$1 prefix=${2:-} known
    [[ -f "$dir/Among Us.exe" ]] || return 0
    dir=$(cd "$dir" && pwd -P)
    for known in "${games[@]}"; do [[ "$known" != "$dir" ]] || return 0; done
    games+=("$dir")
    prefixes+=("$prefix")
}

# The folder that holds user.reg. Proton keeps it one level down.
prefix_of() {
    if [[ -f "$1/pfx/user.reg" ]]; then say "$1/pfx"; elif [[ -f "$1/user.reg" ]]; then say "$1"; fi
}

find_games() {
    local root library file path config
    for root in "$HOME/.local/share/Steam" "$HOME/.steam/steam" "$HOME/.steam/root" \
        "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam" "$HOME/.var/app/com.valvesoftware.Steam/data/Steam" \
        "$HOME/snap/steam/common/.local/share/Steam"; do
        file="$root/steamapps/libraryfolders.vdf"
        [[ -f "$file" ]] || continue
        while IFS= read -r library; do
            [[ -n "$library" ]] || continue
            add_game "$library/steamapps/common/Among Us" "$(prefix_of "$library/steamapps/compatdata/$APP")"
        done < <(say "$root"; sed -n 's/^[[:space:]]*"path"[[:space:]]*"\(.*\)"[[:space:]]*$/\1/p' "$file")
    done
    for config in "$HOME/.config/heroic" "$HOME/.var/app/com.heroicgameslauncher.hgl/config/heroic"; do
        file="$config/legendaryConfig/legendary/installed.json"
        [[ -f "$file" ]] || continue
        path=$(tr -d '\n' <"$file" | sed -n "s/.*\"$EPIC\"[^}]*\"install_path\"[[:space:]]*:[[:space:]]*\"\([^\"]*\)\".*/\1/p")
        [[ -n "$path" ]] || continue
        file="$config/GamesConfig/$EPIC.json"
        root=''
        [[ ! -f "$file" ]] || root=$(sed -n 's/.*"winePrefix"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$file" | head -n 1)
        add_game "$path" "${root:+$(prefix_of "$root")}"
    done
}

# x64 or x86, read from the executable's own header.
machine() {
    local offset
    offset=$(od -An -tu4 -j60 -N4 "$1" 2>/dev/null | tr -d ' ')
    [[ "$offset" =~ ^[0-9]+$ ]] || return 0
    case $(od -An -tx1 -j$((offset + 4)) -N2 "$1" 2>/dev/null | tr -d ' ') in
        6486) say x64 ;;
        4c01) say x86 ;;
    esac
}

# Build number of the BepInEx 6 in the folder, or 0.
loader_build() {
    local core="$1/BepInEx/core/BepInEx.Core.dll" build=''
    [[ ! -f "$core" || ! -f "$1/BepInEx/core/BepInEx.Unity.IL2CPP.dll" ]] ||
        build=$(tr -d '\0' <"$core" | LC_ALL=C grep -ao '6\.0\.0-be\.[0-9]*' | head -n 1 || true)
    build=${build##*.}
    say "${build:-0}"
}

fetch() {
    if [[ -d "$source" ]]; then cp -- "$source/$1" "$2"
    else curl -fL --retry 3 --connect-timeout 20 --progress-bar "$source/$1" -o "$2"; fi || die "Could not download $1 from $source"
}

unpack() {
    mkdir -p "$2"
    if command -v unzip >/dev/null; then unzip -qo "$1" -d "$2"
    elif command -v bsdtar >/dev/null; then bsdtar -xf "$1" -C "$2"
    elif command -v python3 >/dev/null; then python3 -m zipfile -e "$1" "$2"
    elif command -v 7z >/dev/null; then 7z x -y "-o$2" "$1" >/dev/null
    else die "Install unzip and run this again."; fi
}

# The game itself, or the Wine server of its prefix, which writes user.reg back when it closes.
busy() {
    ! pgrep -x 'Among Us[.]exe' >/dev/null 2>&1 || return 0
    [[ -n "$1" ]] || return 1
    local pid
    for pid in $(pgrep -x wineserver 2>/dev/null || true); do
        ! grep -qzF "WINEPREFIX=$1" "/proc/$pid/environ" 2>/dev/null || return 0
    done
    return 1
}

# Wine loads its own winhttp.dll unless told otherwise, and then the mod never starts.
# The setting only covers Among Us.exe and survives game and Proton updates.
override() {
    local reg="$1/user.reg" new
    new=$(mktemp "$1/user.reg.XXXXXX")
    KEY='[Software\\Wine\\AppDefaults\\Among Us.exe\\DllOverrides]' STAMP=$(date +%s) awk '
        BEGIN { key = ENVIRON["KEY"]; line = "\"winhttp\"=\"native,builtin\"" }
        substr($0, 1, 1) == "[" {
            inside = index($0, key) == 1
            print
            if (inside) { print line; done = 1 }
            next
        }
        inside && index($0, "\"winhttp\"=") == 1 { next }
        { print }
        END { if (!done) printf "\n%s %s\n%s\n", key, ENVIRON["STAMP"], line }' "$reg" >"$new"
    chmod --reference="$reg" "$new"
    [[ -f "$reg.before-horytweaks" ]] || cp -p -- "$reg" "$reg.before-horytweaks"
    mv -f -- "$new" "$reg"
}

set_aside() {
    [[ -e "$game/$1" ]] || return 0
    mkdir -p "$backup/$(dirname "$1")"
    mv -- "$game/$1" "$backup/$1"
}

main() {
    local dir='' given='' uninstall=0 force=0
    source=${HT_SOURCE:-https://github.com/horizzon3507/HoryTweaks/releases/download/$VERSION}
    while (($#)); do
        case $1 in
            --dir) dir=${2:?--dir needs a folder}; shift ;;
            --prefix) given=${2:?--prefix needs a folder}; shift ;;
            --uninstall) uninstall=1 ;;
            --force) force=1 ;;
            -h | --help) usage; return ;;
            *) usage >&2; die "Unknown option: $1" ;;
        esac
        shift
    done
    [[ "$VERSION" != @* ]] || die "This is the template. Use the install.sh of a release."
    ((EUID != 0)) || die "Run this as your own user, without sudo."
    local tool
    for tool in curl sed awk od sha256sum; do command -v "$tool" >/dev/null || die "Missing command: $tool"; done

    if [[ -n "$dir" ]]; then
        dir=${dir%/Among Us.exe}
        [[ -f "$dir/Among Us.exe" ]] || die "There is no Among Us.exe in $dir"
        find_games
        local real i
        real=$(cd "$dir" && pwd -P)
        for i in "${!games[@]}"; do [[ "${games[i]}" != "$real" || -n "$given" ]] || given=${prefixes[i]}; done
        games=("$real") prefixes=("$given")
    else
        find_games
    fi
    ((${#games[@]})) || die 'Among Us was not found. Install it first, or run again with --dir "/path/to/Among Us".'

    local pick=0
    if ((${#games[@]} > 1)); then
        say "Found more than one Among Us:"
        local i
        for i in "${!games[@]}"; do say "  $((i + 1))) ${games[i]}"; done
        { : </dev/tty; } 2>/dev/null || die 'Choose one with --dir "/path".'
        read -r -p "Which one? [1] " pick </dev/tty
        pick=$((${pick:-1} - 1)) 2>/dev/null || die "Not a valid choice."
        ((pick >= 0 && pick < ${#games[@]})) || die "Not a valid choice."
    fi
    game=${games[pick]}
    local prefix=${prefixes[pick]}
    [[ -z "$given" ]] || { prefix=$(prefix_of "$given"); [[ -n "$prefix" ]] || die "There is no user.reg in $given"; }
    step "Among Us: $game"
    [[ -w "$game" ]] || die "You cannot write to that folder."
    if ((!force)) && busy "$prefix"; then die "Close Among Us, wait a few seconds and run this again."; fi

    if ((uninstall)); then
        [[ -f "$game/BepInEx/plugins/HT.dll" ]] || die "HoryTweaks is not installed there."
        rm -- "$game/BepInEx/plugins/HT.dll"
        step "HoryTweaks was removed. BepInEx, your other mods and HT-DATA stay."
        return
    fi

    local arch zip sha
    arch=$(machine "$game/Among Us.exe")
    case $arch in
        x64) zip="HoryTweaks-$VERSION.zip" sha=$SHA_X64 ;;
        x86) zip="HoryTweaks-$VERSION-x86.zip" sha=$SHA_X86
            warn "This is a 32-bit Among Us. HoryTweaks was not tested on it." ;;
        *) die "Among Us.exe is not a Windows program this mod supports." ;;
    esac

    work=$(mktemp -d)
    trap 'rm -rf -- "$work"' EXIT
    step "Downloading HoryTweaks $VERSION ($arch)"
    fetch "$zip" "$work/mod.zip"
    [[ $(sha256sum "$work/mod.zip" | cut -d' ' -f1) == "$sha" ]] || die "The download is damaged. Nothing was changed. Try again."
    unpack "$work/mod.zip" "$work/mod"
    [[ -s "$work/mod/BepInEx/plugins/HT.dll" ]] || die "The package is incomplete. Nothing was changed."

    backup="$game/HoryTweaks-backup-$(date +%Y%m%d-%H%M%S)"
    local build old
    build=$(loader_build "$game")
    for old in "$game"/BepInEx/plugins/HT*.dll; do
        [[ ! -f "$old" ]] || set_aside "BepInEx/plugins/${old##*/}"
    done
    if ((build >= LOADER)) && [[ $(machine "$game/winhttp.dll") == "$arch" && -d "$game/dotnet" ]]; then
        step "Keeping your BepInEx (be.$build)"
        mkdir -p "$game/BepInEx/plugins"
        cp -- "$work/mod/BepInEx/plugins/HT.dll" "$game/BepInEx/plugins/HT.dll"
    else
        step "Installing BepInEx be.$LOADER"
        for old in BepInEx/core dotnet winhttp.dll doorstop_config.ini .doorstop_version; do set_aside "$old"; done
        cp -r -- "$work/mod/." "$game/"
    fi
    cmp -s "$work/mod/BepInEx/plugins/HT.dll" "$game/BepInEx/plugins/HT.dll" || die "HT.dll was not copied correctly."
    [[ ! -d "$backup" ]] || say "    The files it replaced are in ${backup##*/}"

    if [[ -n "$prefix" ]]; then
        override "$prefix"
        step "Wine is set to load the mod"
    else
        warn "No Wine prefix was found, so the mod will not load yet."
        say "    Open the game once and run this again, or put this in the launch options:"
        say "    $LAUNCH"
    fi
    step "HoryTweaks $VERSION is installed. Open Among Us as usual."
    say "    The first start needs internet and can take a few minutes on a black screen."
}

main "$@"
