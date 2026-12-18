using System;
using System.IO;
using Jellyfin.Plugin.YtdlSub.Services;
using Xunit;

namespace Jellyfin.Plugin.YtdlSub.Tests;

public class CookieStoreTests
{
	private static string Row(string domain, string name, string path = "/") =>
		$"{domain}\tTRUE\t{path}\tTRUE\t2000000000\t{name}\tvalue-{name}";

	private static string Export(params string[] rows) => "# Netscape HTTP Cookie File\r\n" + string.Join("\r\n", rows) + "\r\n";

	private static string[] Login() => new[]
	{
		Row(".youtube.com", "SAPISID"),
		Row("#HttpOnly_.youtube.com", "__Secure-3PSID"),
		Row(".youtube.com", "LOGIN_INFO"),
	};

	[Fact]
	public void KeepsOnlyYouTubeAndKeepsHttpOnlyRows()
	{
		string export = Export(Row(".google.com", "SID"), Row(".example.com", "SAPISID"), Login()[0], Login()[1], Login()[2]);
		(string content, int count) = CookieStore.Filter(export);
		Assert.Equal(3, count);
		Assert.DoesNotContain("google.com", content);
		Assert.DoesNotContain("example.com", content);
		Assert.Contains("#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t2000000000\t__Secure-3PSID", content);
		Assert.StartsWith("# Netscape HTTP Cookie File\n", content);
		Assert.DoesNotContain("\r", content);
	}

	[Fact]
	public void LastCopyOfNamePathWinsAndOrderIsFirstSeen()
	{
		string dup = $".youtube.com\tTRUE\t/\tTRUE\t2000000000\tSAPISID\tnewer";
		(string content, int count) = CookieStore.Filter(Export(Login()[0], Login()[1], Login()[2], dup));
		Assert.Equal(3, count);
		Assert.Contains("newer", content);
		Assert.DoesNotContain("value-SAPISID", content);
		Assert.True(content.IndexOf("SAPISID", StringComparison.Ordinal) < content.IndexOf("LOGIN_INFO", StringComparison.Ordinal));
	}

	[Fact]
	public void RejectsExportMissingLoginCookies()
	{
		FormatException ex = Assert.Throws<FormatException>(() => CookieStore.Filter(Export(Login()[0], Row(".google.com", "LOGIN_INFO"))));
		Assert.Contains("__Secure-3PSID", ex.Message);
		Assert.Contains("LOGIN_INFO", ex.Message);
	}

	[Fact]
	public void RejectsEmptyAndHugeInput()
	{
		Assert.Throws<FormatException>(() => CookieStore.Filter("  "));
		Assert.Throws<FormatException>(() => CookieStore.Filter(new string('x', 3 * 1024 * 1024)));
	}

	[Fact]
	public void InstallReplacesFileAtomicallyWithGroupWritableMode()
	{
		string dir = Directory.CreateTempSubdirectory("cookies-test").FullName;
		try
		{
			string path = Path.Combine(dir, "cookies.txt");
			File.WriteAllText(path, "old");
			(string content, _) = CookieStore.Filter(Export(Login()));
			CookieStore.Install(path, content);
			Assert.Equal(content, File.ReadAllText(path));
			Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite, File.GetUnixFileMode(path));
			Assert.Single(Directory.GetFiles(dir));

			CookieStatus status = CookieStore.GetStatus(path);
			Assert.True(status.FileExists);
			Assert.Equal(3, status.CookieCount);
			Assert.All(status.Required, r => Assert.True(r.Present));
		}
		finally
		{
			Directory.Delete(dir, recursive: true);
		}
	}

	[Fact]
	public void StatusReportsMissingFileAndMissingNames()
	{
		CookieStatus none = CookieStore.GetStatus("/nonexistent/cookies.txt");
		Assert.False(none.FileExists);
		Assert.All(none.Required, r => Assert.False(r.Present));

		string dir = Directory.CreateTempSubdirectory("cookies-test").FullName;
		try
		{
			string path = Path.Combine(dir, "cookies.txt");
			File.WriteAllText(path, Export(Row(".youtube.com", "__Secure-3PSID")));
			CookieStatus partial = CookieStore.GetStatus(path);
			Assert.Equal(1, partial.CookieCount);
			Assert.Equal(new[] { false, true, false }, partial.Required.ConvertAll(r => r.Present).ToArray());
		}
		finally
		{
			Directory.Delete(dir, recursive: true);
		}
	}
}
