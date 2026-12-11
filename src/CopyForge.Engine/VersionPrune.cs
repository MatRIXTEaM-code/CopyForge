using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CopyForge.Engine;

/// <summary>Retention for the .cf_versions folder: removes old date_time folders by age and/or by how many to keep.</summary>
public static class VersionPrune
{
	public static (int Removed, long Bytes) Run(string versionsRoot, int keepDays, int keepCount, string keepStamp, Action<string>? log)
	{
		int removed = 0;
		long bytes = 0;
		if ((keepDays <= 0 && keepCount <= 0) || !Directory.Exists(versionsRoot))
		{
			return (0, 0);
		}
		List<(string Dir, DateTime When)> list = new List<(string, DateTime)>();
		foreach (string d in Directory.EnumerateDirectories(versionsRoot))
		{
			string name = Path.GetFileName(d);
			// only folders CopyForge made (yyyy-MM-dd_HHmmss); anything else is left alone
			if (DateTime.TryParseExact(name, "yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime when))
			{
				list.Add((d, when));
			}
		}
		list = list.OrderByDescending(x => x.When).ToList();
		DateTime cutoff = keepDays > 0 ? DateTime.Now.AddDays(-keepDays) : DateTime.MinValue;
		for (int i = 0; i < list.Count; i++)
		{
			(string dir, DateTime when) = list[i];
			if (string.Equals(Path.GetFileName(dir), keepStamp, StringComparison.Ordinal))
			{
				continue;
			}
			bool tooOld = keepDays > 0 && when < cutoff;
			bool tooMany = keepCount > 0 && i >= keepCount;
			if (!tooOld && !tooMany)
			{
				continue;
			}
			try
			{
				long size = 0;
				foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
				{
					try
					{
						size += new FileInfo(f).Length;
					}
					catch (IOException)
					{
					}
				}
				Directory.Delete(dir, recursive: true);
				removed++;
				bytes += size;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				log?.Invoke("Could not remove old version folder " + dir + ": " + ex.Message);
			}
		}
		if (removed > 0)
		{
			log?.Invoke($"Version clean-up: removed {removed} old version folder(s), freed {CloudFiles.Fmt(bytes)}.");
		}
		return (removed, bytes);
	}
}
