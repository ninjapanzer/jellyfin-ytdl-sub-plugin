using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.YtdlSub.Services;

public class SetupInfo
{
	public bool Ok => Problems.Count == 0;

	public List<string> Problems { get; set; } = new();

	/// <summary>Shell commands that fix the usual causes; empty when everything is fine.</summary>
	public string FixCommand { get; set; } = string.Empty;
}

/// <summary>
/// Probes what the plugin needs from the OS (the part a catalog install cannot do):
/// write access to the ytdl-sub config, and the systemd path unit behind "Run now".
/// </summary>
public static class SetupCheck
{
	public const string RunUnit = "ytdl-sub-run.path";

	public const string FixCommand =
		"curl -fsSLO https://raw.githubusercontent.com/ninjapanzer/jellyfin-ytdl-sub-plugin/main/install.sh\n"
		+ "sudo bash install.sh --system-only";

	public static List<string> CheckFiles(string subscriptionsPath, string triggerPath)
	{
		List<string> problems = new();
		string dir = Path.GetDirectoryName(subscriptionsPath) ?? ".";
		if (!Directory.Exists(dir))
		{
			problems.Add($"The ytdl-sub config directory {dir} does not exist.");
			return problems;
		}

		if (!CanCreateIn(dir))
		{
			problems.Add($"Jellyfin cannot write to {dir}. The jellyfin user must be in the group that owns it, and the directory must be group-writable.");
		}

		if (File.Exists(subscriptionsPath) && !CanOpenForWrite(subscriptionsPath))
		{
			problems.Add($"Jellyfin cannot edit {subscriptionsPath}.");
		}

		if (File.Exists(triggerPath) && !CanOpenForWrite(triggerPath))
		{
			problems.Add($"Jellyfin cannot write the run trigger {triggerPath}, so Run now will fail.");
		}

		return problems;
	}

	/// <summary>Null when the unit is active or systemd is not available (containers); otherwise a problem text.</summary>
	public static async Task<string?> CheckRunUnitAsync(CancellationToken ct)
	{
		try
		{
			ProcessStartInfo psi = new("systemctl") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
			foreach (string a in new[] { "show", RunUnit, "-p", "ActiveState", "--value" })
			{
				psi.ArgumentList.Add(a);
			}

			using Process proc = Process.Start(psi) ?? throw new InvalidOperationException("systemctl did not start");
			string state = (await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false)).Trim();
			await proc.WaitForExitAsync(ct).ConfigureAwait(false);
			return state == "active"
				? null
				: $"The {RunUnit} systemd unit is not active ({(state.Length == 0 ? "not installed" : state)}), so Run now will not start ytdl-sub.";
		}
		catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
		{
			return null; // no systemd here; the status panel already explains that
		}
	}

	private static bool CanCreateIn(string dir)
	{
		string probe = Path.Combine(dir, $".ytdl-sub-manager-check.{Guid.NewGuid():N}.tmp");
		try
		{
			using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write))
			{
			}

			File.Delete(probe);
			return true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private static bool CanOpenForWrite(string path)
	{
		try
		{
			using FileStream fs = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite); // opens only; writes nothing
			return true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
