#!/bin/sh
repository="$(cd "$(dirname "$0")" && pwd)"
copy="$(mktemp -d)"
trap 'rm -rf "$copy"' EXIT
if ! dotnet build "$repository/src/Pbar6.Tool" --nologo --verbosity quiet > "$copy/build.log" 2>&1; then
  sed -E 's/^.*(\.(csproj|slnx) |NuGet\.targets\([0-9]+,[0-9]+\)): //; s/ \[[^][]*proj\]$//' "$copy/build.log" | awk 'NF && !seen[$0]++' | head -n 40
  exit 1
fi
cp -r "$repository/src/Pbar6.Tool/bin/Debug/." "$copy"
dotnet "$copy/Pbar6.Tool.dll" "$@"
