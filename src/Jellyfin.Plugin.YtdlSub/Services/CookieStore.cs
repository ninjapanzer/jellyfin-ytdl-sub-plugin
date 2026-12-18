using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Jellyfin.Plugin.YtdlSub.Services;

/// <summary>Health of the YouTube cookie file ytdl-sub uses.</summary>
public class CookieStatus
{
	public bool FileExists { get; set; }

	/// <summary>Last write time, ISO 8601 UTC; empty when the file is missing.</summary>
	public string Modified { get; set; } = string.Empty;

	public int CookieCount { get; set; }

	public List<CookieCheck> Required { get; set; } = new();

	public string? Error { get; set; }
}

public class CookieCheck
{
	public string Name { get; set; } = string.Empty;

	public bool Present { get; set; }
}

public class CookieUploadResult
{
	public int Installed { get; set; }

	public bool RunRequested { get; set; }
}

/// <summary>
/// Reads and replaces the Netscape cookies.txt. The filtering mirrors the
/// usual ytdl-sub cookie-install script: keep youtube.com rows only (browser
/// exports usually carry other sites' sessions too), last copy of each
/// name+path wins, and refuse an export that lacks the login cookies.
/// </summary>
public static class CookieStore
{
	public static readonly string[] RequiredNames = { "SAPISID", "__Secure-3PSID", "LOGIN_INFO" };

	private const int MaxExportBytes = 2 * 1024 * 1024;

	private static readonly string[] YouTubeDomains = { ".youtube.com", "youtube.com", "www.youtube.com" };

	public static CookieStatus GetStatus(string path)
	{
		CookieStatus status = new();
		try
		{
			if (File.Exists(path))
			{
				status.FileExists = true;
				status.Modified = File.GetLastWriteTimeUtc(path).ToString("O", System.Globalization.CultureInfo.InvariantCulture);
				List<string[]> rows = ParseRows(File.ReadAllText(path)).Select(r => r.Fields).ToList();
				status.CookieCount = rows.Count;
				HashSet<string> names = rows.Select(f => f[5]).ToHashSet(StringComparer.Ordinal);
				status.Required = RequiredNames.Select(n => new CookieCheck { Name = n, Present = names.Contains(n) }).ToList();
			}
			else
			{
				status.Required = RequiredNames.Select(n => new CookieCheck { Name = n, Present = false }).ToList();
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			status.Error = ex.Message;
		}

		return status;
	}

	/// <summary>Returns the youtube.com-only cookie file text and its cookie count; throws FormatException if unusable.</summary>
	public static (string Content, int Count) Filter(string export)
	{
		if (string.IsNullOrWhiteSpace(export))
		{
			throw new FormatException("The cookie export is empty.");
		}

		if (export.Length > MaxExportBytes)
		{
			throw new FormatException("The cookie export is larger than 2 MB; this does not look like a cookies.txt.");
		}

		List<string> order = new();
		Dictionary<string, string> kept = new(StringComparer.Ordinal);
		foreach ((string[] fields, string line) in ParseRows(export))
		{
			string key = fields[5] + "\t" + fields[2];
			if (!kept.ContainsKey(key))
			{
				order.Add(key);
			}

			kept[key] = line;
		}

		HashSet<string> names = order.Select(k => kept[k].Split('\t')[5]).ToHashSet(StringComparer.Ordinal);
		string[] missing = RequiredNames.Where(n => !names.Contains(n)).ToArray();
		if (missing.Length > 0)
		{
			throw new FormatException(
				"No " + string.Join(", ", missing) + " cookie found for youtube.com. Was the browser signed in to YouTube when it exported? "
				+ "Export from a private window and close it afterwards, or Google rotates the session.");
		}

		string content = "# Netscape HTTP Cookie File\n" + string.Join("\n", order.Select(k => kept[k])) + "\n";
		return (content, order.Count);
	}

	/// <summary>Atomically replaces the cookie file; keeps it group-writable so the ytdl-sub and admin users can still manage it.</summary>
	public static void Install(string path, string content)
	{
		string tmp = Path.Combine(Path.GetDirectoryName(path) ?? ".", $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
		try
		{
			File.WriteAllText(tmp, content);
			if (!OperatingSystem.IsWindows())
			{
				File.SetUnixFileMode(tmp, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite);
			}

			File.Move(tmp, path, overwrite: true);
		}
		finally
		{
			if (File.Exists(tmp))
			{
				File.Delete(tmp);
			}
		}
	}

	private static IEnumerable<(string[] Fields, string Line)> ParseRows(string text)
	{
		foreach (string raw in text.Split('\n'))
		{
			string line = raw.TrimEnd('\r');
			string[] fields = line.Split('\t');
			if (fields.Length < 7)
			{
				continue;
			}

			string domain = fields[0];
			if (domain.StartsWith('#'))
			{
				// HttpOnly cookies are written as "#HttpOnly_<domain>"; other # lines are comments
				if (!domain.StartsWith("#HttpOnly_", StringComparison.Ordinal))
				{
					continue;
				}

				domain = domain.Substring("#HttpOnly_".Length);
			}

			if (YouTubeDomains.Contains(domain, StringComparer.Ordinal))
			{
				yield return (fields, line);
			}
		}
	}
}
