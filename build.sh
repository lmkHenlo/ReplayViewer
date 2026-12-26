#!/usr/bin/env bash
# Dev build on Linux/macOS with the .NET SDK's C# compiler (the same compiler build.ps1 uses on Windows).
#   ./build.sh
# MANAGED and BEPINEX_CORE point at the game's Managed folder and BepInEx's core folder. DEV=1 defines DEV_BUILD.
set -euo pipefail
MANAGED="${MANAGED:-/mnt/user-data/uploads/Super Battle Golf/Super Battle Golf_Data/Managed}"
CORE="${BEPINEX_CORE:-/home/claude/refs/bepinex/BepInEx/core}"
HERE="$(cd "$(dirname "$0")" && pwd)"
CSC="$(dirname "$(dirname "$(readlink -f "$(command -v dotnet)")")")/dotnet/sdk/$(dotnet --version)/Roslyn/bincore/csc.dll"
[ -f "$CSC" ] || CSC="$(find / -name csc.dll -path '*Roslyn*' 2>/dev/null | head -1)"
REFS=()
for f in "$MANAGED"/*.dll; do REFS+=("-r:$f"); done
REFS+=("-r:$CORE/BepInEx.dll" "-r:$CORE/0Harmony.dll")
DEFINES=()
if [ "${DEV:-}" = 1 ]; then DEFINES+=("-define:DEV_BUILD"); fi
mkdir -p "$HERE/bin"
dotnet "$CSC" -nologo -nostdlib -noconfig -target:library -optimize+ -deterministic -langversion:9 -nullable:disable \
  -nowarn:CS1701,CS1702 -debug:embedded -pathmap:"$HERE"=. ${DEFINES[@]+"${DEFINES[@]}"} -out:"$HERE/bin/ReplayViewer.dll" "${REFS[@]}" $(find "$HERE/src" -name '*.cs')
echo "Built $HERE/bin/ReplayViewer.dll"
