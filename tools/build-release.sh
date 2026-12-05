#!/usr/bin/env bash
# Build the release files into dist/:
#   MXKeypadForever-addon-vX.Y.Z.zip     the addon; unzip into Interface/AddOns
#   MXKeypadForever-plugin-vX.Y.Z.lplug4 the Options+ plugin package
#   checksums.txt                        SHA-256 of both
#
#   tools/build-release.sh           version from VERSION
#   tools/build-release.sh v1.2.3    stamp 1.2.3 first (what CI does with the tag)
#
# Needs: the .NET 10 SDK and LogiPluginTool (dotnet tool install --global
# LogiPluginTool), zip, and shasum or sha256sum. The GitHub release workflow
# runs this same script.
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"

tools/set-version.sh ${1:-} > /dev/null
version="$(tr -d '[:space:]' < VERSION)"
dist="$root/dist"
rm -rf "$dist"
mkdir -p "$dist"

# --- Addon: only the files git tracks (no previews, no caches, no stray art).
addon_zip="$dist/MXKeypadForever-addon-v$version.zip"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
mkdir -p "$stage/MXKeypadForever"
git ls-files -z addon/MXKeypadForever | while IFS= read -r -d '' f; do
    rel="${f#addon/MXKeypadForever/}"
    mkdir -p "$stage/MXKeypadForever/$(dirname "$rel")"
    cp "$f" "$stage/MXKeypadForever/$rel"
done
# The TOC in git may carry an older version; use the stamped one.
cp addon/MXKeypadForever/MXKeypadForever.toc "$stage/MXKeypadForever/"
cp LICENSE "$stage/MXKeypadForever/"
(cd "$stage" && zip -qrX "$addon_zip" MXKeypadForever)

# --- Plugin: a clean Release build (no link into the local Plugins folder), packed.
plugin="$root/plugin/MXKeypadForever"
rm -rf "$plugin/bin/Release"
dotnet build "$plugin/src/MXKeypadForeverPlugin.csproj" -c Release -p:SkipPluginLink=true -nologo -v quiet
plugin_pkg="$dist/MXKeypadForever-plugin-v$version.lplug4"
logiplugintool pack "$plugin/bin/Release" "$plugin_pkg"
logiplugintool verify "$plugin_pkg"

# --- Checksums.
cd "$dist"
if command -v sha256sum > /dev/null; then
    sha256sum ./*.zip ./*.lplug4 | sed 's# \./# #' > checksums.txt
else
    shasum -a 256 ./*.zip ./*.lplug4 | sed 's# \./# #' > checksums.txt
fi
cat checksums.txt
echo "Built v$version in dist/"
