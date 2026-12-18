#!/usr/bin/env bash
# Install the ytdl-sub Jellyfin plugin on the machine that runs Jellyfin.
# Run from the unpacked release tarball (plugin/ sits next to this script).
#
#   sudo bash install.sh [--journal] [--no-restart] [--system-only]
#
#   --journal     also add the jellyfin user to group systemd-journal so the
#                 "Recent runs" tab can read the ytdl-sub journal. That group can
#                 read ALL system logs; without it the tab says it cannot read
#                 them and everything else works.
#   --no-restart  do not restart Jellyfin (the plugin loads on its next restart)
#   --system-only only do the OS side (group membership, run trigger, path unit) and
#                 leave the plugin files alone: use it after installing the plugin
#                 from the Jellyfin catalog
#
# Defaults can be overridden through the environment:
#   YTDL_SUB_CONFIG_DIR   /var/lib/ytdl-sub/config   (subscriptions.yaml, cookies.txt, .run-now)
#   YTDL_SUB_GROUP        ytdl-sub                   (group that owns the config dir)
#   YTDL_SUB_SERVICE      ytdl-sub.service           (the unit "Run now" starts)
#   JELLYFIN_USER         jellyfin
#   JELLYFIN_SERVICE      jellyfin
#   JELLYFIN_PLUGIN_DIR   /var/lib/jellyfin/plugins
#
# Non-default paths must also be set in the plugin's own configuration file,
# $JELLYFIN_PLUGIN_DIR/../plugins/configurations/Jellyfin.Plugin.YtdlSub.xml
# (see the README); this script only wires up the OS side.
set -euo pipefail

JOURNAL=0
RESTART=1
SYSTEM_ONLY=0
for arg in "$@"; do
  case $arg in
    --journal) JOURNAL=1 ;;
    --no-restart) RESTART=0 ;;
    --system-only) SYSTEM_ONLY=1 ;;
    -h|--help) sed -n '2,/^set -e/p' "$0" | sed '$d; s/^# \{0,1\}//'; exit 0 ;;
    *) echo "unknown option: $arg (try --help)" >&2; exit 2 ;;
  esac
done

CONFIG_DIR=${YTDL_SUB_CONFIG_DIR:-/var/lib/ytdl-sub/config}
GROUP=${YTDL_SUB_GROUP:-ytdl-sub}
SERVICE=${YTDL_SUB_SERVICE:-ytdl-sub.service}
JF_USER=${JELLYFIN_USER:-jellyfin}
JF_SERVICE=${JELLYFIN_SERVICE:-jellyfin}
PLUGINS=${JELLYFIN_PLUGIN_DIR:-/var/lib/jellyfin/plugins}

die() { echo "error: $*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || die "run with sudo"
HERE=$(cd "$(dirname "$0")" && pwd)
if ((!SYSTEM_ONLY)); then
  [[ -f $HERE/VERSION && -d $HERE/plugin ]] || die "run this from the unpacked release (VERSION and plugin/ next to the script)"
  VERSION=$(<"$HERE/VERSION")
fi
PLUGIN_DIR="$PLUGINS/ytdl-sub Manager_${VERSION:-}"
TRIGGER=$CONFIG_DIR/.run-now

echo "==> Checking prerequisites"
id "$JF_USER" >/dev/null 2>&1 || die "user '$JF_USER' does not exist (is Jellyfin installed natively? Docker installs need the files mounted by hand, see the README)"
getent group "$GROUP" >/dev/null || die "group '$GROUP' does not exist; create it and give it the ytdl-sub config dir, or set YTDL_SUB_GROUP"
[[ -d $CONFIG_DIR ]] || die "config dir $CONFIG_DIR does not exist; set YTDL_SUB_CONFIG_DIR"
[[ -d $PLUGINS ]] || die "$PLUGINS does not exist; set JELLYFIN_PLUGIN_DIR"
systemctl cat "$SERVICE" >/dev/null 2>&1 || echo "warning: $SERVICE not found; 'Run now' will have nothing to start until it exists"
if [[ $(stat -c %g "$CONFIG_DIR") != "$(getent group "$GROUP" | cut -d: -f3)" || ! -g $CONFIG_DIR ]]; then
  echo "warning: $CONFIG_DIR is not setgid and group-owned by $GROUP; files the plugin writes may not be readable by ytdl-sub."
  echo "         fix with: chgrp $GROUP $CONFIG_DIR && chmod g+rwxs $CONFIG_DIR"
fi

echo "==> Letting $JF_USER edit the ytdl-sub config (group $GROUP)"
usermod -aG "$GROUP" "$JF_USER"

if ((JOURNAL)); then
  echo "==> Letting $JF_USER read the journal (group systemd-journal)"
  usermod -aG systemd-journal "$JF_USER"
fi

echo "==> Run trigger: $TRIGGER + ytdl-sub-run.path"
[[ -e $TRIGGER ]] || install -o root -g "$GROUP" -m 0664 /dev/null "$TRIGGER"
cat > /etc/systemd/system/ytdl-sub-run.path <<EOF
[Unit]
Description=Start ytdl-sub when a run is requested from Jellyfin

[Path]
PathModified=$TRIGGER
Unit=$SERVICE

[Install]
WantedBy=paths.target
EOF
systemctl daemon-reload
systemctl enable --now ytdl-sub-run.path

if ((SYSTEM_ONLY)); then
  echo "==> Skipping plugin files (--system-only)"
else
  echo "==> Plugin files -> $PLUGIN_DIR"
  rm -rf "$PLUGINS"/ytdl-sub_* "$PLUGINS"/"ytdl-sub Manager"_*   # old (pre-1.1.1.0) and current folder names
  install -d -o "$JF_USER" -g "$JF_USER" -m 0755 "$PLUGIN_DIR"
  install -o "$JF_USER" -g "$JF_USER" -m 0644 "$HERE"/plugin/* "$PLUGIN_DIR"/
fi

if ((RESTART)); then
  echo "==> Restarting $JF_SERVICE (picks up the plugin and the new group membership)"
  systemctl restart "$JF_SERVICE"
  sleep 5
  systemctl is-active "$JF_SERVICE"
else
  echo "==> Skipped restart; restart $JF_SERVICE before using the plugin (group changes need it too)"
fi

id "$JF_USER" | tr ',' '\n' | grep -q "$GROUP" && echo "$JF_USER is in group $GROUP"

cat <<EOF

Done. In Jellyfin: Dashboard -> Plugins should list "ytdl-sub Manager" ${VERSION:+$VERSION }(Active),
and the sidebar has a "ytdl-sub Manager" entry.
Remove it again with: sudo bash uninstall.sh
EOF
