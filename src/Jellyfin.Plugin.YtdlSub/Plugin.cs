using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.YtdlSub.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.YtdlSub;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
	public static Plugin? Instance { get; private set; }

	public override string Name => "ytdl-sub Manager";

	public override Guid Id => Guid.Parse("01474955-f465-45e2-b609-f9e032e8fc65");

	public override string Description => "Manage ytdl-sub YouTube subscriptions, cookies and runs from the dashboard.";

	public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
		: base(applicationPaths, xmlSerializer)
	{
		Instance = this;
	}

	public IEnumerable<PluginPageInfo> GetPages()
	{
		yield return new PluginPageInfo
		{
			Name = "ytdl-sub", // page id in the dashboard URL; keep stable and space-free
			EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.html", GetType().Namespace),
			EnableInMainMenu = true,
			DisplayName = "ytdl-sub Manager",
			MenuIcon = "subscriptions"
		};
	}
}
