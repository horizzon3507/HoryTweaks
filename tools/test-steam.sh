#!/usr/bin/env bash
# Run the installed Steam executable twice on a private loopback network.
# BepInEx, HT data and Proton saves are writable only in the test directory.
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."
export HT_STEAM_GUEST=0 HT_STEAM_STUDIO=0
case ${1:-} in
    '') export HT_STEAM_ROLES=0 ;;
    --roles) export HT_STEAM_ROLES=1 ;;
    --studio) export HT_STEAM_ROLES=1 HT_STEAM_STUDIO=1 ;;
    --guest) export HT_STEAM_ROLES=0 HT_STEAM_GUEST=1 ;;
    *) echo "Uso: bash tools/test-steam.sh [--roles|--guest|--studio]" >&2; exit 2 ;;
esac
steam=$(realpath "${STEAM_DIR:-$HOME/.local/share/Steam}")
game="$steam/steamapps/common/Among Us"
proton=$(realpath "${PROTON:-$steam/steamapps/common/Proton - Experimental/proton}")
prefix="$steam/steamapps/compatdata/945360"
plugin=bin/Release/net6.0/HT.dll
probe=tests/HoryTweaks.Steam/bin/Release/net6.0/HoryTweaks.Steam.dll
for tool in bwrap cage grim Xwayland ip timeout python3; do
    command -v "$tool" >/dev/null || { echo "Falta o comando $tool." >&2; exit 1; }
done
[[ -f "$game/Among Us.exe" && -x "$proton" && -d "$prefix/pfx" && -f "$plugin" ]] ||
    { echo "Falta o jogo da Steam, o Proton ou a build de PC." >&2; exit 1; }
if [[ ${HT_PARALLEL_OFFLINE:-0} != 1 ]] && { pgrep -ix 'Among Us.exe' >/dev/null || pgrep -f '[/]Among Us/Among Us[.]exe' >/dev/null; }; then
    echo "Feche o Among Us antes do teste." >&2
    exit 1
fi
python3 - <<'PY'
import socket, sys
try:
    with socket.socket(socket.AF_UNIX): pass
except OSError as error:
    sys.exit(f"Sem sockets locais para o Wine neste terminal ({error}).")
PY
if [[ ! -f "$probe" || tests/HoryTweaks.Steam/SteamCheck.cs -nt "$probe" ]]; then
    dotnet build tests/HoryTweaks.Steam -c Release -v:q -p:NuGetAudit=false
fi
mkdir -p bin/steam-tests
result=$(mktemp -d "$PWD/bin/steam-tests/run.XXXXXXXX")
work=$(mktemp -d "$result/runtime.XXXXXXXX")
echo "Relatório em $result"
cleanup() {
    for side in host guest; do
        local dir="$work/$side-data/BepInEx"
        [[ ! -f "$dir/result.txt" ]] || cp "$dir/result.txt" "$result/$side.txt"
        [[ ! -f "$dir/LogOutput.log" ]] || cp "$dir/LogOutput.log" "$result/$side.log"
        [[ ! -f "$dir/Unity.log" ]] || cp "$dir/Unity.log" "$result/$side-unity.log"
        [[ ! -s "$dir/screen.png" ]] || cp "$dir/screen.png" "$result/$side.png"
        if [[ -d "$work/$side-data/HT-DATA/Animations" ]]; then cp -r "$work/$side-data/HT-DATA/Animations" "$result/$side-animations"; fi
        for shot in tweaks evil notice vent invent summary player kill eject meeting pets; do
            [[ ! -s "$dir/$shot.png" ]] || cp "$dir/$shot.png" "$result/$shot.png"
        done
    done
    [[ "$work" == "$result"/runtime.???????? ]] && rm -r -- "$work" </dev/null
}
trap cleanup EXIT
mkdir "$work/host" "$work/guest"
# Proton takes dist.lock and can repair files/ before starting Wine. Keep
# those writes private and preserve paths used by the existing prefix.
proton_dir=$(dirname "$proton")
[[ -x "$proton_dir/files/bin/wineserver" ]] || { echo "Distribuição do Proton incompleta." >&2; exit 1; }
cp -a --reflink=auto "$proton_dir" "$work/proton"
mounts=(--bind "$work/proton" "$proton_dir")
for side in host guest; do
    if [[ $side == guest && $HT_STEAM_ROLES == 1 ]]; then continue; fi
    target="$work/$side"
    mounts+=(--ro-bind "$game" "$target")
    dir="$work/$side-data"
    mkdir -p "$dir/BepInEx/plugins" "$dir/prefix" "$dir/HT-DATA" "$dir/Language"
    cp -a --reflink=auto "$prefix/." "$dir/prefix/"
    mkdir -p "$dir/cache"
    for field in core interop unity-libs patchers; do
        cp -a --reflink=auto "$game/BepInEx/$field" "$dir/BepInEx/"
    done
    cp "$probe" "$dir/BepInEx/plugins/"
    if [[ "$side" == host || $HT_STEAM_GUEST == 1 ]]; then
        cp "$plugin" "$dir/BepInEx/plugins/"
        cmp "$plugin" "$dir/BepInEx/plugins/HT.dll"
    fi
    for field in BepInEx HT-DATA Language; do
        mounts+=(--bind "$dir/$field" "$target/$field")
    done
done

