#!/usr/bin/env bash
# Throwaway Jellyfin 12 server with the 2.x plugin loaded from dist/, plus a fake
# ytdl-sub config dir with fictional data. Nothing here touches a real server.
#
#   test/jellyfin12/run.sh [up|down|logs|reset]     (default: up)
#
# Starts on http://localhost:8097 (localhost only), finishes the setup wizard for you
# (login tester / tester-pw), and loads the plugin: find "ytdl-sub Manager" in the
# sidebar / Dashboard > Plugins. The container has no systemd or journalctl, so the
# Status and Recent runs panels show their "could not query" messages there.
set -euo pipefail
cd "$(dirname "$0")/../.."
IMAGE=${JELLYFIN_IMAGE:-jellyfin/jellyfin:12.4}
NAME=ytdl-sub-manager-jf12
PORT=${PORT:-8097}
DATA=$PWD/build/jf12
# The container runs as root, so its files are root-owned: delete through docker, not from the host.
wipe() { [[ -d $DATA ]] && docker run --rm --entrypoint sh -v "$DATA:/d" "$IMAGE" -c 'rm -rf /d/config /d/ytdl-config /d/media' || true; }
VERSION=$(ls dist/ytdl-sub-manager_2.*.zip | sed -E 's/.*_([0-9.]+)\.zip/\1/' | sort -V | tail -1)

case ${1:-up} in
  down)  docker rm -f "$NAME" >/dev/null 2>&1 && echo "stopped $NAME" || echo "not running"; exit 0 ;;
  logs)  exec docker logs -f "$NAME" ;;
  reset) docker rm -f "$NAME" >/dev/null 2>&1 || true; wipe; rm -rf "$DATA" 2>/dev/null || true; echo "removed $DATA"; exit 0 ;;
esac

[[ -n $VERSION ]] || { echo "no dist/ytdl-sub-manager_2.*.zip; run ./build.sh 12 first" >&2; exit 1; }
docker rm -f "$NAME" >/dev/null 2>&1 || true
wipe   # fresh state every time: new wizard, plugin re-extracted from dist/
mkdir -p "$DATA/config/plugins/ytdl-sub Manager_$VERSION" "$DATA/ytdl-config" "$DATA/media"
python3 -I -c "import zipfile,sys; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])" \
  "dist/ytdl-sub-manager_$VERSION.zip" "$DATA/config/plugins/ytdl-sub Manager_$VERSION"

# Fake ytdl-sub config (fictional channels, fake cookie values)
cat > "$DATA/ytdl-config/subscriptions.yaml" <<'Y'
__preset__:
  overrides:
    tv_show_directory: /media
    only_recent_date_range: 2months
    only_recent_max_files: 5
Jellyfin TV Show by Date | Only Recent:
  = Science:
    "Garage Science": "https://www.youtube.com/@garagescience"
  = DIY:
    "Quiet Woodworks": "https://www.youtube.com/@quietwoodworks"
Jellyfin TV Show by Date:
  "Slow Mountain Walks": "https://www.youtube.com/@slowmountainwalks"
Y
printf '# Netscape HTTP Cookie File\n.youtube.com\tTRUE\t/\tTRUE\t2000000000\tSAPISID\tfake\n#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t2000000000\t__Secure-3PSID\tfake\n' > "$DATA/ytdl-config/cookies.txt"
: > "$DATA/ytdl-config/.run-now"
mkdir -p "$DATA/media/Garage Science" "$DATA/media/Quiet Woodworks"
chmod -R a+rwX "$DATA"

docker rm -f "$NAME" >/dev/null 2>&1 || true
docker run -d --name "$NAME" -p "127.0.0.1:$PORT:8096" \
  -v "$DATA/config:/config" \
  -v "$DATA/ytdl-config:/var/lib/ytdl-sub/config" \
  -v "$DATA/media:/mnt/Backup/internet" \
  "$IMAGE" >/dev/null
J=http://localhost:$PORT; H='Content-Type: application/json'
# The HTTP port answers before startup finishes; wizard calls made too early are discarded.
for _ in $(seq 1 60); do docker logs "$NAME" 2>&1 | grep -q "Core startup complete" && break; sleep 2; done
# Finish the setup wizard (the first user must be created via GET /Startup/FirstUser first)
curl -s -o /dev/null -X POST "$J/Startup/Configuration" -H "$H" -d '{"UICulture":"en-US","MetadataCountryCode":"US","PreferredMetadataLanguage":"en"}'
curl -s -o /dev/null "$J/Startup/FirstUser"
curl -s -o /dev/null -X POST "$J/Startup/User" -H "$H" -d '{"Name":"tester","Password":"tester-pw"}'
curl -s -o /dev/null -X POST "$J/Startup/RemoteAccess" -H "$H" -d '{"EnableRemoteAccess":false,"EnableAutomaticPortMapping":false}'
curl -s -o /dev/null -X POST "$J/Startup/Complete"
AUTH='MediaBrowser Client="t", Device="t", DeviceId="t", Version="1"'
[[ $(curl -s -o /dev/null -w '%{http_code}' -X POST "$J/Users/AuthenticateByName" -H "$H" -H "Authorization: $AUTH" -d '{"Username":"tester","Pw":"tester-pw"}') == 200 ]] \
  || { echo "wizard did not complete; open $J and finish it by hand" >&2; exit 1; }
echo "Jellyfin ($IMAGE) with plugin $VERSION ready: $J   (localhost only; login tester / tester-pw)"
echo "logs: $0 logs    stop: $0 down    wipe: $0 reset"
