using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.YtdlSub.Configuration;
using Jellyfin.Plugin.YtdlSub.Services;
using MediaBrowser.Common.Plugins;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.YtdlSub.Api;

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("YtdlSub")]
[Produces("application/json", new string[] { })]
public class YtdlSubController : ControllerBase
{
	private static readonly SemaphoreSlim WriteLock = new SemaphoreSlim(1, 1);

	private readonly ILogger<YtdlSubController> _logger;

	private static PluginConfiguration Config => ((BasePlugin<PluginConfiguration>)(object)Plugin.Instance)?.Configuration ?? new PluginConfiguration();

	public YtdlSubController(ILogger<YtdlSubController> logger)
	{
		_logger = logger;
	}

	[HttpGet("Subscriptions")]
	public ActionResult<SubscriptionSet> GetSubscriptions()
	{
		try
		{
			return ActionResult<SubscriptionSet>.op_Implicit(SubscriptionFile.Parse(SubscriptionFile.ReadRaw(Config.SubscriptionsPath)));
		}
		catch (FormatException ex)
		{
			return ActionResult<SubscriptionSet>.op_Implicit(new SubscriptionSet
			{
				Editable = false,
				NotEditableReason = ex.Message + " Fix it in the Raw YAML tab."
			});
		}
		catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
		{
			return ActionResult<SubscriptionSet>.op_Implicit((ActionResult)(object)((ControllerBase)this).Problem(ex2.Message, (string)null, (int?)null, (string)null, (string)null, (IDictionary<string, object>)null));
		}
	}

	[HttpPut("Subscriptions")]
	public async Task<ActionResult> PutSubscriptions([FromBody] SubscriptionSet set)
	{
		await WriteLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			string text = SubscriptionFile.ReadRaw(Config.SubscriptionsPath);
			SubscriptionSet subscriptionSet = SubscriptionFile.Parse(text);
			if (!subscriptionSet.Editable)
			{
				return (ActionResult)(object)((ControllerBase)this).BadRequest((object)subscriptionSet.NotEditableReason);
			}
			string content = SubscriptionFile.Render(set, text, Config.MediaPath);
			SubscriptionFile.Write(Config.SubscriptionsPath, content);
			LoggerExtensions.LogInformation((ILogger)(object)_logger, "ytdl-sub subscriptions saved from table ({Count} subscriptions)", new object[1] { set.Subscriptions.Count });
			return (ActionResult)(object)((ControllerBase)this).NoContent();
		}
		catch (FormatException ex)
		{
			return (ActionResult)(object)((ControllerBase)this).BadRequest((object)ex.Message);
		}
		catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
		{
			LoggerExtensions.LogError((ILogger)(object)_logger, ex2, "Saving ytdl-sub subscriptions failed", Array.Empty<object>());
			return (ActionResult)(object)((ControllerBase)this).Problem(ex2.Message, (string)null, (int?)null, (string)null, (string)null, (IDictionary<string, object>)null);
		}
		finally
		{
			WriteLock.Release();
		}
	}

	[HttpGet("Raw")]
	public ActionResult<RawYaml> GetRaw()
	{
		try
		{
			return ActionResult<RawYaml>.op_Implicit(new RawYaml
			{
				Content = SubscriptionFile.ReadRaw(Config.SubscriptionsPath)
			});
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return ActionResult<RawYaml>.op_Implicit((ActionResult)(object)((ControllerBase)this).Problem(ex.Message, (string)null, (int?)null, (string)null, (string)null, (IDictionary<string, object>)null));
		}
	}

	[HttpPut("Raw")]
	public async Task<ActionResult> PutRaw([FromBody] RawYaml raw)
	{
		await WriteLock.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			SubscriptionFile.ValidateRaw(raw.Content);
			SubscriptionFile.Write(Config.SubscriptionsPath, raw.Content);
			LoggerExtensions.LogInformation((ILogger)(object)_logger, "ytdl-sub subscriptions saved from raw editor", Array.Empty<object>());
			return (ActionResult)(object)((ControllerBase)this).NoContent();
		}
		catch (FormatException ex)
		{
			return (ActionResult)(object)((ControllerBase)this).BadRequest((object)ex.Message);
		}
		catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
		{
			LoggerExtensions.LogError((ILogger)(object)_logger, ex2, "Saving raw ytdl-sub subscriptions failed", Array.Empty<object>());
			return (ActionResult)(object)((ControllerBase)this).Problem(ex2.Message, (string)null, (int?)null, (string)null, (string)null, (IDictionary<string, object>)null);
		}
		finally
		{
			WriteLock.Release();
		}
	}

	[HttpPost("Run")]
	public ActionResult Run()
	{
		try
		{
			File.WriteAllText(Config.TriggerPath, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "\n");
			LoggerExtensions.LogInformation((ILogger)(object)_logger, "ytdl-sub run requested from dashboard", Array.Empty<object>());
			return (ActionResult)(object)((ControllerBase)this).NoContent();
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			LoggerExtensions.LogError((ILogger)(object)_logger, ex, "Triggering ytdl-sub failed", Array.Empty<object>());
			return (ActionResult)(object)((ControllerBase)this).Problem(ex.Message, (string)null, (int?)null, (string)null, (string)null, (IDictionary<string, object>)null);
		}
	}

	[HttpGet("Status")]
	public async Task<ActionResult<StatusInfo>> GetStatus(CancellationToken ct)
	{
		return ActionResult<StatusInfo>.op_Implicit(await RunStatus.GetAsync(Config.ServiceName, Config.MediaPath, ct).ConfigureAwait(continueOnCapturedContext: false));
	}
}
