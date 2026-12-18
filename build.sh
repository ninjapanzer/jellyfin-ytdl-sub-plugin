#!/usr/bin/env bash
# Build the plugin and package dist/ytdl-sub-plugin-<version>.tar.gz
# (plugin/ + install.sh + VERSION, the layout install.sh expects).
# Needs the .NET 9 SDK: run via `nix shell nixpkgs#dotnet-sdk_9 -c ./build.sh`.
set -euo pipefail
cd "$(dirname "$0")"
VERSION=$(cat VERSION)
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT

dotnet test tests/Jellyfin.Plugin.YtdlSub.Tests
dotnet build src/Jellyfin.Plugin.YtdlSub -c Release -o build/out

mkdir -p "$stage/plugin" dist
cp build/out/Jellyfin.Plugin.YtdlSub.dll build/out/YamlDotNet.dll meta.json "$stage/plugin/"
cp install.sh VERSION "$stage/"
tar czf "dist/ytdl-sub-plugin-$VERSION.tar.gz" -C "$stage" .
echo "built dist/ytdl-sub-plugin-$VERSION.tar.gz"
