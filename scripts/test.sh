#!/bin/bash
set -eu
cd "$(dirname "$0")/.."
mkdir -p build/tools
export PATH="$PWD/build/tools:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet run --project tests --no-restore
