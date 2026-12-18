#!/usr/bin/env bash
# Remove the ytdl-sub Jellyfin plugin. Your subscriptions, cookies and
# downloaded media are not touched.
#
#   sudo bash uninstall.sh [--purge] [--no-restart]
#
#   --purge       also remove the ytdl-sub-run.path unit and the plugin's saved
#                 settings (Jellyfin.Plugin.YtdlSub.xml); group memberships stay
#   --no-restart  do not restart Jellyfin
set -euo pipefail

PURGE=0
RESTART=1
for arg in "$@"; do
  case $arg in
    --purge) PURGE=1 ;;
    --no-restart) RESTART=0 ;;
    *) echo "unknown option: $arg" >&2; exit 2 ;;
  esac
done

PLUGINS=${JELLYFIN_PLUGIN_DIR:-/var/lib/jellyfin/plugins}
JF_SERVICE=${JELLYFIN_SERVICE:-jellyfin}

[[ $EUID -eq 0 ]] || { echo "error: run with sudo" >&2; exit 1; }

echo "==> Removing the plugin folder(s) under $PLUGINS"
rm -rf "$PLUGINS"/ytdl-sub_* "$PLUGINS"/"ytdl-sub Manager"_*

if ((PURGE)); then
  echo "==> Purging settings and the run-trigger unit"
  rm -f "$PLUGINS"/configurations/Jellyfin.Plugin.YtdlSub.xml
  systemctl disable --now ytdl-sub-run.path 2>/dev/null || true
  rm -f /etc/systemd/system/ytdl-sub-run.path
  systemctl daemon-reload
fi

if ((RESTART)); then
  systemctl restart "$JF_SERVICE"
  echo "==> Restarted $JF_SERVICE"
fi
echo "Done."
