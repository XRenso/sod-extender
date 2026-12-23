#!/usr/bin/env bash
# SOD Extender: Steam launch option for Linux / Steam Deck (the Windows game under Proton).
# Copies the engine files into the game folder when they are missing or old, then runs the Steam command.
item=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
rt="$item/Runtime"
game=""
for arg in "$@"; do
    [[ ${arg##*/} == "Shadows of Doubt.exe" && -f $arg ]] && game=$(cd -- "$(dirname -- "$arg")" && pwd -P)
done
install_files() {
    local ours="$game/BepInEx/plugins/SodExtender" src="$rt" dst="$game"
    [[ -f "$game/winhttp.dll" && -f "$game/dotnet/coreclr.dll" ]] && cmp -s "$rt/sodextender-engine.txt" "$ours/sodextender-engine.txt" && return 0
    # A BepInEx that is not ours stays as it is: only our plugin folder is added.
    if [[ -f "$game/BepInEx/core/BepInEx.Core.dll" && ! -f "$ours/SodExtender.Loader.dll" ]]; then
        src="$rt/BepInEx/plugins/SodExtender"; dst="$ours"
    fi
    mkdir -p "$ours" || return 1
    local entry cfg="$game/BepInEx/config/BepInEx.cfg" saved=""
    [[ -f $cfg ]] && saved=$(cat -- "$cfg"; printf x)
    for entry in "$src"/* "$src"/.[!.]*; do
        case ${entry##*/} in
            sodextender-engine.txt) continue ;;
            doorstop_config.ini) [[ -f "$dst/doorstop_config.ini" ]] && continue ;;
        esac
        [[ -e $entry ]] || continue
        cp -Rf -- "$entry" "$dst/" || return 1
    done
    [[ -n $saved ]] && printf '%s' "${saved%x}" > "$cfg"  # the player's BepInEx settings stay
    cp -f -- "$rt/sodextender-engine.txt" "$ours/sodextender-engine.txt"
}
if [[ -n $game && -f "$rt/sodextender-engine.txt" ]]; then
    install_files || echo "SOD Extender: could not copy files to $game" >&2
fi
export WINEDLLOVERRIDES="${WINEDLLOVERRIDES:+$WINEDLLOVERRIDES;}winhttp=n,b"
exec "$@"
