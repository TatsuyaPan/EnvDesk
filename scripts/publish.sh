#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
mkdir -p build dist/v1.2.0
for rid in osx-arm64 osx-x64 win-x64 win-arm64; do
  stage=$(mktemp -d "$PWD/build/$rid.XXXXXX")
  opts=(-c Release -r "$rid" --self-contained true -p:DebugType=None -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true)
  if [[ $rid == osx-* ]]; then
    app="$stage/EnvDesk.app"
    mkdir -p "$app/Contents/Resources"
    cp scripts/Info.plist "$app/Contents/Info.plist"
    cp src/EnvDesk.icns "$app/Contents/Resources/"
    dotnet publish src "${opts[@]}" -o "$app/Contents/MacOS"
    codesign --force --deep --sign - "$app"
    codesign --verify --deep --strict "$app"
    file "$app/Contents/MacOS/EnvDesk"
  else
    dotnet publish src "${opts[@]}" -p:IncludeNativeLibrariesForSelfExtract=true -o "$stage"
    file "$stage/EnvDesk.exe"
  fi
  cp README.md "$stage/README.md"
  cp LICENSE "$stage/LICENSE"
  mkdir -p "$stage/docs"
  cp docs/{light,dark}.png "$stage/docs/"
  ditto -c -k --norsrc "$stage" "dist/v1.2.0/EnvDesk-1.2.0-$rid.zip"
  unzip -tq "dist/v1.2.0/EnvDesk-1.2.0-$rid.zip"
  echo "$stage" > "build/$rid.path"
done
python3 scripts/verify.py
cd dist/v1.2.0
shasum -a 256 EnvDesk-*.zip > SHA256SUMS.txt
