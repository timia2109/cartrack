#!/usr/bin/env bash
set -euo pipefail

packages=${1:?Specify the NuGet global packages directory}
destination=${2:?Specify a notice output directory}
mkdir -p "$destination"

find "$packages" -type f \( -iname 'licen[cs]e*' -o -iname 'notice*' -o -iname 'third-party-notices*' -o -iname 'copying*' -o -name '*.nuspec' \) -print0 |
    while IFS= read -r -d '' file; do
        relative=${file#"$packages"/}
        mkdir -p "$destination/$(dirname "$relative")"
        cp "$file" "$destination/$relative"
    done
