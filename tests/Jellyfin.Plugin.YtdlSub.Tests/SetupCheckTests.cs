using System;
using System.IO;
using Jellyfin.Plugin.YtdlSub.Services;
using Xunit;

namespace Jellyfin.Plugin.YtdlSub.Tests;

public class SetupCheckTests
{
	[Fact]
	public void MissingConfigDirIsReportedOnce()
	{
		var problems = SetupCheck.CheckFiles("/nonexistent-ytdl/config/subscriptions.yaml", "/nonexistent-ytdl/config/.run-now");
		Assert.Single(problems);
		Assert.Contains("does not exist", problems[0]);
	}

	[Fact]
	public void WritableDirAndFilesPassAndLeaveNoProbeBehind()
	{
		string dir = Directory.CreateTempSubdirectory("setup-test").FullName;
		try
		{
			string subs = Path.Combine(dir, "subscriptions.yaml");
			string trigger = Path.Combine(dir, ".run-now");
			File.WriteAllText(subs, "x");
			File.WriteAllText(trigger, "x");
			Assert.Empty(SetupCheck.CheckFiles(subs, trigger));
			Assert.Equal(2, Directory.GetFiles(dir).Length);
			Assert.Equal("x", File.ReadAllText(subs));
		}
		finally
		{
			Directory.Delete(dir, recursive: true);
		}
	}

	[Fact]
	public void ReadOnlyDirAndFilesAreReported()
	{
		if (Environment.UserName == "root")
		{
			return; // root ignores file modes
		}

		string dir = Directory.CreateTempSubdirectory("setup-test").FullName;
		string subs = Path.Combine(dir, "subscriptions.yaml");
		string trigger = Path.Combine(dir, ".run-now");
		try
		{
			File.WriteAllText(subs, "x");
			File.WriteAllText(trigger, "x");
			File.SetUnixFileMode(subs, UnixFileMode.UserRead);
			File.SetUnixFileMode(trigger, UnixFileMode.UserRead);
			File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserExecute);
			var problems = SetupCheck.CheckFiles(subs, trigger);
			Assert.Equal(3, problems.Count);
			Assert.Contains(problems, p => p.Contains("cannot write to"));
			Assert.Contains(problems, p => p.Contains("cannot edit"));
			Assert.Contains(problems, p => p.Contains("run trigger"));
		}
		finally
		{
			File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
			Directory.Delete(dir, recursive: true);
		}
	}
}
