#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
swiftc scripts/window.swift -o build/window-check
for rid in osx-arm64 osx-x64; do
  folder=$(mktemp -d "$PWD/build/verify-$rid.XXXXXX")
  ditto -xk "dist/v1.3.1/EnvDesk-1.3.1-$rid.zip" "$folder"
  app="$folder/EnvDesk.app"
  codesign --verify --deep --strict --verbose=2 "$app"
  python3 scripts/mcp-smoke.py "$app/Contents/MacOS/EnvDesk"
  mkdir "$folder/home"
  printf "export EDITOR='nano'\n" > "$folder/home/.zshrc"
  log="$folder/startup.log"
  env -i PATH=/usr/bin:/bin HOME="$folder/home" ZDOTDIR="$folder/home" SHELL=/bin/zsh LANG=en_US.UTF-8 TMPDIR="$TMPDIR" /usr/bin/sandbox-exec -p '(version 1)(allow default)(deny network*)' "$app/Contents/MacOS/EnvDesk" zsh >"$log" 2>&1 &
  pid=$!
  for second in {1..25}; do
    sleep 1
    kill -0 "$pid" || break
    build/window-check "$pid" && break
  done
  if ! kill -0 "$pid"; then cat "$log"; exit 1; fi
  ps -o pid,stat,comm -p "$pid"
  build/window-check "$pid" || { cat "$log"; kill "$pid"; exit 1; }
  printf 'Network sockets for %s\n' "$rid"
  if /usr/sbin/lsof -a -p "$pid" -i; then kill "$pid"; exit 1; fi
  kill "$pid"
  wait "$pid" 2>/dev/null || true
  cat "$log"
  grep -Fx "export EDITOR='nano'" "$folder/home/.zshrc"
done
