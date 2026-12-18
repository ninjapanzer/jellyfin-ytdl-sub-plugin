namespace Jellyfin.Plugin.YtdlSub.Services;

public class ChannelStat
{
	public string Name { get; set; } = string.Empty;

	public int Videos { get; set; }

	public long Bytes { get; set; }
}
