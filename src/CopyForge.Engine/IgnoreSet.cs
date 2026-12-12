using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace CopyForge.Engine;

/// <summary>Per-folder ".cfignore" files, a small subset of the .gitignore idea: one pattern per line, # comments,
/// * and ? wildcards, a trailing / for folders only, and a / inside a pattern to anchor it to that folder.
/// "!" (re-include) is not supported; such lines are ignored. Patterns apply to the folder holding the file and everything below it.</summary>
public sealed class IgnoreSet
{
	public const string FileName = ".cfignore";

	private sealed record Rule(Regex Rx, bool Anchored, bool DirOnly);

	private sealed record Scope(string BaseDir, List<Rule> Rules);

	private readonly List<Scope> _scopes = new List<Scope>();

	public int Unsupported { get; private set; }

	public int RuleCount { get; private set; }

	public static List<string> ParseLines(string text)
	{
		List<string> list = new List<string>();
		foreach (string raw in text.Split('\n'))
		{
			string line = raw.Trim().TrimEnd('\r');
			if (line.Length > 0 && !line.StartsWith('#'))
			{
				list.Add(line);
			}
		}
		return list;
	}

	/// <summary>Reads <baseDir>\.cfignore if present. Returns the number of rules added (0 when there is no file).</summary>
	public int AddFrom(string baseDir)
	{
		string file = Path.Combine(baseDir, FileName);
		if (!File.Exists(file))
		{
			return 0;
		}
		string text;
		try
		{
			FileInfo fi = new FileInfo(file);
			if (fi.Length > 256 * 1024)
			{
				return 0;
			}
			text = File.ReadAllText(file);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return 0;
		}
		List<Rule> rules = new List<Rule>();
		foreach (string line in ParseLines(text))
		{
			if (line.StartsWith('!'))
			{
				Unsupported++;
				continue;
			}
			string p = line.Replace('\\', '/');
			bool dirOnly = p.EndsWith('/');
			p = p.TrimEnd('/');
			bool anchored = p.Contains('/');
			p = p.TrimStart('/');
			if (p.Length == 0)
			{
				continue;
			}
			string rx = Regex.Escape(p).Replace("\\*\\*/", "(.*/)?").Replace("\\*\\*", ".*").Replace("\\*", "[^/]*").Replace("\\?", "[^/]");
			rules.Add(new Rule(new Regex("^" + rx + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromMilliseconds(200)), anchored, dirOnly));
		}
		if (rules.Count == 0)
		{
			return 0;
		}
		_scopes.Add(new Scope(baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), rules));
		RuleCount += rules.Count;
		return rules.Count;
	}

	/// <summary>True when a .cfignore in the item's folder or any folder above it says to leave the item out.</summary>
	public bool IsIgnored(string fullPath, bool isDir)
	{
		if (_scopes.Count == 0)
		{
			return false;
		}
		string name = Path.GetFileName(fullPath);
		foreach (Scope s in _scopes)
		{
			if (fullPath.Length <= s.BaseDir.Length + 1 || !fullPath.StartsWith(s.BaseDir, StringComparison.OrdinalIgnoreCase) || (fullPath[s.BaseDir.Length] != Path.DirectorySeparatorChar && fullPath[s.BaseDir.Length] != Path.AltDirectorySeparatorChar))
			{
				continue;
			}
			string rel = fullPath.Substring(s.BaseDir.Length + 1).Replace('\\', '/');
			foreach (Rule r in s.Rules)
			{
				if (r.DirOnly && !isDir)
				{
					// a folder-only pattern also covers everything inside that folder, which the walk never enters
					continue;
				}
				bool hit;
				try
				{
					hit = r.Rx.IsMatch(r.Anchored ? rel : name);
				}
				catch (RegexMatchTimeoutException)
				{
					hit = false;
				}
				if (hit)
				{
					return true;
				}
			}
		}
		return false;
	}
}