# The guest sees the same Steam files with a separate plugin directory. Never fall back to online mode.
timeout 240s bwrap --unshare-net --unshare-pid --new-session --die-with-parent \
    --ro-bind / / --proc /proc --dev-bind /dev /dev --tmpfs /tmp --bind "$work" "$work" \
    "${mounts[@]}" --unsetenv DISPLAY --unsetenv WAYLAND_DISPLAY --chdir "$work" \
    bash -s -- "$work/host" "$steam" "$proton" "$work" >"$result/launcher.log" 2>&1 <<'RUN' || {
set -euo pipefail
game=$1 steam=$2 proton=$3 work=$4
[[ "$proton" -ef "$work/proton/${proton##*/}" ]] || { echo "Falha ao isolar o Proton."; exit 1; }
ip -o link show dev lo | grep -Eq '<[^>]*UP[,>]' || { echo "Loopback indisponível"; exit 1; }
export STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam" SteamAppId=945360 SteamGameId=945360
export WINEDLLOVERRIDES="winhttp=n,b" PULSE_SERVER=unix:/nonexistent SDL_AUDIODRIVER=dummy
# Keep Proton's normal DXVK renderer. Both compositors have only a virtual output.
export WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 WLR_HEADLESS_OUTPUTS=1
launch() {
    local side=$1 target=$2
    cd "$target"
    export XDG_CACHE_HOME="$work/$side-data/cache"
    export XDG_RUNTIME_DIR="/tmp/ht-$side" STEAM_COMPAT_DATA_PATH="$work/$side-data/prefix" HT_STEAM_CHECK="$side"
    mkdir -m 700 "$XDG_RUNTIME_DIR"
    exec cage -- bash -c '
        printf "%s\n" "$WAYLAND_DISPLAY" >"$XDG_RUNTIME_DIR/output"
        exec "$@"' _ "$proton" run "$target/Among Us.exe" \
        -screen-fullscreen 0 -screen-width 800 -screen-height 450 -runInBackground -logFile "BepInEx/Unity.log"
}
diagnose() {
    local side dir runtime display
    for side in host guest; do
        dir="$work/$side-data/BepInEx"
        runtime="/tmp/ht-$side"
        [[ ! -f "$dir/result.txt" ]] || tail -n 8 "$dir/result.txt"
        [[ -s "$runtime/output" ]] || continue
        read -r display <"$runtime/output" || continue
        [[ "$display" =~ ^wayland-[0-9]+$ && -S "$runtime/$display" ]] || continue
        XDG_RUNTIME_DIR="$runtime" WAYLAND_DISPLAY="$display" timeout 4s grim "$dir/screen.png" || true
    done
}
trap diagnose ERR
wait_for() {
    local side=$1 text=$2 pid=$3 other check report="$work/$1-data/BepInEx/result.txt" last=0
    for i in {1..105}; do
        for other in host guest; do
            check="$work/$other-data/BepInEx/result.txt"
            if [[ -f "$check" ]] && grep -q '^FAIL' "$check"; then return 1; fi
        done
        if [[ -f "$report" ]]; then
            if grep -q "^$text" "$report"; then cat "$report"; return 0; fi
            # The Unity component reports every five seconds, including on the splash screen.
            if grep -q 'scene=' "$report"; then
                last=$(stat -c %Y "$report")
                if (( $(date +%s) - last > 35 )); then
                    echo "Sem atualização do Unity em $side por 35 segundos."
                    return 1
                fi
            fi
        fi
        if ! kill -0 "$pid" 2>/dev/null; then
            local status=0
            wait "$pid" || status=$?
            echo "O processo $side terminou antes de '$text' (código $status)."
            return 1
        fi
        sleep 1
    done
    echo "Timeout: $side $text"
    return 1
}
launch host "$game" &
host=$!
# Start an independent control without HT even if the host hangs on the splash screen.
wait_for host 'Test hooks ready' "$host"
if [[ $HT_STEAM_ROLES == 1 ]]; then
    shots="tweaks evil notice vent invent summary"
    result="PASS Vent"
    if [[ $HT_STEAM_STUDIO == 1 ]]; then
        shots="player kill eject meeting pets"
        result="PASS studio"
    fi
    for shot in $shots; do
        wait_for host "SHOT $shot" "$host"
        read -r display </tmp/ht-host/output
        XDG_RUNTIME_DIR=/tmp/ht-host WAYLAND_DISPLAY="$display" timeout 8s grim "$work/host-data/BepInEx/$shot.png"
        touch "$work/host-data/BepInEx/$shot.done"
    done
    wait_for host "$result" "$host"
    exit 0
fi
launch guest "$work/guest" &
guest=$!
wait_for host 'Joined local lobby' "$host"
touch "$work/guest-data/BepInEx/join.ready"
wait_for guest 'Joined local lobby' "$guest"
wait_for host PASS "$host"
wait_for guest 'PASS guest alias persisted' "$guest"
touch "$work/host-data/BepInEx/start.ready"
wait_for host 'PASS match' "$host"
touch "$work/guest-data/BepInEx/host.checked"
wait_for guest 'PASS match' "$guest"
touch "$work/host-data/BepInEx/evil.ready"
wait_for host 'PASS peer' "$host"
wait_for guest 'PASS peer' "$guest"
RUN
    tail -n 14 "$result/launcher.log" >&2
    exit 1
}
cat "$work"/*-data/BepInEx/result.txt
grep -q 'Loading \[HoryTweaks 2\.5\.0' "$work/host-data/BepInEx/LogOutput.log"
echo "Teste local da Steam concluído."
