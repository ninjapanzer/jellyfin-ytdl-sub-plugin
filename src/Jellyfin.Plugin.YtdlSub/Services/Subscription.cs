namespace Jellyfin.Plugin.YtdlSub.Services;

public class Subscription
{
	public string Name { get; set; } = string.Empty;

	public string Url { get; set; } = string.Empty;

	public string Genre { get; set; } = string.Empty;

	public string Preset { get; set; } = string.Empty;
}
