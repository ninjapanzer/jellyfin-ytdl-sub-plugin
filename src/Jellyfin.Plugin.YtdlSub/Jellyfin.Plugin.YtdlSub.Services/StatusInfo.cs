using System.Collections.Generic;

namespace Jellyfin.Plugin.YtdlSub.Services;

public class StatusInfo
{
	public string State { get; set; } = "unknown";

	public string Result { get; set; } = string.Empty;

	public string LastStart { get; set; } = string.Empty;

	public string LastExit { get; set; } = string.Empty;

	public string NextRun { get; set; } = string.Empty;

	public List<ChannelStat> Channels { get; set; } = new List<ChannelStat>();

	public string? Error { get; set; }
}
