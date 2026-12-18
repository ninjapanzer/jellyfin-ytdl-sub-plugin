"""Build docs/screenshots/demo.html: the real plugin page with a stubbed Jellyfin
ApiClient and fictional data, so screenshots never show a real library.
Usage: python3 -I docs/screenshots/make-demo.py && see shoot.sh"""
import pathlib, re

root = pathlib.Path(__file__).resolve().parents[2]
page = (root / "src/Jellyfin.Plugin.YtdlSub/Configuration/configPage.html").read_text()

mock = r"""
<style>
  body { background: #101010; color: #eee; font: 15px/1.4 "Noto Sans", system-ui, sans-serif; margin: 0; padding: 1.5em 3em; }
  h2.sectionTitle { font-weight: 400; } h3 { font-weight: 400; margin: .8em 0 .3em; }
  button[is=emby-button] { background: #303030; color: #eee; border: 0; border-radius: .2em; padding: .7em 1.2em; font: inherit; cursor: pointer; }
  button.button-submit { background: #00a4dc; color: #fff; }
  button:disabled { opacity: .5; }
  .verticalSection { margin-bottom: 1.2em; }
</style>
<script>
const demo = {
  Subscriptions: {
    Editable: true, DateRange: '2months', MaxFiles: 5,
    Subscriptions: [
      { Name: 'Garage Science', Url: 'https://www.youtube.com/@garagescience', Genre: 'Science', Preset: 'Jellyfin TV Show by Date | Only Recent' },
      { Name: 'Quiet Woodworks', Url: 'https://www.youtube.com/@quietwoodworks', Genre: 'DIY', Preset: 'Jellyfin TV Show by Date | Only Recent' },
      { Name: 'Retro Bench Repair', Url: 'https://www.youtube.com/@retrobenchrepair', Genre: 'Electronics', Preset: 'Jellyfin TV Show by Date | Only Recent' },
      { Name: 'Slow Mountain Walks', Url: 'https://www.youtube.com/@slowmountainwalks', Genre: 'Travel', Preset: 'Jellyfin TV Show by Date' },
    ],
  },
  Status: {
    State: 'inactive', Result: 'success', LastStart: 'Fri 2026-12-18 06:27:01 EST', LastExit: 'Fri 2026-12-18 06:41:44 EST',
    NextRun: 'Fri 2026-12-18 12:41:05 EST', Error: null,
    Channels: [
      { Name: 'Garage Science', Videos: 14, Bytes: 6.2e9 }, { Name: 'Quiet Woodworks', Videos: 9, Bytes: 3.1e9 },
      { Name: 'Retro Bench Repair', Videos: 11, Bytes: 4.4e9 }, { Name: 'Slow Mountain Walks', Videos: 40, Bytes: 1.9e10 },
    ],
  },
  Cookies: {
    FileExists: true, Modified: new Date(Date.now() - 2 * 3600e3).toISOString(), CookieCount: 21, Error: null,
    Required: [{ Name: 'SAPISID', Present: true }, { Name: '__Secure-3PSID', Present: true }, { Name: 'LOGIN_INFO', Present: true }],
  },
  Setup: { Ok: true, Problems: [], FixCommand: '' },
  Runs: {
    Error: null, Runs: [
      { Start: '2026-12-18 06:27', Downloads: 4, BotChecks: 0, RateLimits: 0, AgeGated: 0 },
      { Start: '2026-12-18 00:14', Downloads: 4, BotChecks: 0, RateLimits: 0, AgeGated: 0 },
      { Start: '2026-12-17 18:10', Downloads: 8, BotChecks: 0, RateLimits: 0, AgeGated: 0 },
      { Start: '2026-12-17 11:59', Downloads: 4, BotChecks: 0, RateLimits: 0, AgeGated: 0 },
      { Start: '2026-12-17 05:57', Downloads: 0, BotChecks: 0, RateLimits: 0, AgeGated: 0 },
    ],
  },
};
window.ApiClient = { getUrl: (p) => p, accessToken: () => 'demo' };
if (new URLSearchParams(location.search).has('warn')) {
  demo.Setup = { Ok: false, FixCommand: 'curl -fsSLO https://raw.githubusercontent.com/ninjapanzer/jellyfin-ytdl-sub-plugin/main/install.sh\nsudo bash install.sh --system-only',
    Problems: ['Jellyfin cannot write to /var/lib/ytdl-sub/config. The jellyfin user must be in the group that owns it, and the directory must be group-writable.', 'The ytdl-sub-run.path systemd unit is not active (not installed), so Run now will not start ytdl-sub.'] };
}
window.fetch = async (url) => new Response(JSON.stringify(demo[String(url).split('/')[1].split('?')[0]]), { status: 200 });
window.addEventListener('load', () => {
  const page = document.querySelector('#YtdlSubPage');
  page.dispatchEvent(new Event('pageshow'));
  const tab = new URLSearchParams(location.search).get('tab');
  if (tab) setTimeout(() => page.querySelector('[data-tab="' + tab + '"]').click(), 300);
});
</script>
"""
out = page.replace("</body>", mock + "</body>")
assert "dispatchEvent" in out
(root / "docs/screenshots/demo.html").write_text(out)
print("wrote docs/screenshots/demo.html")
