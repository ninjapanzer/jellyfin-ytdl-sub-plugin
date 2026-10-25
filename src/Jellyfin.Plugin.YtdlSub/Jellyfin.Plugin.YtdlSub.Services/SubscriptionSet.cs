using System.Collections.Generic;

namespace Jellyfin.Plugin.YtdlSub.Services;

public class SubscriptionSet
{
	public string? DateRange { get; set; }

	public int? MaxFiles { get; set; }

	public List<Subscription> Subscriptions { get; set; } = new List<Subscription>();

	public bool Editable { get; set; } = true;

	public string? NotEditableReason { get; set; }
}
