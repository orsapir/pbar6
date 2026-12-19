#!/bin/sh
repository="$(cd "$(dirname "$0")" && pwd)"
copy="$(mktemp -d)"
trap 'rm -rf "$copy"' EXIT
if ! dotnet build "$repository/src/Pbar6.Tool" --nologo --verbosity quiet > "$copy/build.log" 2>&1; then
  cat "$copy/build.log"
  exit 1
fi
cp -r "$repository/src/Pbar6.Tool/bin/Debug/net10.0/." "$copy"
dotnet "$copy/Pbar6.Tool.dll" "$@"
