# ytdl-sub Manager for Jellyfin

Manage your [ytdl-sub](https://github.com/jmbannon/ytdl-sub) YouTube subscriptions from the Jellyfin dashboard. No SSH, no YAML editing, no cron fiddling.

> **This is a front end for an existing ytdl-sub install, not a downloader.** It edits ytdl-sub's `subscriptions.yaml`, starts its systemd service, and manages its cookies. If you want a self-contained downloader that bundles yt-dlp, look at plugins like [Jellyfin.Plugin.YtDlpDownloader](https://github.com/Lego711/Jellyfin.Plugin.YtDlpDownloader) instead; if you run ytdl-sub already, this puts a UI on it.

![The ytdl-sub dashboard page: status, cookie health and upload, subscriptions table](docs/screenshots/dashboard.png)

*(Screenshots use fictional channels.)*

## Features

- **Subscriptions table**: add, edit and remove channels with their show title, genre and preset. A raw YAML tab is there for anything the table can't express.
- **Run now**: starts ytdl-sub immediately, and shows whether it's running, when it last ran, and when the timer fires next.
- **Cookie health and upload**: see at a glance whether your YouTube login cookies are present and how old they are, and replace them by uploading a browser `cookies.txt` export. Only youtube.com cookies are kept, uploads missing the login cookies are refused with a clear message, and a run starts right after.
- **Setup check**: if the one-time server setup is missing (the usual catalog-install gap), a banner explains what is wrong and shows the exact command to fix it.
- **Recent runs**: per-run counts of downloaded videos, YouTube bot checks, rate-limits and age-gated videos, so you can tell "quiet day" from "YouTube is blocking me".
- **Downloaded**: videos and disk usage per show folder.

![The Recent runs tab](docs/screenshots/recent-runs.png)

## Requirements

- Jellyfin **12.x** (plugin version 2.x) or **10.11.x** (plugin version 1.x), installed natively on Linux with systemd. For Docker, see [Docker](#docker). The Jellyfin catalog picks the right version for your server automatically.

> **Jellyfin 12 status:** the 2.x build was tested on a real Jellyfin 12.4 server (in a container, `test/jellyfin12/run.sh`): it loads and shows Active, admin-only endpoints return 401/403 for anonymous/non-admin users, and cookie upload (with filtering and the missing-cookie refusal) and the subscription save/`.bak` round trip work. The container has no systemd, so the status panel and Recent runs were only checked for their graceful "could not query" messages there; that code is identical to the 1.x build, where it runs on a real systemd host.
- ytdl-sub set up as a systemd service (`ytdl-sub.service`, typically a oneshot run by a timer), with a config directory containing `subscriptions.yaml`.
- An admin Jellyfin account (the plugin's API requires elevation).

The plugin expects these defaults:

| What | Default |
|---|---|
| Config directory | `/var/lib/ytdl-sub/config` |
| Subscriptions | `<config>/subscriptions.yaml` |
| Cookies | `<config>/cookies.txt` (referenced from `__preset__` → `ytdl_options.cookiefile` in your subscriptions) |
| Run trigger | `<config>/.run-now`, watched by a systemd `.path` unit |
| Service | `ytdl-sub.service` |
| Media | `/mnt/Backup/internet` |
| Group that owns the config | `ytdl-sub` (setgid directory, group-writable) |

Everything but the group can be changed, see [Configuration](#configuration).

## Install

The plugin runs inside Jellyfin as the `jellyfin` user, so the install also does a little OS setup: it adds `jellyfin` to the ytdl-sub group, creates the run-trigger file, and installs a systemd path unit that starts ytdl-sub when the trigger changes.

### From a release (recommended)

Download `ytdl-sub-manager-<version>.tar.gz` and `SHA256SUMS` from the release matching your Jellyfin ([2.x for Jellyfin 12](../../releases), 1.x for 10.11), then:

```sh
sha256sum -c --ignore-missing SHA256SUMS
mkdir ytdl-sub-manager && tar xzf ytdl-sub-manager-*.tar.gz -C ytdl-sub-manager
sudo bash ytdl-sub-manager/install.sh
```

This restarts Jellyfin. Afterwards, **Dashboard → Plugins** lists "ytdl-sub Manager" and the sidebar has a "ytdl-sub Manager" entry.

Options:

| Flag | Effect |
|---|---|
| `--journal` | Also add `jellyfin` to group `systemd-journal` so the **Recent runs** tab can read the ytdl-sub journal. That group can read *all* system logs, so it's opt-in; without it the tab says it can't read the journal and everything else works. |
| `--no-restart` | Don't restart Jellyfin (the plugin loads on its next restart; the group change needs one too). |
| `--system-only` | Only do the OS setup, don't touch plugin files. Use after installing from the catalog. |

Different paths or group? Set them in the environment, e.g. `sudo YTDL_SUB_CONFIG_DIR=/srv/ytdl/config YTDL_SUB_GROUP=media bash install.sh`. `install.sh --help` lists every variable.

### From the Jellyfin plugin catalog

1. **Dashboard → Plugins → Repositories → +** and add
   `https://raw.githubusercontent.com/ninjapanzer/jellyfin-ytdl-sub-plugin/main/manifest.json`
2. Open the **Catalog**, install **ytdl-sub Manager**, and restart Jellyfin.
3. Do the OS setup once (the catalog only installs the DLLs). The plugin page shows a warning with the exact commands if it is missing; in short:
   download `install.sh` from this repo and run `sudo bash install.sh --system-only`.

![Setup warning banner](docs/screenshots/setup-warning.png)

### Uninstall

```sh
sudo bash uninstall.sh           # removes the plugin; keeps subscriptions, cookies, media
sudo bash uninstall.sh --purge   # also removes the path unit and the plugin's saved settings
```

## Using it

**Cookies.** YouTube increasingly wants a signed-in session. Export `cookies.txt` with a browser extension from a **private window** signed in to YouTube, **close the window**, then pick the file in the "YouTube cookies" section and press *Upload cookies and run*. Exporting from a window you keep using gets the session rotated and the export dies within minutes. The upload is filtered to youtube.com, written atomically over `cookies.txt` (mode 660, group `ytdl-sub`), and never logged; the raw export isn't kept anywhere.

Tip: dead cookies mostly break age-restricted videos. The *Recent runs* columns for bot checks and rate-limits are the real outage signal.

**Subscriptions.** Saving from the table regenerates `subscriptions.yaml` (comments are not kept; a `.bak` copy of the previous file is written next to it). Use the Raw YAML tab to keep comments or for advanced presets. The `__preset__` block, including your `cookiefile` setting, is preserved.

**Run now / saving.** Saving subscriptions does not start a run by itself; ytdl-sub picks changes up on its next scheduled run. *Run now* and *Upload cookies and run* write the trigger file, which starts the service immediately.

## Configuration

The plugin keeps its settings in Jellyfin's plugin configuration file, `/var/lib/jellyfin/plugins/configurations/Jellyfin.Plugin.YtdlSub.xml`. It doesn't exist until you create it; defaults apply otherwise. To override, create it (as the `jellyfin` user) with any of:

```xml
<?xml version="1.0" encoding="utf-8"?>
<PluginConfiguration xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <SubscriptionsPath>/var/lib/ytdl-sub/config/subscriptions.yaml</SubscriptionsPath>
  <CookiesPath>/var/lib/ytdl-sub/config/cookies.txt</CookiesPath>
  <TriggerPath>/var/lib/ytdl-sub/config/.run-now</TriggerPath>
  <MediaPath>/mnt/Backup/internet</MediaPath>
  <ServiceName>ytdl-sub.service</ServiceName>
</PluginConfiguration>
```

Restart Jellyfin after changing it. The systemd path unit installed by `install.sh` must watch the same `TriggerPath`; set `YTDL_SUB_CONFIG_DIR` when installing so they agree.

## Docker

The plugin shells out to `systemctl` and `journalctl` and writes into the host's ytdl-sub config, so it fits a native install best. In a container you can still mount the plugin into `/config/plugins/ytdl-sub_<version>/`, but "Run now" status and "Recent runs" need those host tools and will show an error. Subscriptions editing and cookie upload work as long as the config directory is mounted writable.

## Troubleshooting

| Symptom | Fix |
|---|---|
| The page shows a "Setup incomplete" banner, or saving/uploading says permission denied | `jellyfin` must be in the config directory's group, and the directory must be group-writable and setgid (`chmod g+rwxs`). Restart Jellyfin after `usermod`. |
| "Recent runs" says it cannot read the journal | Re-run `install.sh --journal`, or add `jellyfin` to `systemd-journal` and restart Jellyfin. |
| "Run now" does nothing | Check `systemctl status ytdl-sub-run.path` and that its `PathModified` matches `TriggerPath`. |
| Plugin not listed after install | Use the version for your Jellyfin (2.x for 12, 1.x for 10.11); check `journalctl -u jellyfin` for plugin load errors. |
| Status shows "Could not query systemd" | Jellyfin runs in a container or without systemd, see [Docker](#docker). |

## API

All endpoints need an elevated (admin) token, under `/YtdlSub/`:

| Method & path | Purpose |
|---|---|
| `GET /Subscriptions`, `PUT /Subscriptions` | Table view of `subscriptions.yaml` |
| `GET /Raw`, `PUT /Raw` | Raw YAML |
| `POST /Run` | Request a run |
| `GET /Status` | Service state, next run, per-show counts |
| `GET /Setup` | Server-side setup problems and the fix command |
| `GET /Cookies`, `POST /Cookies?run=true` | Cookie health; replace cookies from `{ "Content": "<cookies.txt text>" }` |
| `GET /Runs?days=2` | Per-run download / bot-check / rate-limit / age-gated tally |

## Development

```sh
./build.sh            # both lines: tests + build + dist/ (tar.gz, zip, SHA256SUMS), merges manifest.json
./build.sh 12         # only the Jellyfin 12 line
./build.sh 10.11      # only the Jellyfin 10.11 line
./docs/screenshots/shoot.sh   # regenerate screenshots (needs Chrome)
test/jellyfin12/run.sh        # throwaway Jellyfin 12.4 in Docker with the 2.x zip loaded (localhost:8097, login tester / tester-pw)
```

`build.sh` needs the .NET 9 and 10 SDKs; with nix it fetches them itself.

**Two Jellyfin lines, one codebase.** `Directory.Build.props` selects the line with `-p:JellyfinLine=12` (default) or `10.11`: target framework, Jellyfin package version, plugin version and `targetAbi`. Jellyfin 12 builds are version 2.x (`net10.0`, Jellyfin 12.0.0 packages, `targetAbi` 12.0.0.0), 10.11 builds are 1.x (`net9.0`, 10.11.0 packages, `targetAbi` 10.11.0.0). The catalog picks the newest version whose `targetAbi` the server satisfies, which is why the two lines have different major versions. Per-line changelogs are in `changelog.json`.

Layout: `src/Jellyfin.Plugin.YtdlSub/` (`Api/`, `Services/`, `Configuration/` with the embedded `configPage.html`), `tests/` (xunit), `docs/screenshots/` (demo page with a stubbed Jellyfin API and fictional data).

Releasing a line: bump its `PluginVersion` in `Directory.Build.props` (and add a `changelog.json` entry), run `./build.sh <line>`, tag `v<version>`, create the GitHub release and attach that version's `dist/ytdl-sub-manager-<version>.tar.gz`, `dist/ytdl-sub-manager_<version>.zip` and `dist/SHA256SUMS`, and only then commit and push the regenerated `manifest.json` (otherwise the catalog briefly points at a 404). The manifest's checksum is the MD5 of that exact zip; `build.sh` never overwrites a version that is already listed, so never upload a rebuilt zip for a released version.

## License

[MIT](LICENSE).
