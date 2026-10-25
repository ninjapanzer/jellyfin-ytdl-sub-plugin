using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.YtdlSub.Services;

public static class RunStatus
{
	private static readonly string[] VideoExtensions = new string[3] { ".webm", ".mp4", ".mkv" };

	public static async Task<StatusInfo> GetAsync(string serviceName, string mediaPath, CancellationToken ct)
	{
		StatusInfo info = new StatusInfo();
		try
		{
			Dictionary<string, string> dictionary = await ShowAsync(serviceName, "ActiveState,Result,ExecMainStartTimestamp,ExecMainExitTimestamp", ct).ConfigureAwait(continueOnCapturedContext: false);
			info.State = dictionary.GetValueOrDefault("ActiveState", "unknown");
			info.Result = dictionary.GetValueOrDefault("Result", string.Empty);
			info.LastStart = dictionary.GetValueOrDefault("ExecMainStartTimestamp", string.Empty);
			info.LastExit = dictionary.GetValueOrDefault("ExecMainExitTimestamp", string.Empty);
			info.NextRun = (await ShowAsync(Path.ChangeExtension(serviceName, ".timer"), "NextElapseUSecRealtime", ct).ConfigureAwait(continueOnCapturedContext: false)).GetValueOrDefault("NextElapseUSecRealtime", string.Empty);
		}
		catch (Exception ex) when ((ex is InvalidOperationException || ex is Win32Exception) ? true : false)
		{
			info.Error = "Could not query systemd: " + ex.Message;
		}
		if (Directory.Exists(mediaPath))
		{
			foreach (string item in Directory.EnumerateDirectories(mediaPath).Order(StringComparer.OrdinalIgnoreCase))
			{
				ChannelStat channelStat = new ChannelStat
				{
					Name = Path.GetFileName(item)
				};
				foreach (string item2 in Directory.EnumerateFiles(item, "*", SearchOption.AllDirectories))
				{
					if (Enumerable.Contains(VideoExtensions, Path.GetExtension(item2), StringComparer.OrdinalIgnoreCase))
					{
						channelStat.Videos++;
						channelStat.Bytes += new FileInfo(item2).Length;
					}
				}
				info.Channels.Add(channelStat);
			}
		}
		return info;
	}

	private static async Task<Dictionary<string, string>> ShowAsync(string unit, string properties, CancellationToken ct)
	{
		ProcessStartInfo startInfo = new ProcessStartInfo("systemctl", new _003C_003Ez__ReadOnlyArray<string>(new string[4] { "show", unit, "-p", properties }))
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false
		};
		using Process proc = Process.Start(startInfo) ?? throw new InvalidOperationException("systemctl did not start");
		string output = await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		await proc.WaitForExitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		string[] array = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			int num = text.IndexOf('=', StringComparison.Ordinal);
			if (num > 0)
			{
				string key = text.Substring(0, num);
				string text2 = text;
				int num2 = num + 1;
				dictionary[key] = text2.Substring(num2, text2.Length - num2).Trim();
			}
		}
		return dictionary;
	}
}
