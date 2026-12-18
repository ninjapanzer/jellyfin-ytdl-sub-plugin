using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.YtdlSub.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
	public string SubscriptionsPath { get; set; } = "/var/lib/ytdl-sub/config/subscriptions.yaml";

	public string TriggerPath { get; set; } = "/var/lib/ytdl-sub/config/.run-now";

	public string CookiesPath { get; set; } = "/var/lib/ytdl-sub/config/cookies.txt";

	public string MediaPath { get; set; } = "/mnt/Backup/internet";

	public string ServiceName { get; set; } = "ytdl-sub.service";
}
