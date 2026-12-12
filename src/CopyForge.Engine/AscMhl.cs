using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Hashing;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml.Linq;

namespace CopyForge.Engine;

public sealed record MhlResult(bool Ok, int Generation, int Files, string Message);

/// <summary>
/// Writes an ASC MHL v2.0 "seal" (the media hash list used on film sets and in Netflix delivery) into a folder:
/// ascmhl\NNNN_name_date.mhl plus ascmhl\ascmhl_chain.xml. Uses xxh128. Follows the same directory-hash rules as the
/// reference tool, and refuses to seal if files already sealed in an earlier generation have changed.
/// </summary>
public static class AscMhl
{
	/// <summary>Reads XML from a drive that may not be ours: DTDs are refused and nothing external is fetched.</summary>
	private static XDocument LoadXml(string path)
	{
		using System.Xml.XmlReader r = System.Xml.XmlReader.Create(path, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64L * 1024 * 1024 });
		return XDocument.Load(r);
	}

	public const string DirName = "ascmhl";

	private const string Ns = "urn:ASC:MHL:v2.0";

	private const string ChainNs = "urn:ASC:MHL:DIRECTORY:v2.0";

	private static readonly string[] IgnorePatterns = { ".DS_Store", "ascmhl", "ascmhl/", ".cf_versions/", ".cf_parity/", "cfmanifest.json", "cfmanifest.sig", "*.cfpart" };

	private static string Hex(byte[] b)
	{
		return Convert.ToHexString(b).ToLowerInvariant();
	}

	private static byte[] H(byte[] data)
	{
		return XxHash128.Hash(data);
	}

	private static byte[] HashFileBytes(string path)
	{
		XxHash128 h = new XxHash128();
		using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20, FileOptions.SequentialScan);
		h.Append(fs);
		return h.GetCurrentHash();
	}

	private static byte[] HashOfList(List<string> hexes)
	{
		if (hexes.Count == 0)
		{
			return H(Array.Empty<byte>());
		}
		hexes.Sort(StringComparer.Ordinal);
		XxHash128 h = new XxHash128();
		foreach (string s in hexes)
		{
			h.Append(Convert.FromHexString(s));
		}
		return h.GetCurrentHash();
	}

	private static bool Ignored(string name, bool isDir)
	{
		return name == ".DS_Store" || name == DirName || (isDir && (name == ".cf_versions" || name == ".cf_parity")) || (!isDir && (name == "cfmanifest.json" || name == "cfmanifest.sig" || name.EndsWith(".cfpart", StringComparison.OrdinalIgnoreCase)));
	}

	private sealed class Dir
	{
		public string Rel = "";
		public string Content = "";
		public string Structure = "";
		public DateTime Modified;
	}

	private static string Iso(DateTime utc, bool micro)
	{
		return utc.ToString(micro ? "yyyy-MM-dd'T'HH:mm:ss.ffffff'+00:00'" : "yyyy-MM-dd'T'HH:mm:ss'+00:00'", CultureInfo.InvariantCulture);
	}

	public static string C4(byte[] data)
	{
		const string charset = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
		byte[] sha = SHA512.HashData(data);
		BigInteger v = new BigInteger(sha, isUnsigned: true, isBigEndian: true);
		StringBuilder sb = new StringBuilder();
		while (v != 0)
		{
			sb.Insert(0, charset[(int)(v % 58)]);
			v /= 58;
		}
		return "c4" + sb.ToString().PadLeft(88, '1');
	}

	private static int LastGeneration(string mhlDir, out string? lastFile)
	{
		lastFile = null;
		string chain = Path.Combine(mhlDir, "ascmhl_chain.xml");
		if (!File.Exists(chain))
		{
			return 0;
		}
		XDocument d = LoadXml(chain);
		XNamespace n = ChainNs;
		XElement? last = d.Root?.Elements(n + "hashlist").OrderBy(e => (int)e.Attribute("sequencenr")!).LastOrDefault();
		if (last == null)
		{
			return 0;
		}
		lastFile = Path.Combine(mhlDir, (string)last.Element(n + "path")!);
		return (int)last.Attribute("sequencenr")!;
	}

	/// <summary>Seals <paramref name="root"/>. Nothing outside the "ascmhl" folder is changed.</summary>
	public static MhlResult Write(string root, string toolVersion, Action<string>? log, CancellationToken ct)
	{
		root = Path.GetFullPath(root);
		if (!Directory.Exists(root))
		{
			return new MhlResult(false, 0, 0, "Folder not found: " + root);
		}
		string mhlDir = Path.Combine(root, DirName);
		int prevGen = LastGeneration(mhlDir, out string? prevFile);
		Dictionary<string, string> previous = new Dictionary<string, string>(StringComparer.Ordinal);
		if (prevFile != null)
		{
			if (!File.Exists(prevFile))
			{
				return new MhlResult(false, prevGen, 0, "The ascmhl history is damaged (missing " + Path.GetFileName(prevFile) + "); nothing written.");
			}
			XNamespace n = Ns;
			foreach (XElement h in LoadXml(prevFile).Root!.Element(n + "hashes")!.Elements(n + "hash"))
			{
				XElement? x = h.Element(n + "xxh128");
				if (x == null)
				{
					return new MhlResult(false, prevGen, 0, "The earlier seal uses a different hash type; CopyForge only extends xxh128 seals. Nothing written.");
				}
				previous[(string)h.Element(n + "path")!] = x.Value.Trim();
			}
		}
		List<(string Rel, long Size, DateTime Mod, string Hash)> files = new List<(string, long, DateTime, string)>();
		List<Dir> dirs = new List<Dir>();
		DateTime now = DateTime.UtcNow;
		(string content, string structure) Walk(string abs, string rel)
		{
			ct.ThrowIfCancellationRequested();
			List<string> contents = new List<string>();
			List<string> structs = new List<string>();
			foreach (FileSystemInfo item in new DirectoryInfo(abs).EnumerateFileSystemInfos().OrderBy(i => i.Name, StringComparer.Ordinal))
			{
				string childRel = rel.Length == 0 ? item.Name : rel + "/" + item.Name;
				if (item is DirectoryInfo di)
				{
					if (Ignored(di.Name, true) || di.LinkTarget != null)
					{
						continue;
					}
					(string c, string s) = Walk(di.FullName, childRel);
					dirs.Add(new Dir { Rel = childRel, Content = c, Structure = s, Modified = di.LastWriteTimeUtc });
					contents.Add(c);
					structs.Add(Hex(H(Encoding.UTF8.GetBytes(di.Name).Concat(Convert.FromHexString(s)).ToArray())));
				}
				else if (item is FileInfo fi)
				{
					if (Ignored(fi.Name, false))
					{
						continue;
					}
					string hh = Hex(HashFileBytes(fi.FullName));
					files.Add((childRel, fi.Length, fi.LastWriteTimeUtc, hh));
					contents.Add(hh);
					structs.Add(Hex(H(Encoding.UTF8.GetBytes(fi.Name).Concat(Convert.FromHexString(hh)).ToArray())));
				}
			}
			return (Hex(HashOfList(contents)), Hex(HashOfList(structs)));
		}
		(string rootContent, string rootStructure) = Walk(root, "");
		foreach ((string rel, _, _, string hash) in files)
		{
			if (previous.TryGetValue(rel, out string? old) && !string.Equals(old, hash, StringComparison.OrdinalIgnoreCase))
			{
				return new MhlResult(false, prevGen, files.Count, "File changed since it was sealed in generation " + prevGen + ": " + rel + ". Nothing written.");
			}
		}
		foreach (string gone in previous.Keys.Where(k => !files.Any(f => f.Rel == k)))
		{
			return new MhlResult(false, prevGen, files.Count, "File sealed earlier is now missing: " + gone + ". Nothing written.");
		}
		int gen = prevGen + 1;
		XNamespace ns = Ns;
		string hostname = Environment.MachineName;
		XElement hashes = new XElement(ns + "hashes");
		// the reference tool lists files in directory walk order; any order is valid, we use sorted paths
		foreach ((string rel, long size, DateTime mod, string hash) in files.OrderBy(f => f.Rel, StringComparer.Ordinal))
		{
			string action = previous.ContainsKey(rel) ? "verified" : "original";
			hashes.Add(new XElement(ns + "hash",
				new XElement(ns + "path", new XAttribute("size", size), new XAttribute("lastmodificationdate", Iso(mod, false)), rel),
				new XElement(ns + "xxh128", new XAttribute("action", action), new XAttribute("hashdate", Iso(now, true)), hash)));
		}
		foreach (Dir d in dirs.OrderBy(x => x.Rel, StringComparer.Ordinal))
		{
			hashes.Add(new XElement(ns + "directoryhash",
				new XElement(ns + "path", new XAttribute("lastmodificationdate", Iso(d.Modified, false)), d.Rel),
				new XElement(ns + "content", new XElement(ns + "xxh128", new XAttribute("hashdate", Iso(now, true)), d.Content)),
				new XElement(ns + "structure", new XElement(ns + "xxh128", new XAttribute("hashdate", Iso(now, true)), d.Structure))));
		}
		XElement doc = new XElement(ns + "hashlist", new XAttribute("version", "2.0"),
			new XElement(ns + "creatorinfo",
				new XElement(ns + "creationdate", Iso(now, false)),
				new XElement(ns + "hostname", hostname),
				new XElement(ns + "tool", new XAttribute("version", toolVersion), "CopyForge")),
			new XElement(ns + "processinfo",
				new XElement(ns + "process", "in-place"),
				new XElement(ns + "roothash",
					new XElement(ns + "content", new XElement(ns + "xxh128", new XAttribute("hashdate", Iso(now, true)), rootContent)),
					new XElement(ns + "structure", new XElement(ns + "xxh128", new XAttribute("hashdate", Iso(now, true)), rootStructure))),
				new XElement(ns + "ignore", IgnorePatterns.Select(p => new XElement(ns + "pattern", p)))),
			hashes);
		Directory.CreateDirectory(mhlDir);
		string rootName = new DirectoryInfo(root).Name;
		if (string.IsNullOrEmpty(rootName) || rootName.Contains(':') || rootName.Contains('\\'))
		{
			rootName = "root";
		}
		string fileName = $"{gen:0000}_{rootName}_{now:yyyy-MM-dd_HHmmss}Z.mhl";
		string full = Path.Combine(mhlDir, fileName);
		File.WriteAllText(full, new XDocument(new XDeclaration("1.0", "UTF-8", null), doc).ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
		// the chain file refers to the .mhl by its C4 id
		string c4 = C4(File.ReadAllBytes(full));
		string chainPath = Path.Combine(mhlDir, "ascmhl_chain.xml");
		XNamespace cn = ChainNs;
		XDocument chain = File.Exists(chainPath) ? LoadXml(chainPath) : new XDocument(new XDeclaration("1.0", "UTF-8", null), new XElement(cn + "ascmhldirectory"));
		chain.Root!.Add(new XElement(cn + "hashlist", new XAttribute("sequencenr", gen), new XElement(cn + "path", fileName), new XElement(cn + "c4", c4)));
		File.WriteAllText(chainPath, chain.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
		string msg = $"ASC MHL seal written: generation {gen}, {files.Count:N0} file(s), ascmhl\\{fileName}";
		log?.Invoke(msg);
		return new MhlResult(true, gen, files.Count, msg);
	}
}
