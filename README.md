# jellyfin-ytdl-sub-plugin

Jellyfin dashboard plugin for [ytdl-sub](https://github.com/jmbannon/ytdl-sub), the YouTube downloader. Adds a "ytdl-sub" sidebar entry. Built for Jellyfin 10.11 (`targetAbi` 10.11.0.0).

- Subscriptions table + raw YAML editor for `/var/lib/ytdl-sub/config/subscriptions.yaml`
- "Run now" (touches `.run-now`, which `ytdl-sub-run.path` turns into a run)
- Download status: service state, next run, per-channel video counts
- **Cookies (1.1.0.0):** health of `cookies.txt` (SAPISID / __Secure-3PSID / LOGIN_INFO, age) and an upload form. The upload is filtered to youtube.com rows (a browser export usually carries other sites' sessions too, which are dropped), refused if the login cookies are missing, written atomically over `cookies.txt` (group ytdl-sub, 660), and starts a run.
- **Recent runs (1.1.0.0):** per-run downloads / bot checks / rate-limits / age-gated from the journal. Needs `jellyfin` in group `systemd-journal`.

## Setup assumptions

Defaults (editable in the plugin config): subscriptions at `/var/lib/ytdl-sub/config/subscriptions.yaml`, cookies at `.../cookies.txt`, run trigger `.../.run-now` watched by a systemd `.path` unit that starts `ytdl-sub.service`, media in `/mnt/Backup/internet`. The `jellyfin` user must be in the group that owns the config directory; `install.sh` assumes group `ytdl-sub`.

## Layout

- `src/Jellyfin.Plugin.YtdlSub/` plugin (`Api/` controller, `Services/`, `Configuration/` incl. `configPage.html`)
- `tests/` xunit tests (cookie filtering/install)
- `build.sh` test + build + `dist/ytdl-sub-plugin-<VERSION>.tar.gz`
- `install.sh` runs on the server from the unpacked tarball

## Build and deploy

```sh
nix shell nixpkgs#dotnet-sdk_9 -c ./build.sh
scp dist/ytdl-sub-plugin-1.1.0.0.tar.gz you@your-server:
# on the server (sudo needs a password, so in your own terminal):
mkdir -p ytdl-sub-plugin-1.1.0.0 && tar xzf ytdl-sub-plugin-1.1.0.0.tar.gz -C ytdl-sub-plugin-1.1.0.0
sudo bash ytdl-sub-plugin-1.1.0.0/install.sh --journal   # --journal is optional, see install.sh
```

Restarts Jellyfin. Cookie upload needs no sudo setup: the plugin runs as `jellyfin`, which is in group `ytdl-sub`, and the config dir is setgid group-writable.

## License

MIT, see `LICENSE`.
