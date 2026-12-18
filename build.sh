#!/usr/bin/env bash
# Build, test and package the plugin for one or both Jellyfin lines.
#
#   ./build.sh [12|10.11|all]      (default: all)
#
# Line 12   -> net10.0, Jellyfin 12.x packages, version 2.x, targetAbi 12.0.0.0
# Line 10.11 -> net9.0,  Jellyfin 10.11 packages, version 1.x, targetAbi 10.11.0.0
# (values live in Directory.Build.props)
#
# Output in dist/: ytdl-sub-manager-<version>.tar.gz (install.sh layout),
# ytdl-sub-manager_<version>.zip (catalog), SHA256SUMS. manifest.json is merged in
# place: a version already listed keeps its released checksum, so never upload a
# rebuilt zip for a version that has a release.
# Needs the .NET 10 and 9 SDKs; with nix they are fetched automatically.
set -euo pipefail
cd "$(dirname "$0")"

if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.' || ! dotnet --list-sdks | grep -q '^9\.'; then
  command -v nix >/dev/null || { echo "need .NET SDKs 9 and 10 (or nix)" >&2; exit 1; }
  exec nix shell --impure --expr 'with import (builtins.getFlake "nixpkgs") {}; dotnetCorePackages.combinePackages [ dotnet-sdk_10 dotnet-sdk_9 ]' -c "$0" "$@"
fi

case ${1:-all} in all) lines=(10.11 12) ;; 12|10.11) lines=("$1") ;; *) echo "usage: $0 [12|10.11|all]" >&2; exit 2 ;; esac
rm -rf dist; mkdir -p dist

for line in "${lines[@]}"; do
  echo "=== Jellyfin $line"
  props=$(dotnet msbuild src/Jellyfin.Plugin.YtdlSub -nologo -getProperty:PluginVersion -getProperty:TargetAbi -p:JellyfinLine="$line")
  VERSION=$(python3 -I -c "import json,sys; print(json.loads(sys.argv[1])['Properties']['PluginVersion'])" "$props")
  ABI=$(python3 -I -c "import json,sys; print(json.loads(sys.argv[1])['Properties']['TargetAbi'])" "$props")

  dotnet test tests/Jellyfin.Plugin.YtdlSub.Tests -p:JellyfinLine="$line" 2>&1 | grep -E "Passed!|Failed|error" || true
  dotnet build src/Jellyfin.Plugin.YtdlSub -c Release -p:JellyfinLine="$line" -o "build/out-$line" 2>&1 | grep -E " error |Build succeeded" | sort -u
  [[ -f build/out-$line/Jellyfin.Plugin.YtdlSub.dll ]] || { echo "build failed for $line" >&2; exit 1; }

  stage=$(mktemp -d); trap 'rm -rf "$stage"' EXIT
  mkdir -p "$stage/plugin"
  cp "build/out-$line/Jellyfin.Plugin.YtdlSub.dll" "build/out-$line/YamlDotNet.dll" "$stage/plugin/"
  python3 -I - "$line" "$VERSION" "$ABI" "$stage/plugin/meta.json" <<'PY'
import datetime, json, sys
line, version, abi, out = sys.argv[1:5]
meta = json.load(open("meta.template.json"))
meta.update(version=version, targetAbi=abi, changelog=json.load(open("changelog.json"))[line],
            timestamp=datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"))
json.dump(meta, open(out, "w"), indent=2); open(out, "a").write("\n")
PY
  echo "$VERSION" > "$stage/VERSION"
  cp install.sh uninstall.sh README.md LICENSE "$stage/"
  tar czf "dist/ytdl-sub-manager-$VERSION.tar.gz" -C "$stage" .

  # Catalog zip (fixed timestamps so the bytes are reproducible) + manifest.json merge
  python3 -I - "$line" "$VERSION" "$ABI" "$stage" <<'PY'
import datetime, hashlib, json, os, sys, zipfile
line, version, abi, stage = sys.argv[1:5]
zip_path = f"dist/ytdl-sub-manager_{version}.zip"
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
    for name in ("Jellyfin.Plugin.YtdlSub.dll", "YamlDotNet.dll", "meta.json"):
        info = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0)); info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, open(f"{stage}/plugin/{name}", "rb").read())
md5 = hashlib.md5(open(zip_path, "rb").read()).hexdigest()
tmpl = json.load(open("meta.template.json"))
repo = "ninjapanzer/jellyfin-ytdl-sub-plugin"
manifest = json.load(open("manifest.json")) if os.path.exists("manifest.json") else []
entry = next((p for p in manifest if p["guid"] == tmpl["guid"]), None)
if entry is None:
    entry = {k: tmpl[k] for k in ("guid", "name", "description", "overview", "owner", "category")}
    entry["imageUrl"] = f"https://raw.githubusercontent.com/{repo}/main/docs/screenshots/dashboard.png"
    entry["versions"] = []; manifest.append(entry)
if any(v["version"] == version for v in entry["versions"]):
    print(f"{version}: already in manifest.json, keeping its released checksum (do NOT upload this rebuilt zip)")
else:
    entry["versions"].append({
        "version": version, "changelog": json.load(open("changelog.json"))[line], "targetAbi": abi,
        "sourceUrl": f"https://github.com/{repo}/releases/download/v{version}/ytdl-sub-manager_{version}.zip",
        "checksum": md5, "timestamp": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")})
    print(f"{version}: added to manifest.json (md5 {md5})")
entry["versions"].sort(key=lambda v: tuple(int(x) for x in v["version"].split(".")), reverse=True)
json.dump(manifest, open("manifest.json", "w"), indent=2); open("manifest.json", "a").write("\n")
PY
  rm -rf "$stage"; trap - EXIT
done
(cd dist && sha256sum ytdl-sub-manager-*.tar.gz ytdl-sub-manager_*.zip > SHA256SUMS)
echo; ls dist
