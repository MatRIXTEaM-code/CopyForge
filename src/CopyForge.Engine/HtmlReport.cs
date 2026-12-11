using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace CopyForge.Engine;

/// <summary>One-page "copy evidence" report (HTML, prints to PDF from any browser): who, when, what, how it was verified, errors, and per-file SHA-256 when the destination holds a manifest.</summary>
public static class HtmlReport
{
	private static string E(string? s)
	{
		return WebUtility.HtmlEncode(s ?? "");
	}

	public static string Build(HistoryEntry e, bool includeFiles, int maxFiles = 5000)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>CopyForge job report</title><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
		sb.Append("<style>body{font:14px/1.45 Segoe UI,Arial,sans-serif;margin:32px auto;max-width:960px;color:#1b2430}h1{font-size:22px;margin:0 0 4px}h2{font-size:15px;margin:26px 0 8px;border-bottom:1px solid #c9d3df;padding-bottom:4px}table{border-collapse:collapse;width:100%}td,th{padding:4px 8px;text-align:left;vertical-align:top;border-bottom:1px solid #e6ebf1}th{width:200px;color:#51606f;font-weight:600}.ok{color:#17803d;font-weight:700}.bad{color:#b42318;font-weight:700}.mono{font-family:Consolas,monospace;font-size:12px;word-break:break-all}.small{color:#6b7886;font-size:12px}@media print{body{margin:12mm}}</style></head><body>");
		string outcome = e.Cancelled ? "CANCELLED" : (e.FilesFailed > 0 || e.Problem.Length > 0 || !e.Finished) ? "FINISHED WITH ERRORS" : "COMPLETED WITHOUT ERRORS";
		bool good = outcome.StartsWith("COMPLETED");
		sb.Append("<h1>CopyForge job report</h1><div class=\"small\">Generated ").Append(E(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))).Append(" by ").Append(E(Environment.UserName)).Append(" on ").Append(E(Environment.MachineName)).Append("</div>");
		sb.Append("<h2>Result</h2><table>");
		void Row(string k, string v, string? cls = null)
		{
			sb.Append("<tr><th>").Append(E(k)).Append("</th><td").Append(cls == null ? "" : " class=\"" + cls + "\"").Append('>').Append(E(v)).Append("</td></tr>");
		}
		Row("Outcome", outcome, good ? "ok" : "bad");
		Row("Started", e.Started.ToString("yyyy-MM-dd HH:mm:ss"));
		Row("Duration", TimeSpan.FromSeconds(e.ElapsedSeconds).ToString(@"hh\:mm\:ss"));
		Row("Mode", e.Mode);
		Row("Files copied", e.FilesProcessed.ToString("N0"));
		Row("Files skipped (already identical)", e.FilesSkipped.ToString("N0"));
		Row("Files deleted", e.FilesDeleted.ToString("N0"));
		Row("Files failed", e.FilesFailed.ToString("N0"), e.FilesFailed > 0 ? "bad" : null);
		Row("Data transferred", CloudFiles.Fmt(e.Bytes) + " (" + e.Bytes.ToString("N0") + " bytes)");
		Row("Verification", e.Verify ? "Every file re-read from the destination and compared (" + (e.VerifyAlgo.Length > 0 ? e.VerifyAlgo : "xxHash3") + ")" : "Not verified (size and time only)", e.Verify ? "ok" : null);
		sb.Append("</table><h2>Where</h2><table>");
		foreach (string s in e.Sources.Count > 0 ? e.Sources : new List<string> { e.Source })
		{
			Row("Source", s);
		}
		Row("Destination", e.Destination);
		foreach (string d in e.ExtraDestinations)
		{
			Row("Also copied to", d);
		}
		sb.Append("</table>");
		if (e.Errors.Count > 0 || e.Problem.Length > 0)
		{
			sb.Append("<h2>Errors</h2><ul>");
			if (e.Problem.Length > 0)
			{
				sb.Append("<li class=\"bad\">").Append(E(e.Problem)).Append("</li>");
			}
			foreach (string er in e.Errors.Take(200))
			{
				sb.Append("<li>").Append(E(er)).Append("</li>");
			}
			if (e.Errors.Count > 200)
			{
				sb.Append("<li class=\"small\">... and ").Append(e.Errors.Count - 200).Append(" more (see the job log)</li>");
			}
			sb.Append("</ul>");
		}
		if (includeFiles && e.Destination.Length > 0 && Directory.Exists(e.Destination))
		{
			ManifestDoc? m = null;
			try
			{
				m = Manifest.Load(e.Destination);
			}
			catch
			{
			}
			sb.Append("<h2>File fingerprints</h2>");
			if (m == null || m.Entries.Count == 0)
			{
				sb.Append("<p class=\"small\">No cfmanifest.json in the destination. Run the job with the manifest option to include a SHA-256 of every file here.</p>");
			}
			else
			{
				sb.Append("<p class=\"small\">From cfmanifest.json in the destination (created ").Append(E(m.CreatedUtc)).Append(m.PublicKey != null ? ", signed" : ", not signed").Append("). Re-check any time with: cfcopy audit.</p><table><tr><th style=\"width:auto\">File</th><th style=\"width:110px\">Size</th><th>SHA-256</th></tr>");
				foreach (ManifestEntry me in m.Entries.OrderBy(x => x.P, StringComparer.Ordinal).Take(maxFiles))
				{
					sb.Append("<tr><td class=\"mono\">").Append(E(me.P)).Append("</td><td>").Append(me.S.ToString("N0")).Append("</td><td class=\"mono\">").Append(E(me.H)).Append("</td></tr>");
				}
				sb.Append("</table>");
				if (m.Entries.Count > maxFiles)
				{
					sb.Append("<p class=\"small\">First ").Append(maxFiles.ToString("N0")).Append(" of ").Append(m.Entries.Count.ToString("N0")).Append(" files shown.</p>");
				}
			}
		}
		sb.Append("<p class=\"small\" style=\"margin-top:28px\">This report states what CopyForge recorded when the job ran. It is not a signed document.</p></body></html>");
		return sb.ToString();
	}

	public static void Write(string path, HistoryEntry e, bool includeFiles)
	{
		File.WriteAllText(path, Build(e, includeFiles), new UTF8Encoding(false));
	}
}
