using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.YtdlSub.Configuration;
using Jellyfin.Plugin.YtdlSub.Services;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.YtdlSub.Api;

[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("YtdlSub")]
[Produces("application/json")]
public class YtdlSubController : ControllerBase
{
	private static readonly SemaphoreSlim WriteLock = new(1, 1);

	private readonly ILogger<YtdlSubController> _logger;

	public YtdlSubController(ILogger<YtdlSubController> logger)
	{
		_logger = logger;
	}

	private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

	private static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException;

	[HttpGet("Subscriptions")]
	public ActionResult<SubscriptionSet> GetSubscriptions()
	{
		try
		{
			return SubscriptionFile.Parse(SubscriptionFile.ReadRaw(Config.SubscriptionsPath));
		}
		catch (FormatException ex)
		{
			return new SubscriptionSet { Editable = false, NotEditableReason = ex.Message + " Fix it in the Raw YAML tab." };
		}
		catch (Exception ex) when (IsFileError(ex))
		{
			return Problem(ex.Message);
		}
	}

	[HttpPut("Subscriptions")]
	public async Task<ActionResult> PutSubscriptions([FromBody] SubscriptionSet set)
	{
		await WriteLock.WaitAsync().ConfigureAwait(false);
		try
		{
			string text = SubscriptionFile.ReadRaw(Config.SubscriptionsPath);
			SubscriptionSet current = SubscriptionFile.Parse(text);
			if (!current.Editable)
			{
				return BadRequest(current.NotEditableReason);
			}

			SubscriptionFile.Write(Config.SubscriptionsPath, SubscriptionFile.Render(set, text, Config.MediaPath));
			_logger.LogInformation("ytdl-sub subscriptions saved from table ({Count} subscriptions)", set.Subscriptions.Count);
			return NoContent();
		}
		catch (FormatException ex)
		{
			return BadRequest(ex.Message);
		}
		catch (Exception ex) when (IsFileError(ex))
		{
			_logger.LogError(ex, "Saving ytdl-sub subscriptions failed");
			return Problem(ex.Message);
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
			return new RawYaml { Content = SubscriptionFile.ReadRaw(Config.SubscriptionsPath) };
		}
		catch (Exception ex) when (IsFileError(ex))
		{
			return Problem(ex.Message);
		}
	}

	[HttpPut("Raw")]
	public async Task<ActionResult> PutRaw([FromBody] RawYaml raw)
	{
		await WriteLock.WaitAsync().ConfigureAwait(false);
		try
		{
			SubscriptionFile.ValidateRaw(raw.Content);
			SubscriptionFile.Write(Config.SubscriptionsPath, raw.Content);
			_logger.LogInformation("ytdl-sub subscriptions saved from raw editor");
			return NoContent();
		}
		catch (FormatException ex)
		{
			return BadRequest(ex.Message);
		}
		catch (Exception ex) when (IsFileError(ex))
		{
			_logger.LogError(ex, "Saving raw ytdl-sub subscriptions failed");
			return Problem(ex.Message);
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
			RequestRun();
			_logger.LogInformation("ytdl-sub run requested from dashboard");
			return NoContent();
		}
		catch (Exception ex) when (IsFileError(ex))
		{
			_logger.LogError(ex, "Triggering ytdl-sub failed");
			return Problem(ex.Message);
		}
	}

	[HttpGet("Status")]
	public async Task<ActionResult<StatusInfo>> GetStatus(CancellationToken ct)
	{
		return await RunStatus.GetAsync(Config.ServiceName, Config.MediaPath, ct).ConfigureAwait(false);
	}

	/// <summary>Whether the OS-side setup (group access, run trigger unit) is in place; the page shows a banner if not.</summary>
	[HttpGet("Setup")]
	public async Task<ActionResult<SetupInfo>> GetSetup(CancellationToken ct)
	{
		SetupInfo info = new() { Problems = SetupCheck.CheckFiles(Config.SubscriptionsPath, Config.TriggerPath) };
		string? unit = await SetupCheck.CheckRunUnitAsync(ct).ConfigureAwait(false);
		if (unit != null)
		{
			info.Problems.Add(unit);
		}

		if (!info.Ok)
		{
			info.FixCommand = SetupCheck.FixCommand;
		}

		return info;
	}

	[HttpGet("Cookies")]
	public ActionResult<CookieStatus> GetCookies()
	{
		return CookieStore.GetStatus(Config.CookiesPath);
	}

	[HttpGet("Runs")]
	public async Task<ActionResult<RunHistoryInfo>> GetRuns([FromQuery] int days = 2, CancellationToken ct = default)
	{
		return await RunHistory.GetAsync(Config.ServiceName, Math.Clamp(days, 1, 14), ct).ConfigureAwait(false);
	}

	/// <summary>Replaces cookies.txt with the youtube.com cookies from an uploaded export, then starts a run unless run=false.</summary>
	[HttpPost("Cookies")]
	public async Task<ActionResult<CookieUploadResult>> PostCookies([FromBody] CookieUpload upload, [FromQuery] bool run = true)
	{
		await WriteLock.WaitAsync().ConfigureAwait(false);
		try
		{
			(string content, int count) = CookieStore.Filter(upload.Content);
			CookieStore.Install(Config.CookiesPath, content);
			// Never log cookie values: only the count.
			_logger.LogInformation("ytdl-sub cookies replaced from dashboard ({Count} youtube.com cookies)", count);
			if (run)
			{
				RequestRun();
			}

			return new CookieUploadResult { Installed = count, RunRequested = run };
		}
		catch (FormatException ex)
		{
			return BadRequest(ex.Message);
		}
		catch (Exception ex) when (IsFileError(ex))
		{
			_logger.LogError(ex, "Installing ytdl-sub cookies failed");
			return Problem(ex.Message);
		}
		finally
		{
			WriteLock.Release();
		}
	}

	private static void RequestRun()
	{
		System.IO.File.WriteAllText(Config.TriggerPath, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "\n");
	}
}
