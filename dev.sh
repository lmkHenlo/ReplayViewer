#!/usr/bin/env bash
# Developer tool: unit tests, a check of the game's members and a look inside a replay.
#   ./dev.sh test [Area]    ./dev.sh check [save]    ./dev.sh inspect <file>    ./dev.sh sample <file> [busy | things]
# MANAGED and BEPINEX_CORE point at the game's Managed folder and BepInEx's core folder.
set -euo pipefail
MANAGED="${MANAGED:-/mnt/user-data/uploads/Super Battle Golf/Super Battle Golf_Data/Managed}"
BEPINEX_CORE="${BEPINEX_CORE:-/home/claude/refs/bepinex/BepInEx/core}"
HERE="$(cd "$(dirname "$0")" && pwd)"
# A file is named from where you are.
case "${1:-}" in inspect | sample) [ $# -lt 2 ] || set -- "$1" "$(realpath -m -- "$2")" "${@:3}" ;; esac
cd "$HERE"
# The tool needs no packages, so restore reads an empty folder and works offline.
mkdir -p "$HERE/obj/no-packages"
# check looks at the built plugin, so it builds the current source first.
if [ "${1:-}" = check ]; then
  MANAGED="$MANAGED" BEPINEX_CORE="$BEPINEX_CORE" ./build.sh
  set -- check "$MANAGED" "$BEPINEX_CORE" "${@:2}"
fi
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet run --project tools/Dev -c Release -p:ManagedDir="$MANAGED" -p:BepInExCore="$BEPINEX_CORE" \
  -p:RestoreSources="$HERE/obj/no-packages" -- "$@"
