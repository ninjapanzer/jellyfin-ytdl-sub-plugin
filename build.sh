#!/usr/bin/env bash
# Build the plugin and package dist/ytdl-sub-manager-<version>.tar.gz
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
cp install.sh uninstall.sh VERSION README.md LICENSE "$stage/"
tar czf "dist/ytdl-sub-manager-$VERSION.tar.gz" -C "$stage" .

# Zip + manifest.json for Jellyfin's plugin catalog (Dashboard > Plugins > Repositories).
# The manifest's checksum is the MD5 of this exact zip, so upload this file, not a rebuild.
python3 -I - "$VERSION" <<'PY'
import hashlib, json, sys, zipfile, datetime
v = sys.argv[1]
meta = json.load(open("meta.json"))
zip_path = f"dist/ytdl-sub-manager_{v}.zip"
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
    for name in ("Jellyfin.Plugin.YtdlSub.dll", "YamlDotNet.dll"):
        info = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))  # fixed timestamp: reproducible bytes
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, open(f"build/out/{name}", "rb").read())
    info = zipfile.ZipInfo("meta.json", (2026, 1, 1, 0, 0, 0))
    z.writestr(info, open("meta.json", "rb").read())
md5 = hashlib.md5(open(zip_path, "rb").read()).hexdigest()
repo = "ninjapanzer/jellyfin-ytdl-sub-plugin"
manifest = [{
    "guid": meta["guid"], "name": meta["name"], "description": meta["description"],
    "overview": meta["overview"], "owner": meta["owner"], "category": meta["category"],
    "imageUrl": f"https://raw.githubusercontent.com/{repo}/main/docs/screenshots/dashboard.png",
    "versions": [{
        "version": v, "changelog": meta["changelog"], "targetAbi": meta["targetAbi"],
        "sourceUrl": f"https://github.com/{repo}/releases/download/v{v}/ytdl-sub-manager_{v}.zip",
        "checksum": md5,
        "timestamp": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    }],
}]
json.dump(manifest, open("manifest.json", "w"), indent=2); open("manifest.json", "a").write("\n")
print(f"built {zip_path} md5={md5} + manifest.json")
PY
(cd dist && sha256sum "ytdl-sub-manager-$VERSION.tar.gz" "ytdl-sub-manager_$VERSION.zip" > SHA256SUMS)
echo "built dist/ytdl-sub-manager-$VERSION.tar.gz and dist/ytdl-sub-manager_$VERSION.zip"
