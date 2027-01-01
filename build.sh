#!/usr/bin/env bash
# Dev build on Linux/macOS with the .NET SDK's C# compiler (the same compiler build.ps1 uses on Windows).
#   ./build.sh
# MANAGED and BEPINEX_CORE point at the game's Managed folder and BepInEx's core folder.
# DEV_LABEL=<name> makes a test build: its log and its reports begin with that name. DEV=1 makes one that always writes reports
# (DEV_BUILD), called "dev" when it has no other name. package.ps1 takes neither.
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
if [ "${DEV:-}" = 1 ]; then DEFINES+=("-define:DEV_BUILD"); DEV_LABEL="${DEV_LABEL:-dev}"; fi
mkdir -p "$HERE/bin" "$HERE/obj"
LABEL=()
if [ -n "${DEV_LABEL:-}" ]; then
  [[ "$DEV_LABEL" =~ ^[A-Za-z0-9._-]+$ ]] || { echo "DEV_LABEL can only have letters, digits, dots, dashes and underscores." >&2; exit 1; }
  LABEL=("$HERE/obj/TestBuildLabel.cs")
  trap 'rm -f "${LABEL[0]}"' EXIT
  echo "[assembly: System.Reflection.AssemblyMetadata(ReplayViewer.TestBuild.Key, \"$DEV_LABEL\")]" > "${LABEL[0]}"
fi
dotnet "$CSC" -nologo -nostdlib -noconfig -target:library -optimize+ -unsafe -deterministic -langversion:9 -nullable:disable \
  -nowarn:CS1701,CS1702 -debug:embedded -pathmap:"$HERE"=. ${DEFINES[@]+"${DEFINES[@]}"} -out:"$HERE/bin/ReplayViewer.dll" "${REFS[@]}" $(find "$HERE/src" -name '*.cs') ${LABEL[@]+"${LABEL[@]}"}
echo "Built $HERE/bin/ReplayViewer.dll${DEV_LABEL:+, test build $DEV_LABEL}"
