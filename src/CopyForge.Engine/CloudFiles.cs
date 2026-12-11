using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CopyForge.Engine;

/// <summary>What to do with OneDrive / SharePoint "online-only" placeholder files (the data is not on this PC).</summary>
public enum CloudMode
{
	/// <summary>Copy them; Windows downloads each one first (slow, uses disk space and bandwidth).</summary>
	Copy,
	/// <summary>Leave them out of the job and say how many were left out.</summary>
	Skip
}

public sealed record CloudScanResult(long Files, long Bytes, long Total, IReadOnlyList<string> Examples);

public static class CloudFiles
{
	private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;

	private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;

	/// <summary>True when the file is only a stub: opening it makes Windows download the contents.</summary>
	public static bool IsOnlineOnly(FileAttributes a)
	{
		return (a & (RecallOnOpen | RecallOnDataAccess | FileAttributes.Offline)) != 0;
	}

	/// <summary>Walks the sources (no following of links) and counts online-only placeholders. Changes nothing, downloads nothing.</summary>
	public static CloudScanResult Scan(IEnumerable<string> sources, CancellationToken ct, int maxExamples = 5)
	{
		long files = 0, bytes = 0, total = 0;
		List<string> examples = new List<string>();
		Stack<string> dirs = new Stack<string>();
		foreach (string s in sources)
		{
			if (File.Exists(s))
			{
				Count(new FileInfo(s));
			}
			else if (Directory.Exists(s))
			{
				dirs.Push(s);
			}
		}
		while (dirs.Count > 0)
		{
			ct.ThrowIfCancellationRequested();
			string d = dirs.Pop();
			try
			{
				foreach (FileSystemInfo item in new DirectoryInfo(d).EnumerateFileSystemInfos())
				{
					if (item is DirectoryInfo di)
					{
						// symlinks/junctions are not followed; OneDrive folders themselves are not links
						if (di.LinkTarget == null)
						{
							dirs.Push(di.FullName);
						}
					}
					else if (item is FileInfo fi)
					{
						Count(fi);
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}
		return new CloudScanResult(files, bytes, total, examples);

		void Count(FileInfo fi)
		{
			total++;
			if (IsOnlineOnly(fi.Attributes))
			{
				files++;
				try
				{
					bytes += fi.Length;
				}
				catch (IOException)
				{
				}
				if (examples.Count < maxExamples)
				{
					examples.Add(fi.FullName);
				}
			}
		}
	}

	public static string Describe(CloudScanResult r)
	{
		return $"{r.Files:N0} of {r.Total:N0} file(s) are online-only cloud placeholders ({Fmt(r.Bytes)}): the data is not on this PC.";
	}

	public static string Fmt(long b)
	{
		string[] u = { "B", "KB", "MB", "GB", "TB" };
		double v = b;
		int i = 0;
		while (v >= 1024 && i < u.Length - 1)
		{
			v /= 1024;
			i++;
		}
		return v.ToString(i == 0 ? "0" : "0.0") + " " + u[i];
	}
}
