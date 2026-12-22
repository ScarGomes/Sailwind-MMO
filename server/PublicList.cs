using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace SailwindMP.Server;

internal static class PublicList
{
	private sealed class Entry
	{
		public string Name;

		public string Host;

		public int Port;

		public int Players;

		public int Max;

		public long Seen;
	}

	public static bool Public;

	public static string PublicName = "";

	public static string RegistryUrl = "";

	public static bool RunRegistry;

	public static int RegistryPort = 7778;

	public static string PublicHost = "";

	private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();

	private static readonly Dictionary<string, long> lastCall = new Dictionary<string, long>();

	private static readonly object gate = new object();

	private static HttpListener listener;

	private static readonly HttpClient http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(6L)
	};

	private const long ExpireMs = 100000L;

	private const int MaxEntries = 300;

	private static string Clean(string s, int max)
	{
		if (s == null)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in s)
		{
			if (c != '|' && c != '#' && !char.IsControl(c))
			{
				stringBuilder.Append(c);
				if (stringBuilder.Length >= max)
				{
					break;
				}
			}
		}
		return stringBuilder.ToString().Trim();
	}

	public static void Heartbeat(int gamePort, string fallbackName, int players, int max, int proto)
	{
		if (!Public || string.IsNullOrWhiteSpace(RegistryUrl))
		{
			return;
		}
		string stringToEscape = (string.IsNullOrWhiteSpace(PublicName) ? fallbackName : PublicName);
		string url = RegistryUrl.TrimEnd('/') + (RegistryUrl.Contains("?") ? "&" : "?") + "name=" + Uri.EscapeDataString(stringToEscape) + "&port=" + gamePort + "&players=" + players + "&max=" + max + "&proto=" + proto;
		Task.Run(async delegate
		{
			try
			{
				using HttpResponseMessage httpResponseMessage = await http.GetAsync(url).ConfigureAwait(continueOnCapturedContext: false);
				if (!httpResponseMessage.IsSuccessStatusCode)
				{
					Console.WriteLine("[public] Registry answered " + (int)httpResponseMessage.StatusCode);
				}
			}
			catch (Exception ex)
			{
				Console.WriteLine("[public] Could not reach the registry: " + ex.Message);
			}
		});
	}

	public static void StartRegistry()
	{
		if (!RunRegistry || listener != null)
		{
			return;
		}
		try
		{
			listener = new HttpListener();
			listener.Prefixes.Add("http://+:" + RegistryPort + "/");
			try
			{
				listener.Start();
			}
			catch
			{
				listener = new HttpListener();
				listener.Prefixes.Add("http://localhost:" + RegistryPort + "/");
				listener.Start();
				Console.WriteLine("[public] WARNING: registry listening on localhost only (run as administrator / add a URL ACL to accept outside requests).");
			}
			Thread thread = new Thread(RegistryLoop);
			thread.IsBackground = true;
			thread.Name = "registry";
			thread.Start();
			Console.WriteLine("[public] Server list registry running on port " + RegistryPort + " (TCP). Open this port in the firewall. List: http://<this-ip>:" + RegistryPort + "/servers");
		}
		catch (Exception ex)
		{
			Console.WriteLine("[public] Could not start the registry: " + ex.Message);
			listener = null;
		}
	}

	private static void RegistryLoop()
	{
		while (listener != null && listener.IsListening)
		{
			HttpListenerContext context;
			try
			{
				context = listener.GetContext();
			}
			catch
			{
				break;
			}
			try
			{
				Handle(context);
			}
			catch
			{
				try
				{
					context.Response.StatusCode = 500;
					context.Response.Close();
				}
				catch
				{
				}
			}
		}
	}

	private static void Handle(HttpListenerContext ctx)
	{
		string text = ctx.Request.Url.AbsolutePath.TrimEnd('/').ToLowerInvariant();
		int statusCode = 200;
		IPAddress iPAddress = ctx.Request.RemoteEndPoint.Address;
		if (iPAddress.IsIPv4MappedToIPv6)
		{
			iPAddress = iPAddress.MapToIPv4();
		}
		// Behind the HTTPS reverse proxy every request arrives from loopback; the proxy puts the real
		// client address last in X-Forwarded-For. The header is ignored for direct (non-loopback) requests.
		string forwarded = ctx.Request.Headers["X-Forwarded-For"];
		if (IPAddress.IsLoopback(iPAddress) && !string.IsNullOrWhiteSpace(forwarded))
		{
			string[] hops = forwarded.Split(',');
			if (!IPAddress.TryParse(hops[hops.Length - 1].Trim(), out IPAddress real))
			{
				ctx.Response.StatusCode = 400;
				ctx.Response.Close();
				return;
			}
			iPAddress = real.IsIPv4MappedToIPv6 ? real.MapToIPv4() : real;
		}
		string text2 = iPAddress.ToString();
		long tickCount = Environment.TickCount64;
		string s;
		lock (gate)
		{
			List<string> list = null;
			foreach (KeyValuePair<string, Entry> entry in entries)
			{
				if (tickCount - entry.Value.Seen > 100000)
				{
					(list ?? (list = new List<string>())).Add(entry.Key);
				}
			}
			if (list != null)
			{
				foreach (string item in list)
				{
					entries.Remove(item);
				}
			}
			if (text == "/servers")
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.AppendLine("# Sailwind \"MMO\" public servers");
				foreach (Entry value2 in entries.Values)
				{
					stringBuilder.AppendLine(value2.Name + " (" + value2.Players + "/" + value2.Max + ") | " + value2.Host + ":" + value2.Port);
				}
				s = stringBuilder.ToString();
			}
			else if (text == "/register")
			{
				lastCall.TryGetValue(text2, out var value);
				if (tickCount - value < 5000)
				{
					statusCode = 429;
					s = "slow down";
				}
				else
				{
					lastCall[text2] = tickCount;
					NameValueCollection nameValueCollection = HttpUtility.ParseQueryString(ctx.Request.Url.Query);
					string text3 = text2;
					if (IPAddress.IsLoopback(iPAddress))
					{
						text3 = PublicHost;
					}
					int result;
					if (string.IsNullOrWhiteSpace(text3))
					{
						statusCode = 400;
						s = "host unknown (set PublicHost for local registration)";
					}
					else if (!int.TryParse(nameValueCollection["port"], out result) || result < 1 || result > 65535)
					{
						statusCode = 400;
						s = "bad port";
					}
					else
					{
						int.TryParse(nameValueCollection["players"], out var result2);
						int.TryParse(nameValueCollection["max"], out var result3);
						int.TryParse(nameValueCollection["proto"], out var _);
						string text4 = Clean(nameValueCollection["name"], 40);
						if (text4.Length == 0)
						{
							text4 = "Sailwind server";
						}
						string text5 = text3 + ":" + result;
						if (!entries.ContainsKey(text5) && entries.Count >= 300)
						{
							statusCode = 503;
							s = "list full";
						}
						else
						{
							bool num = !entries.ContainsKey(text5);
							entries[text5] = new Entry
							{
								Name = text4,
								Host = text3,
								Port = result,
								Players = Math.Max(0, result2),
								Max = Math.Max(0, result3),
								Seen = tickCount
							};
							if (num)
							{
								Console.WriteLine("[public] Server listed: " + text4 + " @ " + text5);
							}
							s = "ok";
						}
					}
				}
			}
			else
			{
				statusCode = 404;
				s = "not found";
			}
			if (lastCall.Count > 2000)
			{
				lastCall.Clear();
			}
		}
		byte[] bytes = Encoding.UTF8.GetBytes(s);
		ctx.Response.StatusCode = statusCode;
		ctx.Response.ContentType = "text/plain; charset=utf-8";
		ctx.Response.ContentLength64 = bytes.Length;
		ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
		ctx.Response.Close();
	}
}
