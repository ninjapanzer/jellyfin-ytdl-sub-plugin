using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Jellyfin.Plugin.YtdlSub.Services;

public static class SubscriptionFile
{
	public const string PresetKey = "__preset__";

	private const string Header = "# Managed by the Jellyfin ytdl-sub plugin (table view). Docs: https://ytdl-sub.readthedocs.io/\n";

	public static string ReadRaw(string path)
	{
		if (!File.Exists(path))
		{
			return string.Empty;
		}
		return File.ReadAllText(path);
	}

	public static SubscriptionSet Parse(string yaml)
	{
		SubscriptionSet subscriptionSet = new SubscriptionSet();
		foreach (KeyValuePair<object, object> item in LoadRoot(yaml))
		{
			item.Deconstruct(out var key, out var value);
			object obj = key;
			object obj2 = value;
			string text = obj?.ToString() ?? string.Empty;
			if (text == "__preset__")
			{
				IDictionary<object, object> map = Get(obj2 as IDictionary<object, object>, "overrides") as IDictionary<object, object>;
				subscriptionSet.DateRange = Get(map, "only_recent_date_range")?.ToString();
				if (int.TryParse(Get(map, "only_recent_max_files")?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
				{
					subscriptionSet.MaxFiles = result;
				}
				continue;
			}
			if (!(obj2 is IDictionary<object, object> dictionary))
			{
				MarkNotEditable(subscriptionSet, "Preset \"" + text + "\" is not a mapping of subscriptions.");
				continue;
			}
			foreach (KeyValuePair<object, object> item2 in dictionary)
			{
				item2.Deconstruct(out value, out key);
				object obj3 = value;
				object obj4 = key;
				string text2 = obj3?.ToString() ?? string.Empty;
				if (text2.StartsWith('=') && obj4 is IDictionary<object, object> dictionary2)
				{
					string genre = text2.TrimStart('=').Trim();
					foreach (KeyValuePair<object, object> item3 in dictionary2)
					{
						item3.Deconstruct(out key, out value);
						object obj5 = key;
						object url = value;
						AddSubscription(subscriptionSet, text, genre, obj5?.ToString() ?? string.Empty, url);
					}
				}
				else
				{
					AddSubscription(subscriptionSet, text, string.Empty, text2, obj4);
				}
			}
		}
		return subscriptionSet;
	}

	public static string Render(SubscriptionSet set, string existingYaml, string mediaPath)
	{
		Validate(set);
		IDictionary<object, object> map;
		if (!string.IsNullOrWhiteSpace(existingYaml))
		{
			map = LoadRoot(existingYaml);
		}
		else
		{
			IDictionary<object, object> dictionary = new Dictionary<object, object>();
			map = dictionary;
		}
		IDictionary<object, object> dictionary2 = (Get(map, "__preset__") as IDictionary<object, object>) ?? new Dictionary<object, object>();
		IDictionary<object, object> dictionary3 = Get(dictionary2, "overrides") as IDictionary<object, object>;
		if (dictionary3 == null)
		{
			dictionary3 = (IDictionary<object, object>)(dictionary2["overrides"] = new Dictionary<object, object> { ["tv_show_directory"] = mediaPath });
		}
		SetOrRemove(dictionary3, "only_recent_date_range", string.IsNullOrWhiteSpace(set.DateRange) ? null : set.DateRange.Trim());
		SetOrRemove(dictionary3, "only_recent_max_files", set.MaxFiles);
		Dictionary<object, object> dictionary5 = new Dictionary<object, object> { ["__preset__"] = dictionary2 };
		foreach (IGrouping<string, Subscription> item in from s in set.Subscriptions
			group s by s.Preset.Trim())
		{
			Dictionary<object, object> dictionary6 = new Dictionary<object, object>();
			foreach (IGrouping<string, Subscription> item2 in from s in item
				group s by s.Genre.Trim())
			{
				if (item2.Key.Length == 0)
				{
					foreach (Subscription item3 in item2)
					{
						dictionary6[item3.Name.Trim()] = item3.Url.Trim();
					}
				}
				else
				{
					dictionary6["= " + item2.Key] = ((IEnumerable<Subscription>)item2).ToDictionary((Func<Subscription, object>)((Subscription s) => s.Name.Trim()), (Func<Subscription, object>)((Subscription s) => s.Url.Trim()));
				}
			}
			dictionary5[item.Key] = dictionary6;
		}
		return "# Managed by the Jellyfin ytdl-sub plugin (table view). Docs: https://ytdl-sub.readthedocs.io/\n" + new SerializerBuilder().Build().Serialize(dictionary5);
	}

	public static void ValidateRaw(string yaml)
	{
		LoadRoot(yaml);
	}

	public static void Write(string path, string content)
	{
		string text = Path.Combine(Path.GetDirectoryName(path) ?? ".", $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
		File.WriteAllText(text, content);
		if (!OperatingSystem.IsWindows())
		{
			File.SetUnixFileMode(text, UnixFileMode.OtherRead | UnixFileMode.GroupWrite | UnixFileMode.GroupRead | UnixFileMode.UserWrite | UnixFileMode.UserRead);
		}
		if (File.Exists(path))
		{
			File.Copy(path, path + ".bak", overwrite: true);
		}
		File.Move(text, path, overwrite: true);
	}

	private static IDictionary<object, object> LoadRoot(string yaml)
	{
		object obj;
		try
		{
			obj = new DeserializerBuilder().Build().Deserialize<object>(yaml);
		}
		catch (YamlException ex)
		{
			throw new FormatException($"Invalid YAML at line {ex.Start.Line}, column {ex.Start.Column}: {ex.InnerException?.Message ?? ex.Message}", ex);
		}
		if (obj != null)
		{
			if (obj is IDictionary<object, object> result)
			{
				return result;
			}
			throw new FormatException("The top level of subscriptions.yaml must be a mapping of presets.");
		}
		return new Dictionary<object, object>();
	}

	private static void AddSubscription(SubscriptionSet set, string preset, string genre, string name, object? url)
	{
		if (url is string url2)
		{
			set.Subscriptions.Add(new Subscription
			{
				Name = name,
				Url = url2,
				Genre = genre,
				Preset = preset
			});
		}
		else
		{
			MarkNotEditable(set, "Subscription \"" + name + "\" uses advanced options (not a plain URL).");
		}
	}

	private static void MarkNotEditable(SubscriptionSet set, string reason)
	{
		set.Editable = false;
		if (set.NotEditableReason == null)
		{
			string text = (set.NotEditableReason = reason + " Use the Raw YAML tab to edit this file.");
		}
	}

	private static object? Get(IDictionary<object, object>? map, string key)
	{
		if (map == null || !map.TryGetValue(key, out object value))
		{
			return null;
		}
		return value;
	}

	private static void SetOrRemove(IDictionary<object, object> map, string key, object? value)
	{
		if (value == null)
		{
			map.Remove(key);
		}
		else
		{
			map[key] = value;
		}
	}

	private static void Validate(SubscriptionSet set)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Subscription subscription in set.Subscriptions)
		{
			if (string.IsNullOrWhiteSpace(subscription.Name))
			{
				throw new FormatException("Every subscription needs a name.");
			}
			if (subscription.Name.TrimStart().StartsWith('=') || subscription.Name.Trim() == "__preset__")
			{
				throw new FormatException("\"" + subscription.Name + "\" is not a valid subscription name.");
			}
			if (!hashSet.Add(subscription.Name.Trim()))
			{
				throw new FormatException("Duplicate subscription name \"" + subscription.Name.Trim() + "\" (it is also the show folder name).");
			}
			if (!Uri.TryCreate(subscription.Url.Trim(), UriKind.Absolute, out Uri result) || (result.Scheme != Uri.UriSchemeHttps && result.Scheme != Uri.UriSchemeHttp))
			{
				throw new FormatException($"\"{subscription.Name}\": URL must be an http(s) link, got \"{subscription.Url}\".");
			}
			if (result.AbsolutePath.StartsWith("/results", StringComparison.OrdinalIgnoreCase))
			{
				throw new FormatException("\"" + subscription.Name + "\": that is a search page; use the channel URL (https://www.youtube.com/@handle).");
			}
			if (string.IsNullOrWhiteSpace(subscription.Preset) || subscription.Preset.Trim() == "__preset__")
			{
				throw new FormatException("\"" + subscription.Name + "\": choose a preset.");
			}
		}
		int? maxFiles = set.MaxFiles;
		if (maxFiles.HasValue && maxFiles.GetValueOrDefault() <= 0)
		{
			throw new FormatException("Max videos per channel must be at least 1 (or empty for no limit).");
		}
	}
}
