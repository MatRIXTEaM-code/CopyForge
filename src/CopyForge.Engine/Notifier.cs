using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace CopyForge.Engine;

/// <summary>
/// Sends a one-line "job finished" message to a web address you choose (for example an ntfy.sh topic, which becomes a phone notification).
/// Only a short summary is sent (outcome, counts, size, time) - never file names or paths.
/// https:// is required, except for this PC and private-network addresses.
/// </summary>
public static class Notifier
{
	/// <summary>Null if the address may be used, otherwise the reason it may not.</summary>
	public static string? CheckUrl(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? u) || (u.Scheme != "https" && u.Scheme != "http"))
		{
			return "The notification address must start with https:// (or http:// for a server on your own network).";
		}
		if (u.Scheme == "http" && !IsPrivateHost(u.Host))
		{
			return "http:// is only allowed for this PC or private-network addresses; use https:// for anything on the internet.";
		}
		if (u.UserInfo.Length > 0)
		{
			return "Put no user name or password in the address.";
		}
		return null;
	}

	private static bool IsPrivateHost(string host)
	{
		if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (!IPAddress.TryParse(host, out IPAddress? ip))
		{
			return host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || !host.Contains('.');
		}
		if (IPAddress.IsLoopback(ip))
		{
			return true;
		}
		byte[] b = ip.GetAddressBytes();
		if (b.Length == 4)
		{
			return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
		}
		return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (b[0] & 0xFE) == 0xFC;
	}

	public static string Summary(string outcome, long files, long failed, long bytes, TimeSpan elapsed)
	{
		string size = bytes >= 1073741824L ? ((bytes / 1073741824.0).ToString("0.##") + " GB") : ((bytes / 1048576.0).ToString("0.#") + " MB");
		return outcome + ": " + files.ToString("N0") + " file(s), " + size + ", " + (int)elapsed.TotalMinutes + "m " + elapsed.Seconds + "s" + ((failed > 0) ? (", " + failed.ToString("N0") + " failed") : "");
	}

	/// <summary>Posts the message; never throws. Returns a short result line for the log.</summary>
	public static async Task<string> SendAsync(string url, string title, string body, bool failed)
	{
		string? why = CheckUrl(url);
		if (why != null)
		{
			return "Notification not sent: " + why;
		}
		try
		{
			using HttpClient http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };
			req.Headers.TryAddWithoutValidation("Title", title);
			req.Headers.TryAddWithoutValidation("Tags", failed ? "warning" : "white_check_mark");
			using HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false);
			return resp.IsSuccessStatusCode ? "Notification sent." : ("Notification failed: HTTP " + (int)resp.StatusCode);
		}
		catch (Exception ex)
		{
			return "Notification failed: " + ex.Message;
		}
	}
}
