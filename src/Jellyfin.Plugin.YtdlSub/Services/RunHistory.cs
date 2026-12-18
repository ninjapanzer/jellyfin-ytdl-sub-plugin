using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.YtdlSub.Services;

public class RunTally
{
	public string Start { get; set; } = string.Empty;

	public int Downloads { get; set; }

	public int BotChecks { get; set; }

	public int RateLimits { get; set; }

	public int AgeGated { get; set; }
}

public class RunHistoryInfo
{
	public List<RunTally> Runs { get; set; } = new();

	/// <summary>Set when the journal cannot be read (usually: jellyfin is not in group systemd-journal).</summary>
	public string? Error { get; set; }
}

/// <summary>Per-run tally of the ytdl-sub journal; bot checks, rate-limits and age-gated videos signal cookie or network trouble.</summary>
public static class RunHistory
{
	public static async Task<RunHistoryInfo> GetAsync(string serviceName, int days, CancellationToken ct)
	{
		RunHistoryInfo info = new();
		ProcessStartInfo psi = new("journalctl")
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		foreach (string arg in new[] { "-u", serviceName, "--since", $"-{days.ToString(CultureInfo.InvariantCulture)} days", "--no-pager", "-o", "short-iso" })
		{
			psi.ArgumentList.Add(arg);
		}

		try
		{
			using Process proc = Process.Start(psi) ?? throw new InvalidOperationException("journalctl did not start");
			Task<string> stderr = proc.StandardError.ReadToEndAsync(ct);
			RunTally? current = null;
			string? line;
			while ((line = await proc.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false)) != null)
			{
				if (line.Contains("Starting " + serviceName, StringComparison.Ordinal))
				{
					current = new RunTally { Start = line.Length >= 16 ? line.Substring(0, 16).Replace('T', ' ') : line };
					info.Runs.Add(current);
				}
				else if (current != null)
				{
					if (line.Contains("Destination:", StringComparison.Ordinal))
					{
						current.Downloads++;
					}

					if (line.Contains("not a bot", StringComparison.Ordinal))
					{
						current.BotChecks++;
					}

					if (line.Contains("rate-limited", StringComparison.Ordinal))
					{
						current.RateLimits++;
					}

					if (line.Contains("confirm your age", StringComparison.Ordinal))
					{
						current.AgeGated++;
					}
				}
			}

			await proc.WaitForExitAsync(ct).ConfigureAwait(false);
			string err = (await stderr.ConfigureAwait(false)).Trim();
			if (info.Runs.Count == 0 && (proc.ExitCode != 0 || err.Contains("insufficient permissions", StringComparison.OrdinalIgnoreCase)))
			{
				info.Error = err.Length > 0
					? err
					: "journalctl exited with code " + proc.ExitCode.ToString(CultureInfo.InvariantCulture);
			}
		}
		catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or IOException)
		{
			info.Error = "Could not read the journal: " + ex.Message;
		}

		info.Runs.Reverse();
		return info;
	}
}
