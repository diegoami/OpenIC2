#!/bin/sh
# Builds the program for players: one folder each for Windows and Linux that needs nothing else installed.
#   ./package.sh [FOLDER]
# No file of the original game goes into it.
set -e
export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
to=${1:-local/packages}
cd "$(dirname "$0")"
packages=${NUGET_PACKAGES:-$HOME/.nuget/packages}
for system in win-x64 linux-x64; do
  dotnet publish src/OpenIC2.App -c Release -r $system --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:DebugType=none -o "$to/OpenIC2-$system" --nologo -v q
  rm -f "$to/OpenIC2-$system/"*.pdb
  cp docs/playing.md "$to/OpenIC2-$system/README.md"
  cp LICENSE "$to/OpenIC2-$system/"
  if [ $system = linux-x64 ]; then cp src/OpenIC2.App/Icon/OpenIC2.png "$to/OpenIC2-$system/"; fi
  # The licences of everything else inside, as their authors deliver them.
  l="$to/OpenIC2-$system/licences"
  mkdir -p "$l"
  cp licences/* "$l/"
  for library in SkiaSharp HarfBuzzSharp; do
    from=$(ls -d "$packages/$(echo $library | tr A-Z a-z).nativeassets.win32"/*/ | tail -1)
    cp "$from/LICENSE.txt" "$l/$library-LICENSE.txt"
    cp "$from/THIRD-PARTY-NOTICES.txt" "$l/$library-NOTICES.txt"
  done
  from=$(ls -d "$packages/microsoft.netcore.app.runtime.$system"/*/ | tail -1)
  cp "$from/LICENSE.TXT" "$l/dotnet-LICENSE.txt"
  cp "$from/THIRD-PARTY-NOTICES.TXT" "$l/dotnet-NOTICES.txt"
  if [ $system = win-x64 ]; then cp "$(ls -d "$packages/avalonia.angle.windows.natives"/*/ | tail -1)LICENSE" "$l/ANGLE-LICENSE.txt"; fi
done
if find "$to" -iname '*.dat' -o -iname '*.hlp' -o -iname '*.sav' -o -iname '*.wav' -o -iname 'Imperial*' | grep .; then
  echo "a file of the original is in the package" >&2
  exit 1
fi
