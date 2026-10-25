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

	public override string Name => "ytdl-sub";

	public override Guid Id => Guid.Parse("01474955-f465-45e2-b609-f9e032e8fc65");

	public override string Description => "Manage ytdl-sub YouTube subscriptions and trigger downloads.";

	public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
		: base(applicationPaths, xmlSerializer)
	{
		Instance = this;
	}

	public IEnumerable<PluginPageInfo> GetPages()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Expected Obj, but got Unknown
		return new _003C_003Ez__ReadOnlySingleElementList<PluginPageInfo>(new PluginPageInfo
		{
			Name = ((BasePlugin)this).Name,
			EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.html", ((object)this).GetType().Namespace),
			EnableInMainMenu = true,
			DisplayName = "ytdl-sub",
			MenuIcon = "subscriptions"
		});
	}
}
