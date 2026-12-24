#!/bin/sh
# Builds the program for players: one folder each for Windows and Linux that needs nothing else installed.
#   ./package.sh [FOLDER]
# No file of the original game goes into it.
set -e
export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
to=${1:-local/packages}
cd "$(dirname "$0")"
for system in win-x64 linux-x64; do
  dotnet publish src/OpenIC2.App -c Release -r $system --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:DebugType=none -o "$to/OpenIC2-$system" --nologo -v q
  rm -f "$to/OpenIC2-$system/"*.pdb
  cp README.md "$to/OpenIC2-$system/"
done
if find "$to" -iname '*.dat' -o -iname '*.hlp' -o -iname '*.sav' -o -iname '*.wav' -o -iname 'Imperial*' | grep .; then
  echo "a file of the original is in the package" >&2
  exit 1
fi
