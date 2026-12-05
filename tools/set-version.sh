#!/usr/bin/env bash
# Stamp a version into every file that carries one.
#
#   tools/set-version.sh            use the version in VERSION
#   tools/set-version.sh 1.2.3      write 1.2.3 to VERSION, then stamp it
#   tools/set-version.sh v1.2.3     same (a tag name works too)
#
# Files: VERSION, the addon TOC (## Version:), the plugin's
# LoupedeckPackage.yaml (version:) and its csproj (<Version>, the assembly
# version the plugin logs on load). Works on macOS and Linux (uses perl, not sed -i).
set -euo pipefail
cd "$(dirname "$0")/.."

version="${1:-$(tr -d '[:space:]' < VERSION)}"
version="${version#v}"
if ! [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo "version must look like 1.2.3, got '$version'" >&2
    exit 1
fi

echo "$version" > VERSION
perl -pi -e "s/^## Version: .*/## Version: $version/" addon/MXKeypadForever/MXKeypadForever.toc
perl -pi -e "s/^version: .*/version: $version/" plugin/MXKeypadForever/src/package/metadata/LoupedeckPackage.yaml
perl -pi -e "s#<Version>[^<]*</Version>#<Version>$version</Version>#" plugin/MXKeypadForever/src/MXKeypadForeverPlugin.csproj

grep -H "## Version:" addon/MXKeypadForever/MXKeypadForever.toc
grep -H "^version:" plugin/MXKeypadForever/src/package/metadata/LoupedeckPackage.yaml
grep -H "<Version>" plugin/MXKeypadForever/src/MXKeypadForeverPlugin.csproj
