using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CopyForge.Engine;

public sealed record DriveHealthInfo(string Health, string Operational, string MediaType, string BusType, bool Known)
{
	/// <summary>True when Windows reports anything other than Healthy/OK.</summary>
	public bool Problem => Known && (!Health.Equals("Healthy", StringComparison.OrdinalIgnoreCase) || (Operational.Length > 0 && !Operational.Equals("OK", StringComparison.OrdinalIgnoreCase)));

	public string Describe(string root)
	{
		if (!Known)
		{
			return root + " reports no health information (common for USB sticks and cards).";
		}
		return $"{root} {BusType} {MediaType}: health {Health}, status {Operational}.";
	}
}

/// <summary>Asks Windows (Storage Management, the same data as Get-PhysicalDisk) whether the disk behind a drive letter is healthy.
/// The drive letter reaches PowerShell in an environment variable, never in the command text. Best effort: any failure means "unknown".</summary>
public static class DriveHealth
{
	private static readonly Dictionary<string, DriveHealthInfo> Cache = new Dictionary<string, DriveHealthInfo>(StringComparer.OrdinalIgnoreCase);

	public static DriveHealthInfo Parse(string output)
	{
		string health = "", op = "", media = "", bus = "";
		foreach (string raw in output.Split('\n'))
		{
			string line = raw.Trim();
			int i = line.IndexOf('=');
			if (i <= 0)
			{
				continue;
			}
			string k = line.Substring(0, i).Trim();
			string v = line.Substring(i + 1).Trim();
			switch (k)
			{
			case "Health":
				health = v;
				break;
			case "Operational":
				op = v;
				break;
			case "Media":
				media = v;
				break;
			case "Bus":
				bus = v;
				break;
			}
		}
		return new DriveHealthInfo(health, op, media, bus, health.Length > 0);
	}

	public static DriveHealthInfo Check(string pathOnDrive, int timeoutMs = 12000)
	{
		DriveHealthInfo unknown = new DriveHealthInfo("", "", "", "", Known: false);
		if (!OperatingSystem.IsWindows())
		{
			return unknown;
		}
		string root = Path.GetPathRoot(pathOnDrive) ?? "";
		if (root.Length < 2 || !char.IsLetter(root[0]) || root[1] != ':')
		{
			return unknown;
		}
		string letter = char.ToUpperInvariant(root[0]).ToString();
		lock (Cache)
		{
			if (Cache.TryGetValue(letter, out DriveHealthInfo? hit))
			{
				return hit;
			}
		}
		DriveHealthInfo result = unknown;
		try
		{
			ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true,
				StandardOutputEncoding = Encoding.UTF8
			};
			psi.ArgumentList.Add("-NoProfile");
			psi.ArgumentList.Add("-NonInteractive");
			psi.ArgumentList.Add("-Command");
			psi.ArgumentList.Add("$d = Get-Partition -DriveLetter $env:CF_DRIVE -ErrorAction Stop | Get-Disk | Get-PhysicalDisk -ErrorAction Stop | Select-Object -First 1; if ($d) { 'Health=' + $d.HealthStatus; 'Operational=' + ($d.OperationalStatus -join ','); 'Media=' + $d.MediaType; 'Bus=' + $d.BusType }");
			psi.Environment["CF_DRIVE"] = letter;
			using Process p = Process.Start(psi)!;
			System.Threading.Tasks.Task<string> read = p.StandardOutput.ReadToEndAsync();
			if (!p.WaitForExit(timeoutMs))
			{
				try
				{
					p.Kill(entireProcessTree: true);
				}
				catch
				{
				}
				return unknown;
			}
			result = Parse(read.GetAwaiter().GetResult());
		}
		catch
		{
			result = unknown;
		}
		lock (Cache)
		{
			Cache[letter] = result;
		}
		return result;
	}
}
