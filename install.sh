#!/usr/bin/env bash
# Install the ytdl-sub Jellyfin plugin on the media server.
# Expects to be run from an unpacked release tarball (plugin/ next to this script).
#
#   sudo bash install.sh [--journal]
#
#   --journal  also add jellyfin to group systemd-journal so the "Recent runs"
#              tab can read the ytdl-sub journal (grants read access to ALL
#              system logs; skip it and that tab just says it cannot read them)
set -euo pipefail

JOURNAL=0
[[ ${1:-} == --journal ]] && JOURNAL=1

[[ $EUID -eq 0 ]] || { echo "Run with sudo." >&2; exit 1; }

HERE=$(cd "$(dirname "$0")" && pwd)
VERSION=$(cat "$HERE/VERSION")
PLUGIN_DIR=/var/lib/jellyfin/plugins/ytdl-sub_$VERSION
CONFIG_DIR=/var/lib/ytdl-sub/config
TRIGGER=$CONFIG_DIR/.run-now

echo "==> Jellyfin may edit subscriptions (group ytdl-sub)"
usermod -aG ytdl-sub jellyfin

if ((JOURNAL)); then
  echo "==> Jellyfin may read the journal (group systemd-journal)"
  usermod -aG systemd-journal jellyfin
fi

echo "==> Trigger file and path unit"
[[ -e $TRIGGER ]] || install -o ytdl-sub -g ytdl-sub -m 0664 /dev/null "$TRIGGER"
cat > /etc/systemd/system/ytdl-sub-run.path <<EOF
[Unit]
Description=Start ytdl-sub when a run is requested from Jellyfin

[Path]
PathModified=$TRIGGER
Unit=ytdl-sub.service

[Install]
WantedBy=paths.target
EOF
systemctl daemon-reload
systemctl enable --now ytdl-sub-run.path

echo "==> Plugin files -> $PLUGIN_DIR"
rm -rf /var/lib/jellyfin/plugins/ytdl-sub_*
install -d -o jellyfin -g jellyfin -m 0755 "$PLUGIN_DIR"
install -o jellyfin -g jellyfin -m 0644 "$HERE"/plugin/* "$PLUGIN_DIR"/

echo "==> Restarting Jellyfin (picks up the plugin and the new group)"
systemctl restart jellyfin
sleep 5
systemctl is-active jellyfin
id jellyfin | tr ',' '\n' | grep -q ytdl-sub && echo "jellyfin is in group ytdl-sub"

cat <<EOF

Done. In Jellyfin: Dashboard -> Plugins should list "ytdl-sub" (Active),
and the sidebar has a "ytdl-sub" entry.
EOF
