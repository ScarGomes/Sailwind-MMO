using System.Threading.Tasks;
using System.Text.Json;
using System.Security.Cryptography;
using System.Net.Http;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using Steamworks;

namespace SailwindMP.Server;

internal class Program
{
	private sealed class PendingAuthEntry
	{
		public ConnectionRequest Req;

		public int Id;

		public string Name;

		public string BoatSig;

		public long Deadline;
	}

	private const int ProtocolVersion = 16;

	private static string ServerName = "Sailwind \"MMO\" Server";

	private static int Port = 7777;
	private static int SteamQueryPort = 27016;

	private static int MaxPlayers = 64;

	public const int MaxSlots = 256;

	private static float FarRelayDistance = 8000f;

	private static float NearDistance = 2500f;

	private static int MidIntervalMs = 100;

	private static int FarIntervalMs = 250;

	private static int StatsIntervalSec = 0;

	private const int MaxStatePacket = 700;

	private static readonly List<PlayerSession> Players = new List<PlayerSession>();

	private static readonly bool[] SlotUsed = new bool[256];

	private static long statBytesSentPrev;

	private static long statBytesRecvPrev;

	private static long statPktRecvPrev;

	private static long statPktSentPrev;

	private static long statLastMs;

	private static TimeSpan statCpuPrev = TimeSpan.Zero;

	private static long statFwdPackets;

	private static long statFwdPrev;

	private static long joinCounter;

	private static long cntOutBytes;

	private static long cntOutPkts;

	private static long cntInBytes;

	private static long cntInPkts;

	private static readonly HashSet<ulong> AdminSteamIds = new HashSet<ulong>();

	private static readonly Dictionary<int, Queue<long>> ChatTimes = new Dictionary<int, Queue<long>>();

	private static readonly HashSet<ulong> BannedSteamIds = new HashSet<ulong>();

	private static readonly Dictionary<int, PlayerSession> SessionsByPeer = new Dictionary<int, PlayerSession>();

	private static readonly Dictionary<int, PlayerSession> SessionsById = new Dictionary<int, PlayerSession>();

	private static int WorldAuthorityPeerId = -1;

	// Server-owned world clock. The first player only seeds it; after that the server keeps the time.
	private static bool ClockSeeded;

	private static double ClockTotalHours;

	private static float ClockTimescale;

	private const int MaxPacketsPerSecond = 400;

	private static bool TestCommands;

	private static long ClockLastMs;

	private static long ClockSeedMs;

	private static long ClockLastSendMs;

	private static readonly NetDataWriter Writer = new NetDataWriter();

	private static readonly ConcurrentQueue<Action> MainThreadQueue = new ConcurrentQueue<Action>();

	private static readonly Dictionary<ulong, PendingAuthEntry> PendingAuth = new Dictionary<ulong, PendingAuthEntry>();

	private const bool RequireSteamAuth = true;

	private static bool WelcomeEnabled = true;

	private static string WelcomeMessage = "";

	private static readonly List<KeyValuePair<PlayerSession, long>> PendingWelcome = new List<KeyValuePair<PlayerSession, long>>();

	private static NetManager NetRef;

	private static string SanitizeChat(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in s)
		{
			if (c >= ' ' && c != '<' && c != '>')
			{
				stringBuilder.Append(c);
				if (stringBuilder.Length >= 200)
				{
					break;
				}
			}
		}
		return stringBuilder.ToString().Trim();
	}

	private static bool ChatAllowed(PlayerSession s)
	{
		if (!ChatTimes.TryGetValue(s.Id, out var value))
		{
			value = new Queue<long>();
			ChatTimes[s.Id] = value;
		}
		long tickCount = Environment.TickCount64;
		while (value.Count > 0 && tickCount - value.Peek() > 6000)
		{
			value.Dequeue();
		}
		if (value.Count >= 5)
		{
			return false;
		}
		value.Enqueue(tickCount);
		return true;
	}

	private static string AuthReason(EBeginAuthSessionResult r)
	{
		return r switch
		{
			EBeginAuthSessionResult.k_EBeginAuthSessionResultInvalidTicket => "invalid ticket", 
			EBeginAuthSessionResult.k_EBeginAuthSessionResultDuplicateRequest => "duplicate request", 
			EBeginAuthSessionResult.k_EBeginAuthSessionResultInvalidVersion => "invalid version", 
			EBeginAuthSessionResult.k_EBeginAuthSessionResultGameMismatch => "ticket is for another game", 
			EBeginAuthSessionResult.k_EBeginAuthSessionResultExpiredTicket => "expired ticket", 
			_ => r.ToString(), 
		};
	}

	private static string AuthResponseReason(EAuthSessionResponse r)
	{
		return r switch
		{
			EAuthSessionResponse.k_EAuthSessionResponseNoLicenseOrExpired => "you do not own Sailwind", 
			EAuthSessionResponse.k_EAuthSessionResponseVACBanned => "VAC banned", 
			EAuthSessionResponse.k_EAuthSessionResponseLoggedInElseWhere => "logged in elsewhere", 
			EAuthSessionResponse.k_EAuthSessionResponseUserNotConnectedToSteam => "Steam is offline", 
			EAuthSessionResponse.k_EAuthSessionResponseAuthTicketCanceled => "ticket canceled", 
			EAuthSessionResponse.k_EAuthSessionResponseAuthTicketInvalidAlreadyUsed => "ticket already used", 
			EAuthSessionResponse.k_EAuthSessionResponseAuthTicketInvalid => "invalid ticket", 
			EAuthSessionResponse.k_EAuthSessionResponsePublisherIssuedBan => "banned by the publisher", 
			_ => r.ToString(), 
		};
	}

	private static void OnSteamAuthResult(ulong steamId, EAuthSessionResponse resp, ulong ownerId)
	{
		if (!PendingAuth.TryGetValue(steamId, out var value))
		{
			if (resp == EAuthSessionResponse.k_EAuthSessionResponseOK)
			{
				return;
			}
			PlayerSession[] array = Players.ToArray();
			foreach (PlayerSession playerSession in array)
			{
				if (playerSession.SteamId == steamId)
				{
					Console.WriteLine("[steam] Session revoked for " + playerSession.Name + ": " + resp);
					playerSession.Peer.Disconnect();
				}
			}
			return;
		}
		PendingAuth.Remove(steamId);
		if (resp != EAuthSessionResponse.k_EAuthSessionResponseOK)
		{
			Reject(value.Req, "Steam authentication failed (" + AuthResponseReason(resp) + ").");
			SteamAuth.End(steamId);
			Console.WriteLine("[BLOCKED] " + value.Name + " (" + steamId + "): " + resp);
		}
		else if (SteamAuth.DefinitelyNoLicense(steamId))
		{
			Reject(value.Req, "Steam authentication failed (you do not own Sailwind).");
			SteamAuth.End(steamId);
			Console.WriteLine("[BLOCKED] " + value.Name + " (" + steamId + "): no license for Sailwind");
		}
		else
		{
			if (ownerId != 0L && ownerId != steamId)
			{
				Console.WriteLine("[steam] " + value.Name + " is playing a family-shared copy (owner " + ownerId + ")");
			}
			AcceptWithSteamName(NetRef, value.Req, value.Id, value.Name, value.BoatSig, steamId);
		}
	}

	private static void SweepPendingAuth()
	{
		if (PendingAuth.Count == 0)
		{
			return;
		}
		long tickCount = Environment.TickCount64;
		List<ulong> list = null;
		foreach (KeyValuePair<ulong, PendingAuthEntry> item in PendingAuth)
		{
			if (tickCount > item.Value.Deadline)
			{
				(list ?? (list = new List<ulong>())).Add(item.Key);
			}
		}
		if (list == null)
		{
			return;
		}
		foreach (ulong item2 in list)
		{
			PendingAuthEntry pendingAuthEntry = PendingAuth[item2];
			PendingAuth.Remove(item2);
			Reject(pendingAuthEntry.Req, "Steam authentication timed out. Try again.");
			SteamAuth.End(item2);
			Console.WriteLine("[BLOCKED] " + pendingAuthEntry.Name + " (" + item2 + "): Steam did not answer in time");
		}
	}

	private static bool IsLocalAddress(IPAddress a)
	{
		try
		{
			if (a == null)
			{
				return false;
			}
			if (a.IsIPv4MappedToIPv6)
			{
				a = a.MapToIPv4();
			}
			if (IPAddress.IsLoopback(a))
			{
				return true;
			}
			NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
			for (int i = 0; i < allNetworkInterfaces.Length; i++)
			{
				foreach (UnicastIPAddressInformation unicastAddress in allNetworkInterfaces[i].GetIPProperties().UnicastAddresses)
				{
					if (unicastAddress.Address.Equals(a))
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static readonly RSACryptoServiceProvider ServerKey = LoadServerKey();

	private static readonly ConditionalWeakTable<ConnectionRequest, SecureChannel> RequestChannels = new ConditionalWeakTable<ConnectionRequest, SecureChannel>();

	private static readonly Dictionary<NetPeer, SecureChannel> Channels = new Dictionary<NetPeer, SecureChannel>();

	private static readonly ConcurrentQueue<Action> SteamNameResults = new ConcurrentQueue<Action>();

	private static readonly HashSet<ulong> ResolvingNames = new HashSet<ulong>();

	private static readonly HttpClient SteamWeb = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };

	private static string SteamWebApiKey = "";

	// Keep server_key.xml private and keep it across updates: clients remember it
	private static RSACryptoServiceProvider LoadServerKey()
	{
		RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048);
		if (File.Exists(Path.Combine(AppContext.BaseDirectory, "server_key.xml")))
		{
			rsa.FromXmlString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "server_key.xml")));
		}
		else
		{
			File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "server_key.xml"), rsa.ToXmlString(true));
		}
		return rsa;
	}

	internal static void Send(NetPeer peer, NetDataWriter w, DeliveryMethod method)
	{
		if (Channels.TryGetValue(peer, out var channel))
		{
			peer.Send(channel.Seal(w.CopyData(), method != DeliveryMethod.Unreliable), method);
		}
	}

	private static void SendAll(NetDataWriter w, DeliveryMethod method, NetPeer except = null)
	{
		foreach (NetPeer peer in Channels.Keys)
		{
			if (peer != except && peer.ConnectionState == ConnectionState.Connected)
			{
				Send(peer, w, method);
			}
		}
	}

	private static bool OpenRequest(ConnectionRequest req)
	{
		byte[] secret = ServerKey.Decrypt(req.Data.GetBytesWithLength(), true);
		SecureChannel channel = new SecureChannel(secret, true);
		byte[] plain = channel.Open(req.Data.GetRemainingBytes());
		if (plain == null)
		{
			return false;
		}
		RequestChannels.AddOrUpdate(req, channel);
		req.Data.SetSource(plain);
		return true;
	}

	// With an API key the name comes from Steam, never from the client
	private static void AcceptWithSteamName(NetManager net, ConnectionRequest req, int id, string name, string boatSig, ulong steamId)
	{
		if (SteamWebApiKey.Length == 0)
		{
			AcceptPlayer(net, req, id, name, boatSig, steamId);
			return;
		}
		ResolvingNames.Add(steamId);
		string url = "https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key=" + Uri.EscapeDataString(SteamWebApiKey) + "&steamids=" + steamId;
		Task.Run(async () =>
		{
			string official = "Sailor " + (steamId % 10000);
			try
			{
				using JsonDocument json = JsonDocument.Parse(await SteamWeb.GetStringAsync(url));
				official = json.RootElement.GetProperty("response").GetProperty("players")[0].GetProperty("personaname").GetString();
			}
			catch (Exception ex)
			{
				Console.WriteLine("[steam] Could not get the player name (" + ex.GetType().Name + ").");
			}
			SteamNameResults.Enqueue(() =>
			{
				ResolvingNames.Remove(steamId);
				AcceptPlayer(net, req, id, official, boatSig, steamId);
			});
		});
	}

	private static void AcceptPlayer(NetManager net, ConnectionRequest req, int id, string name, string boatSig, ulong steamId)
	{
		try
		{
			if (id <= 0 || SessionsById.ContainsKey(id))
			{
				Reject(req, "Invalid or duplicate session ID. Try again.");
				return;
			}
			if (name != null && name.Length > 32)
			{
				name = name.Substring(0, 32);
			}
			if (boatSig != null && boatSig.Length > 4096)
			{
				boatSig = "";
			}
			if (steamId != 0 && BannedSteamIds.Contains(steamId))
			{
				Reject(req, "You are banned from this server.");
				return;
			}
			NetPeer netPeer = req.Accept();
			if (netPeer != null)
			{
				if (RequestChannels.TryGetValue(req, out var channel))
				{
					Channels[netPeer] = channel;
				}
				bool flag = steamId != 0 && AdminSteamIds.Contains(steamId);
				PlayerSession playerSession = new PlayerSession
				{
					Peer = netPeer,
					Id = id,
					SteamId = steamId,
					Name = UniqueName(string.IsNullOrWhiteSpace(name) ? ("Sailor " + id) : SanitizeChat(name)),
					BoatSig = (boatSig ?? ""),
					IsAdmin = flag
				};
				playerSession.Slot = AllocSlot();
				playerSession.JoinSeq = ++joinCounter;
				SessionsByPeer[netPeer.Id] = playerSession;
				SessionsById[id] = playerSession;
				Players.Add(playerSession);
				Console.WriteLine($"[+] Connected: {playerSession.Name} | SteamID: {steamId} | ADM: {flag} ({SessionsByPeer.Count}/{MaxPlayers})");
				if (WelcomeEnabled && !string.IsNullOrWhiteSpace(WelcomeMessage))
				{
					PendingWelcome.Add(new KeyValuePair<PlayerSession, long>(playerSession, Environment.TickCount64 + 2000));
				}
				SendAllMetaTo(net, playerSession);
				BroadcastMeta(net, playerSession, netPeer);
				Writer.Reset();
				Writer.Put((byte)7);
				Writer.Put(flag);
				Send(netPeer, Writer, DeliveryMethod.ReliableOrdered);
				if (!ClockSeeded && WorldAuthorityPeerId == -1)
				{
					WorldAuthorityPeerId = netPeer.Id;
					SendWorldAuth(netPeer, isAuth: true);
				}
				else
				{
					SendWorldAuth(netPeer, isAuth: false);
				}
			}
		}
		catch
		{
			Reject(req, "Invalid connection packet.");
		}
	}

	private static void Main(string[] args)
	{
		FileLog.Start();
		LoadConfig();
		LoadBans();
		PublicList.StartRegistry();
		if (RequireSteamAuth)
		{
			if (!SteamAuth.Init((ushort)Port, (ushort)SteamQueryPort, out var error))
			{
				Console.WriteLine("[steam] ERROR: " + error);
				Console.WriteLine("[steam] Fix it (steam_api64.dll / libsteam_api.so must be next to the server) and start again.");
				Console.WriteLine("Press any key to close...");
				try
				{
					Console.ReadKey(intercept: true);
					return;
				}
				catch
				{
					return;
				}
			}
			SteamAuth.Enabled = true;
			SteamAuth.OnResult = OnSteamAuthResult;
			Console.WriteLine("[steam] Ownership check enabled (AppID " + 1764530u + ").");
		}
		else
		{
			Console.WriteLine("[steam] WARNING: RequireSteamAuth=false - game ownership is NOT validated.");
		}
		EventBasedNetListener eventBasedNetListener = new EventBasedNetListener();
		NetManager net = null;
		net = new NetManager(eventBasedNetListener)
		{
			AutoRecycle = true,
			UpdateTime = 15,
			DisconnectTimeout = 10000,
			PingInterval = 1000,
			UnconnectedMessagesEnabled = true
		};
		NetRef = net;
		eventBasedNetListener.ConnectionRequestEvent += delegate(ConnectionRequest req)
		{
			if (SessionsByPeer.Count >= MaxPlayers)
			{
				Reject(req, "Server is full (" + MaxPlayers + " slots).");
				return;
			}
			try
			{
				int num7 = req.Data.GetInt();
				req.Data.GetString();
				if (num7 != ProtocolVersion)
				{
					Reject(req, "Incompatible mod version (server expects protocol P" + ProtocolVersion + ").");
					return;
				}
				if (!OpenRequest(req))
				{
					Reject(req, "Invalid connection packet.");
					return;
				}
				int num8 = req.Data.GetInt();
				string text = req.Data.GetString();
				string boatSig = req.Data.GetString();
				ulong num9 = ((req.Data.AvailableBytes >= 8) ? req.Data.GetULong() : 0);
				ushort num10 = (ushort)((req.Data.AvailableBytes >= 2) ? req.Data.GetUShort() : 0);
				if (num7 != ProtocolVersion)
				{
					Reject(req, "Incompatible mod version (server expects protocol P" + ProtocolVersion + ").");
				}
				else if (num9 < 76561197960265728L || num9 > 76561199999999999L || num10 < 16)
				{
					Reject(req, "Access denied: a genuine Steam copy of Sailwind is required.");
					Console.WriteLine("[BLOCKED] Connection attempt without a valid Steam identity: " + text + " (" + req.RemoteEndPoint?.ToString() + ")");
				}
				else
				{
					byte[] array = new byte[num10];
					if (req.Data.AvailableBytes < num10)
					{
						Reject(req, "Invalid Steam ticket.");
					}
					else
					{
						if (num10 > 0)
						{
							req.Data.GetBytes(array, num10);
						}
						if (SteamAuth.Enabled)
						{
							if (num8 <= 0 || SessionsById.ContainsKey(num8))
							{
								Reject(req, "Invalid or duplicate session ID. Try again.");
							}
							else
							{
								foreach (PlayerSession player in Players)
								{
									if (player.SteamId == num9)
									{
										Reject(req, "This Steam account is already connected. Wait a few seconds and try again.");
										return;
									}
								}
								if (PendingAuth.ContainsKey(num9) || ResolvingNames.Contains(num9))
								{
									Reject(req, "Authentication already in progress. Try again.");
								}
								else if (BannedSteamIds.Contains(num9))
								{
									Reject(req, "You are banned from this server.");
								}
								else
								{
									EBeginAuthSessionResult eBeginAuthSessionResult;
									try
									{
										eBeginAuthSessionResult = SteamAuth.Begin(array, num9);
									}
									catch (Exception ex2)
									{
										Console.WriteLine("[steam] BeginAuthSession error: " + ex2.Message);
										Reject(req, "Steam authentication unavailable on the server.");
										return;
									}
									if (eBeginAuthSessionResult == EBeginAuthSessionResult.k_EBeginAuthSessionResultDuplicateRequest && IsLocalAddress(req.RemoteEndPoint.Address))
									{
										Console.WriteLine("[steam] " + text + " connects from this same machine: ownership check skipped (local test). Remote players are still validated.");
										SteamAuth.End(num9);
										AcceptPlayer(net, req, num8, text, boatSig, num9);
									}
									else if (eBeginAuthSessionResult != EBeginAuthSessionResult.k_EBeginAuthSessionResultOK)
									{
										Reject(req, "Steam authentication failed (" + AuthReason(eBeginAuthSessionResult) + ").");
										Console.WriteLine("[BLOCKED] " + text + " (" + num9 + "): BeginAuthSession = " + eBeginAuthSessionResult);
									}
									else
									{
										PendingAuth[num9] = new PendingAuthEntry
										{
											Req = req,
											Id = num8,
											Name = text,
											BoatSig = boatSig,
											Deadline = Environment.TickCount64 + 6000
										};
									}
								}
							}
						}
						else
						{
							AcceptPlayer(net, req, num8, text, boatSig, num9);
						}
					}
				}
			}
			catch
			{
				Reject(req, "Invalid connection packet.");
			}
		};
		eventBasedNetListener.PeerDisconnectedEvent += delegate(NetPeer peer, DisconnectInfo info)
		{
			if (SessionsByPeer.TryGetValue(peer.Id, out var value))
			{
				SessionsByPeer.Remove(peer.Id);
				Channels.Remove(peer);
				SessionsById.Remove(value.Id);
				SteamAuth.End(value.SteamId);
				ChatTimes.Remove(value.Id);
				Players.Remove(value);
				if (Players.Count == 0)
				{
					ClockSeeded = false;
					WorldAuthorityPeerId = -1;
					WeatherSim.Reset();
					}
					SlotUsed[value.Slot] = false;
				UpdateRegionAuthority();
				for (int i = 0; i < Players.Count; i++)
				{
					Players[i].LastSentMs[value.Slot] = 0L;
				}
				Console.WriteLine($"[-] Disconnected: {value.Name} ({SessionsByPeer.Count}/{MaxPlayers})");
				Writer.Reset();
				Writer.Put((byte)5);
				Writer.Put(value.Id);
				SendAll(Writer, DeliveryMethod.ReliableOrdered);
				if (WorldAuthorityPeerId == peer.Id)
				{
					WorldAuthorityPeerId = -1;
					using Dictionary<int, PlayerSession>.ValueCollection.Enumerator enumerator = SessionsByPeer.Values.GetEnumerator();
					if (enumerator.MoveNext())
					{
						PlayerSession current = enumerator.Current;
						WorldAuthorityPeerId = current.Peer.Id;
						SendWorldAuth(current.Peer, isAuth: true);
					}
				}
			}
		};
		eventBasedNetListener.NetworkReceiveEvent += delegate(NetPeer peer, NetPacketReader r, byte ch, DeliveryMethod method)
		{
			if (!SessionsByPeer.TryGetValue(peer.Id, out var value))
			{
				return;
			}
			long rateNow = Environment.TickCount64;
			if (rateNow - value.RateWindowMs >= 1000)
			{
				if (value.RateCount > MaxPacketsPerSecond)
				{
					value.RateStrikes++;
					Console.WriteLine($"[anti-cheat] {value.Name} sent {value.RateCount} packets/s (strike {value.RateStrikes}/5)");
				}
				else if (value.RateStrikes > 0)
				{
					value.RateStrikes--;
				}
				value.RateWindowMs = rateNow;
				value.RateCount = 0;
				if (value.RateStrikes >= 5)
				{
					Console.WriteLine($"[anti-cheat] Disconnecting {value.Name}: packet flood.");
					peer.Disconnect();
					return;
				}
			}
			value.RateCount++;
			if (value.RateCount > MaxPacketsPerSecond)
			{
				return;
			}
			cntInPkts++;
			cntInBytes += r.RawDataSize - r.UserDataOffset + 28;
			try
			{
				byte[] plain = Channels.TryGetValue(peer, out var secure) ? secure.Open(r.GetRemainingBytes()) : null;
				if (plain == null)
				{
					return;
				}
				r.SetSource(plain);
				byte b = r.GetByte();
				switch (b)
				{
				case 1:
				{
					int num7 = r.RawDataSize - r.Position;
					if (num7 >= 20 && num7 <= 700)
					{
						r.GetInt();
						int position = r.Position;
						byte b2 = r.GetByte();
						bool flag = (b2 & 1) != 0;
						bool flag2 = (b2 & 2) != 0;
						bool flag3 = flag2 && (b2 & 4) != 0;
						r.SkipBytes(4);
						Vector3 vector = Vector3.Zero;
						if (flag)
						{
							vector = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
							r.SkipBytes(9);
						}
						Vector3 vector2 = Vector3.Zero;
						if (flag2)
						{
							if (flag3)
							{
								r.SkipBytes(6);
							}
							else
							{
								vector2 = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
							}
							r.SkipBytes(2);
						}
						r.SkipBytes(14);
						byte b3 = r.GetByte();
						if (r.RawDataSize - r.Position == b3 * 9)
						{
							if (flag)
							{
								if (!IsSane(vector))
								{
									return;
								}
								value.HasPos = true;
								value.RealPos = vector;
							}
							else if (flag2 && !flag3)
							{
								if (!IsSane(vector2))
								{
									return;
								}
								value.HasPos = true;
								value.RealPos = vector2;
							}
							long tickCount2 = Environment.TickCount64;
							float num8 = NearDistance * NearDistance;
							float num9 = FarRelayDistance * FarRelayDistance;
							bool flag4 = false;
							int slot = value.Slot;
							for (int i = 0; i < Players.Count; i++)
							{
								PlayerSession playerSession = Players[i];
								if (playerSession != value)
								{
									int num10 = 0;
									if (value.HasPos && playerSession.HasPos)
									{
										float num11 = Vector3.DistanceSquared(value.RealPos, playerSession.RealPos);
										if (num11 > num9)
										{
											num10 = FarIntervalMs;
										}
										else if (num11 > num8)
										{
											num10 = MidIntervalMs;
										}
									}
									if (num10 > 0)
									{
										if (tickCount2 - playerSession.LastSentMs[slot] < num10 - 10)
										{
											continue;
										}
										playerSession.LastSentMs[slot] = tickCount2;
									}
									if (!flag4)
									{
										Writer.Reset();
										Writer.Put((byte)1);
										Writer.Put(value.Id);
										Writer.Put(r.RawData, position, r.RawDataSize - position);
										flag4 = true;
									}
									Send(playerSession.Peer, Writer, DeliveryMethod.Unreliable);
									statFwdPackets++;
									cntOutPkts++;
									cntOutBytes += Writer.Length + 28;
								}
							}
						}
					}
					return;
				}
				case 2:
					if (!ClockSeeded && peer.Id == WorldAuthorityPeerId && r.RawDataSize - r.Position >= 12)
					{
						float seedTime = r.GetFloat();
						int seedDay = r.GetInt();
						float seedScale = r.GetFloat();
						if (float.IsFinite(seedTime) && seedTime >= 0f && seedTime <= 24f && seedDay >= 0 && float.IsFinite(seedScale) && seedScale > 0f && seedScale <= 100f)
						{
							ClockTotalHours = (double)seedDay * 24.0 + (double)seedTime;
							ClockTimescale = seedScale;
							ClockLastMs = Environment.TickCount64;
							ClockSeedMs = ClockLastMs;
							ClockLastSendMs = 0L;
							ClockSeeded = true;
							WorldAuthorityPeerId = -1;
							SendWorldAuth(peer, isAuth: false);
							Console.WriteLine($"[clock] World clock seeded by {value.Name}: day {seedDay} {seedTime:F2}h, timescale {seedScale}. The server owns the time now.");
						}
						return;
					}
					break;
				}
				switch (b)
				{
				case 13:
				{
					string text = r.GetString() ?? "";
					if (text.Length > 40)
					{
						text = text.Substring(0, 40);
					}
					text = text.Trim();
					if (text != value.Region)
					{
						value.Region = text;
						value.IsRegionAuth = false;
						value.RegionAuthKnown = false;
						UpdateRegionAuthority();
					}
					return;
				}
				case 14:
					if (value.IsRegionAuth && value.Region.Length > 0)
					{
						int num12 = r.RawDataSize - r.Position;
						if (num12 >= 8 && num12 <= 1200)
						{
							Writer.Reset();
							Writer.Put((byte)14);
							Writer.Put(r.RawData, r.Position, num12);
							for (int j = 0; j < Players.Count; j++)
							{
								PlayerSession playerSession2 = Players[j];
								if (playerSession2 != value && !(playerSession2.Region != value.Region))
								{
									Send(playerSession2.Peer, Writer, DeliveryMethod.Unreliable);
								}
							}
						}
						return;
					}
					break;
				}
				switch (b)
				{
				case 4:
				{
					r.GetInt();
					r.GetString(); // name: fixed at join, later changes are ignored
					string text3 = r.GetString();
					if (text3 != null && text3.Length > 4096)
					{
						text3 = "";
					}
					string text5 = text3 ?? "";
					if (text5 != value.BoatSig)
					{
						value.BoatSig = text5;
						long tickCount3 = Environment.TickCount64;
						if (tickCount3 - value.LastMetaMs < 250)
						{
							value.MetaPending = true;
						}
						else
						{
							value.LastMetaMs = tickCount3;
							value.MetaPending = false;
							BroadcastMeta(net, value, peer);
						}
					}
					break;
				}
				case 17:
				{
					string extras = r.GetString() ?? "";
					string merged = MergeExtras(value.BoatSig, extras);
					if (merged.Length > 4096 || merged == value.BoatSig)
					{
						break;
					}
					value.BoatSig = merged;
					long now = Environment.TickCount64;
					if (value.MetaPending || now - value.LastMetaMs < 250)
					{
						value.MetaPending = true;
						break;
					}
					value.LastMetaMs = now;
					Writer.Reset();
					Writer.Put((byte)17);
					Writer.Put(value.Id);
					Writer.Put(extras);
					SendAll(Writer, DeliveryMethod.ReliableOrdered, peer);
					break;
				}
				case 10:
				{
					r.GetInt();
					string text6 = SanitizeChat(r.GetString());
					byte chatChannel = (byte)((r.AvailableBytes >= 1) ? r.GetByte() : 0);
					if (chatChannel > 1)
					{
						chatChannel = 0;
					}
					if (text6.Length > 0 && ChatAllowed(value))
					{
						Writer.Reset();
						Writer.Put((byte)10);
						Writer.Put(value.Id);
						Writer.Put(text6);
						Writer.Put(chatChannel);
						SendAll(Writer, DeliveryMethod.ReliableOrdered, peer);
						Console.WriteLine((chatChannel == 1 ? "[CHAT-LOCAL] " : "[CHAT] ") + value.Name + ": " + text6);
					}
					break;
				}
				case 9:
					if (value.IsAdmin)
					{
						string raw = r.GetString();
						HandleCommand(net, raw, value);
					}
					break;
				}
			}
			catch
			{
			}
		};
		eventBasedNetListener.NetworkReceiveUnconnectedEvent += delegate(IPEndPoint ep, NetPacketReader r, UnconnectedMessageType t)
		{
			try
			{
				if (r.AvailableBytes >= 6 && r.GetString() is string query && (query == "SWMP_QUERY" || query == "SWMP_KEY"))
				{
					if (query == "SWMP_KEY")
					{
						if (r.AvailableBytes >= 300)
						{
							RSAParameters key = ServerKey.ExportParameters(false);
							Writer.Reset();
							Writer.Put("SWMP_KEY");
							Writer.PutBytesWithLength(key.Modulus);
							Writer.PutBytesWithLength(key.Exponent);
							net.SendUnconnectedMessage(Writer, ep);
						}
						return;
					}
					Writer.Reset();
					Writer.Put("SWMP_INFO");
					Writer.Put(ProtocolVersion);
					Writer.Put((PublicList.Public && !string.IsNullOrWhiteSpace(PublicList.PublicName)) ? PublicList.PublicName.Trim() : ServerName);
					Writer.Put(SessionsByPeer.Count);
					Writer.Put(MaxPlayers);
					net.SendUnconnectedMessage(Writer, ep);
				}
			}
			catch
			{
			}
		};
		if (!net.Start(Port))
		{
			Console.WriteLine("ERROR: Could not open UDP port " + Port);
			return;
		}
		Console.WriteLine("================================================");
		Console.WriteLine(" " + ServerName);
		Console.WriteLine($" UDP port: {Port} | Max players: {MaxPlayers}");
		Console.WriteLine($" Protocol: P{ProtocolVersion} | Near: {NearDistance}m @20Hz | Mid: {MidIntervalMs}ms | Far >{FarRelayDistance}m: {FarIntervalMs}ms | Steam: " + (SteamAuth.Enabled ? "ownership validated" : "NOT validated"));
		Console.WriteLine($" Registered admins: {AdminSteamIds.Count}");
		Console.WriteLine(" Commands: /kick <name>, /ban <name>, /say <msg>, /stats, /reload");
		Console.WriteLine("================================================");
		Thread thread = new Thread((ThreadStart)delegate
		{
			ConsoleLoop(net);
		});
		thread.IsBackground = true;
		thread.Start();
		long num = Environment.TickCount64;
		long num2 = num;
		long num3 = num;
		long num4 = num;
		long num5 = num - 25000;
		BuildStats(net);
		while (true)
		{
			net.PollEvents();
			SteamAuth.Pump();
			while (SteamNameResults.TryDequeue(out var nameResult))
			{
				nameResult();
			}
			SweepPendingAuth();
			Action result;
			while (MainThreadQueue.TryDequeue(out result))
			{
				try
				{
					result();
				}
				catch (Exception ex)
				{
					Console.WriteLine("[ERROR] " + ex.Message);
				}
			}
			long tickCount = Environment.TickCount64;
			TickClock(net, tickCount);
			WeatherSim.Tick(Players, tickCount, Writer);
			FlushPendingMeta(net, tickCount);
			for (int num6 = PendingWelcome.Count - 1; num6 >= 0; num6--)
			{
				KeyValuePair<PlayerSession, long> keyValuePair = PendingWelcome[num6];
				if (tickCount >= keyValuePair.Value)
				{
					PendingWelcome.RemoveAt(num6);
					if (keyValuePair.Key.Peer != null && keyValuePair.Key.Peer.ConnectionState == ConnectionState.Connected)
					{
						string msg = WelcomeMessage.Replace("{name}", keyValuePair.Key.Name).Replace("{server}", ServerName).Replace("{players}", Players.Count.ToString())
							.Replace("{max}", MaxPlayers.ToString());
						SendSystemMsg(keyValuePair.Key, msg);
					}
				}
			}
			if (tickCount - num5 >= 30000)
			{
				num5 = tickCount;
				PublicList.Heartbeat(Port, ServerName, Players.Count, MaxPlayers, ProtocolVersion);
			}
			if (tickCount - num3 >= 2000)
			{
				num3 = tickCount;
				BroadcastPings(net);
			}
			if (tickCount - num4 >= 5000)
			{
				num4 = tickCount;
				RebalanceAuthorities();
			}
			if (StatsIntervalSec > 0 && tickCount - num2 >= (long)StatsIntervalSec * 1000L)
			{
				num2 = tickCount;
				Console.WriteLine(BuildStats(net));
			}
			Thread.Sleep(2);
		}
	}

	private static void TickClock(NetManager net, long now)
	{
		if (!ClockSeeded)
		{
			return;
		}
		double num = (double)(now - ClockLastMs) / 1000.0;
		ClockLastMs = now;
		ClockTotalHours += num * (double)ClockTimescale;
		if (now - ClockLastSendMs >= 200)
		{
			ClockLastSendMs = now;
			int num2 = (int)Math.Floor(ClockTotalHours / 24.0);
			float value = (float)(ClockTotalHours - (double)num2 * 24.0);
			Writer.Reset();
			Writer.Put((byte)2);
			Writer.Put(value);
			Writer.Put(num2);
			Writer.Put(ClockTimescale);
			Writer.Put((double)(now - ClockSeedMs) / 1000.0);
			SendAll(Writer, DeliveryMethod.Unreliable);
		}
	}

	private static void ConsoleLoop(NetManager net)
	{
		while (true)
		{
			try
			{
				if (!Console.KeyAvailable)
				{
					goto IL_01b3;
				}
				ConsoleKeyInfo consoleKeyInfo = Console.ReadKey(intercept: true);
				Console.Write(consoleKeyInfo.KeyChar);
				string text = Console.ReadLine() ?? "";
				string line = (consoleKeyInfo.KeyChar + text).Trim();
				MainThreadQueue.Enqueue(delegate
				{
					HandleCommand(net, line, null);
				});
				goto IL_01b3;
				IL_01b3:
				Thread.Sleep(30);
			}
			catch
			{
				Console.WriteLine("[console] No console input available: console commands disabled (admins can still use chat commands in game).");
				return;
			}
		}
	}

	private static void HandleCommand(NetManager net, string raw, PlayerSession caller)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return;
		}
		string text = raw.Trim();
		string text2 = ((caller != null) ? caller.Name : "Console");
		Console.WriteLine("[CMD - " + text2 + "] " + text);
		if (text.StartsWith("/kick ", StringComparison.OrdinalIgnoreCase))
		{
			string text3 = text.Substring(6).Trim();
			PlayerSession playerSession = FindSessionByName(text3);
			if (playerSession != null)
			{
				SendSystemMsg(caller, "Player kicked: " + playerSession.Name);
				RejectPeer(playerSession.Peer, "Kicked by an admin (" + text2 + ").");
			}
			else
			{
				SendSystemMsg(caller, "Player not found (or more than one match): " + text3);
			}
		}
		else if (!TestCommands && (text.StartsWith("/newwind", StringComparison.OrdinalIgnoreCase) || text.StartsWith("/wind", StringComparison.OrdinalIgnoreCase) || text.StartsWith("/storm", StringComparison.OrdinalIgnoreCase) || text.StartsWith("/weather", StringComparison.OrdinalIgnoreCase)))
		{
			SendSystemMsg(caller, "Test commands are disabled. Set TestCommands=true in server.txt and /reload to use them.");
		}
		else if (text.StartsWith("/newwind", StringComparison.OrdinalIgnoreCase) || text.StartsWith("/wind", StringComparison.OrdinalIgnoreCase) || text.StartsWith("/storm", StringComparison.OrdinalIgnoreCase) || text.StartsWith("/weather", StringComparison.OrdinalIgnoreCase))
		{
			string rg = ((caller != null && !string.IsNullOrEmpty(caller.Region)) ? caller.Region : null);
			string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			string c0 = parts[0].ToLowerInvariant();
			string reply;
			if (c0 == "/newwind")
			{
				string before = WeatherSim.Describe(rg);
				int changed = WeatherSim.NewWindNow(rg);
				reply = "New wind in " + changed + " region(s). Before: " + before + "  ->  Now: " + WeatherSim.Describe(rg);
			}
			else if (c0 == "/wind")
			{
				if (parts.Length >= 3 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ang) && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var spd))
				{
					reply = "Wind set (blowing toward " + ang + " deg, " + spd + ") in " + WeatherSim.SetWind(rg, ang, spd) + " region(s). Use /newwind to resume random changes.";
				}
				else
				{
					reply = "Usage: /wind <angle 0-360> <speed 0-40>  (0 = toward +Z/north, 90 = toward +X/east)";
				}
			}
			else if (c0 == "/storm")
			{
				float d = 1500f;
				bool off = parts.Length >= 2 && parts[1].Equals("off", StringComparison.OrdinalIgnoreCase);
				if (off)
				{
					d = 40000f;
				}
				else if (parts.Length >= 2)
				{
					float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d);
				}
				Vector3? at = ((caller != null && caller.HasPos) ? new Vector3?(caller.RealPos) : null);
				reply = (off ? "Storms moved far away" : ("Storms placed " + d + " m around " + ((caller != null) ? "you" : "the players"))) + " in " + WeatherSim.StormNear(rg, at, d) + " region(s).";
			}
			else
			{
				reply = WeatherSim.Describe(rg);
			}
			SendSystemMsg(caller, reply);
			Console.WriteLine("[CMD] " + reply);
		}
		else if (text.StartsWith("/ban ", StringComparison.OrdinalIgnoreCase))
		{
			string text4 = text.Substring(5).Trim();
			PlayerSession playerSession2 = FindSessionByName(text4);
			if (playerSession2 != null)
			{
				if (playerSession2.SteamId != 0)
				{
					BannedSteamIds.Add(playerSession2.SteamId);
					SaveBans();
				}
				SendSystemMsg(caller, "Player banned: " + playerSession2.Name + " (SteamID: " + playerSession2.SteamId + ")");
				RejectPeer(playerSession2.Peer, "Permanently banned by an admin.");
			}
			else
			{
				SendSystemMsg(caller, "Player not found (or more than one match): " + text4);
			}
		}
		else if (text.StartsWith("/say ", StringComparison.OrdinalIgnoreCase))
		{
			string value = "[ADM " + text2 + "]: " + text.Substring(5).Trim();
			Writer.Reset();
			Writer.Put((byte)8);
			Writer.Put(value);
			SendAll(Writer, DeliveryMethod.ReliableOrdered);
		}
		else if (text.Equals("/stats", StringComparison.OrdinalIgnoreCase))
		{
			SendSystemMsg(caller, BuildStats(net));
		}
		else if (text.Equals("/reload", StringComparison.OrdinalIgnoreCase))
		{
			LoadConfig();
			LoadBans();
			SendSystemMsg(caller, "Settings and admin list reloaded!");
		}
	}

	private static void PutQ(Quaternion q)
	{
		Span<float> span = stackalloc float[4] { q.X, q.Y, q.Z, q.W };
		int num = 0;
		float num2 = MathF.Abs(span[0]);
		for (int i = 1; i < 4; i++)
		{
			float num3 = MathF.Abs(span[i]);
			if (num3 > num2)
			{
				num2 = num3;
				num = i;
			}
		}
		float num4 = ((span[num] < 0f) ? (-1f) : 1f);
		Writer.Put((byte)num);
		for (int j = 0; j < 4; j++)
		{
			if (j != num)
			{
				float num5 = Math.Clamp(span[j] * num4 / 0.70710677f, -1f, 1f);
				Writer.Put((short)MathF.Round(num5 * 32767f));
			}
		}
	}

	private static void UpdateRegionAuthority()
	{
		HashSet<string> hashSet = new HashSet<string>();
		for (int i = 0; i < Players.Count; i++)
		{
			string region = Players[i].Region;
			if (region.Length == 0 || !hashSet.Add(region))
			{
				continue;
			}
			PlayerSession playerSession = null;
			PlayerSession playerSession2 = null;
			for (int j = 0; j < Players.Count; j++)
			{
				PlayerSession playerSession3 = Players[j];
				if (!(playerSession3.Region != region))
				{
					if (playerSession2 == null || playerSession3.EffPing < playerSession2.EffPing || (playerSession3.EffPing == playerSession2.EffPing && playerSession3.JoinSeq < playerSession2.JoinSeq))
					{
						playerSession2 = playerSession3;
					}
					if (playerSession3.IsRegionAuth && (playerSession == null || playerSession3.JoinSeq < playerSession.JoinSeq))
					{
						playerSession = playerSession3;
					}
				}
			}
			PlayerSession playerSession4 = playerSession ?? playerSession2;
			for (int k = 0; k < Players.Count; k++)
			{
				PlayerSession playerSession5 = Players[k];
				if (!(playerSession5.Region != region))
				{
					bool flag = false;
					if (playerSession5.IsRegionAuth != flag || !playerSession5.RegionAuthKnown)
					{
						playerSession5.IsRegionAuth = flag;
						playerSession5.RegionAuthKnown = true;
						Writer.Reset();
						Writer.Put((byte)15);
						Writer.Put(flag);
						Send(playerSession5.Peer, Writer, DeliveryMethod.ReliableOrdered);
					}
				}
			}
		}
		for (int l = 0; l < Players.Count; l++)
		{
			if (Players[l].Region.Length == 0)
			{
				Players[l].IsRegionAuth = false;
			}
		}
	}

	private static bool WorseEnough(int cur, int best)
	{
		if (cur > best + 40)
		{
			return cur > best * 3 / 2;
		}
		return false;
	}

	private static void RebalanceAuthorities()
	{
		if (Players.Count < 2)
		{
			return;
		}
		PlayerSession playerSession = null;
		PlayerSession playerSession2 = null;
		for (int i = 0; i < Players.Count; i++)
		{
			PlayerSession playerSession3 = Players[i];
			if (playerSession3.Peer.Id == WorldAuthorityPeerId)
			{
				playerSession = playerSession3;
			}
			if (playerSession2 == null || playerSession3.EffPing < playerSession2.EffPing)
			{
				playerSession2 = playerSession3;
			}
		}
		if (playerSession != null && playerSession2 != null && playerSession2 != playerSession && WorseEnough(playerSession.EffPing, playerSession2.EffPing))
		{
			if (++playerSession.BetterStreak >= 3)
			{
				playerSession.BetterStreak = 0;
				SendWorldAuth(playerSession.Peer, isAuth: false);
				WorldAuthorityPeerId = playerSession2.Peer.Id;
				SendWorldAuth(playerSession2.Peer, isAuth: true);
				Console.WriteLine($"[ping] World authority -> {playerSession2.Name} ({playerSession2.EffPing} ms)");
			}
		}
		else if (playerSession != null)
		{
			playerSession.BetterStreak = 0;
		}
		bool flag = false;
		HashSet<string> hashSet = new HashSet<string>();
		for (int j = 0; j < Players.Count; j++)
		{
			string region = Players[j].Region;
			if (region.Length == 0 || !hashSet.Add(region))
			{
				continue;
			}
			PlayerSession playerSession4 = null;
			PlayerSession playerSession5 = null;
			for (int k = 0; k < Players.Count; k++)
			{
				PlayerSession playerSession6 = Players[k];
				if (!(playerSession6.Region != region))
				{
					if (playerSession6.IsRegionAuth)
					{
						playerSession4 = playerSession6;
					}
					if (playerSession5 == null || playerSession6.EffPing < playerSession5.EffPing)
					{
						playerSession5 = playerSession6;
					}
				}
			}
			if (playerSession4 == null || playerSession5 == null || playerSession5 == playerSession4)
			{
				if (playerSession4 != null)
				{
					playerSession4.BetterStreak = 0;
				}
			}
			else if (WorseEnough(playerSession4.EffPing, playerSession5.EffPing))
			{
				if (++playerSession4.BetterStreak >= 3)
				{
					playerSession4.BetterStreak = 0;
					playerSession4.IsRegionAuth = false;
					flag = true;
				}
			}
			else
			{
				playerSession4.BetterStreak = 0;
			}
		}
		if (flag)
		{
			UpdateRegionAuthority();
		}
	}

	private static void BroadcastPings(NetManager net)
	{
		if (Players.Count != 0)
		{
			Writer.Reset();
			Writer.Put((byte)16);
			int num = Math.Min(Players.Count, 200);
			Writer.Put((byte)num);
			for (int i = 0; i < num; i++)
			{
				Writer.Put(Players[i].Id);
				Writer.Put((ushort)Math.Min(Players[i].Peer.Ping * 2, 9999));
			}
			SendAll(Writer, DeliveryMethod.Unreliable);
		}
	}

	private static bool IsSane(Vector3 v)
	{
		if (float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && MathF.Abs(v.X) < 10000000f && MathF.Abs(v.Y) < 10000000f)
		{
			return MathF.Abs(v.Z) < 10000000f;
		}
		return false;
	}

	private static int AllocSlot()
	{
		for (int i = 0; i < 256; i++)
		{
			if (!SlotUsed[i])
			{
				SlotUsed[i] = true;
				return i;
			}
		}
		return 0;
	}

	private static void FlushPendingMeta(NetManager net, long now)
	{
		for (int i = 0; i < Players.Count; i++)
		{
			PlayerSession playerSession = Players[i];
			if (playerSession.MetaPending && now - playerSession.LastMetaMs >= 250)
			{
				playerSession.MetaPending = false;
				playerSession.LastMetaMs = now;
				BroadcastMeta(net, playerSession, playerSession.Peer);
			}
		}
	}

	private static string BuildStats(NetManager net)
	{
		long tickCount = Environment.TickCount64;
		double num = Math.Max(0.001, (double)(tickCount - statLastMs) / 1000.0);
		long num2 = cntOutBytes;
		long num3 = cntInBytes;
		long num4 = cntInPkts;
		long num5 = cntOutPkts;
		TimeSpan totalProcessorTime = Process.GetCurrentProcess().TotalProcessorTime;
		double num6 = ((statLastMs == 0L) ? 0.0 : ((totalProcessorTime - statCpuPrev).TotalSeconds / num / (double)Environment.ProcessorCount * 100.0));
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		object[] buffer = new object[8];
		buffer[0] = Players.Count;
		buffer[1] = (double)(num2 - statBytesSentPrev) / 1024.0 / num;
		buffer[2] = (double)(num3 - statBytesRecvPrev) / 1024.0 / num;
		buffer[3] = (double)(num5 - statPktSentPrev) / num;
		buffer[4] = (double)(num4 - statPktRecvPrev) / num;
		buffer[5] = num6;
		buffer[6] = (double)GC.GetTotalMemory(forceFullCollection: false) / 1048576.0;
		buffer[7] = GC.CollectionCount(0);
		string result = string.Format(invariantCulture, "[STATS] players={0} | up={1:F1} KB/s down={2:F1} KB/s | pkt out={3:F0}/s in={4:F0}/s | cpu={5:F1}% | mem={6:F0} MB | gc0={7}", buffer);
		statBytesSentPrev = num2;
		statBytesRecvPrev = num3;
		statPktSentPrev = num5;
		statPktRecvPrev = num4;
		statCpuPrev = totalProcessorTime;
		statLastMs = tickCount;
		return result;
	}

	// Exact name wins; a partial name only works when it matches a single player
	private static PlayerSession FindSessionByName(string query)
	{
		PlayerSession partial = null;
		int matches = 0;
		foreach (PlayerSession value in SessionsByPeer.Values)
		{
			if (value.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
			{
				return value;
			}
			if (value.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				partial = value;
				matches++;
			}
		}
		return (matches == 1) ? partial : null;
	}

	private static string UniqueName(string name)
	{
		name = name.Trim();
		if (name.Length > 32)
		{
			name = name.Substring(0, 32);
		}
		if (name.Length == 0)
		{
			name = "Sailor";
		}
		string result = name;
		for (int n = 2; Players.Exists(p => p.Name.Equals(result, StringComparison.OrdinalIgnoreCase)); n++)
		{
			result = name + " (" + n + ")";
		}
		return result;
	}

	private static string MergeExtras(string boatSig, string extras)
	{
		List<string> list = new List<string>();
		foreach (string part in boatSig.Split('|'))
		{
			if (part.Length > 0 && !IsExtra(part))
			{
				list.Add(part);
			}
		}
		foreach (string part in extras.Split('|'))
		{
			if (IsExtra(part))
			{
				list.Add(part);
			}
		}
		return string.Join("|", list);
	}

	private static bool IsExtra(string part)
	{
		return part.StartsWith("LOOK:") || part.StartsWith("POSE:") || part.StartsWith("LAMPS:");
	}

	private static void SendSystemMsg(PlayerSession target, string msg)
	{
		Console.WriteLine("[SERVER] " + msg);
		if (target != null && target.Peer != null)
		{
			Writer.Reset();
			Writer.Put((byte)8);
			Writer.Put(msg);
			Send(target.Peer, Writer, DeliveryMethod.ReliableOrdered);
		}
	}

	private static void SendAllMetaTo(NetManager net, PlayerSession target)
	{
		foreach (PlayerSession value in SessionsByPeer.Values)
		{
			if (value.Id != target.Id)
			{
				Writer.Reset();
				Writer.Put((byte)4);
				Writer.Put(value.Id);
				Writer.Put(value.Name);
				Writer.Put(value.BoatSig);
				Writer.Put(value.SteamId);
				Send(target.Peer, Writer, DeliveryMethod.ReliableOrdered);
			}
		}
	}

	private static void BroadcastMeta(NetManager net, PlayerSession source, NetPeer except)
	{
		Writer.Reset();
		Writer.Put((byte)4);
		Writer.Put(source.Id);
		Writer.Put(source.Name);
		Writer.Put(source.BoatSig);
		Writer.Put(source.SteamId);
		SendAll(Writer, DeliveryMethod.ReliableOrdered, except);
	}

	private static void SendWorldAuth(NetPeer peer, bool isAuth)
	{
		Writer.Reset();
		Writer.Put((byte)6);
		Writer.Put(isAuth);
		Send(peer, Writer, DeliveryMethod.ReliableOrdered);
	}

	private static void Reject(ConnectionRequest req, string reason)
	{
		Writer.Reset();
		Writer.Put(reason);
		req.Reject(Writer);
	}

	private static void RejectPeer(NetPeer peer, string reason)
	{
		Writer.Reset();
		Writer.Put(reason);
		peer.Disconnect(Writer);
	}

	private static void LoadConfig()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "server.txt");
		if (!File.Exists(path))
		{
			File.WriteAllLines(path, new string[]
			{
				"# Sailwind \"MMO\" dedicated server configuration", "ServerName=Sailwind \"MMO\" Server", "Port=7777", "SteamQueryPort=27016", "# Free key from steamcommunity.com/dev/apikey: player names then come from Steam", "SteamWebApiKey=", "MaxPlayers=64", "FarRelayDistance=8000", "# Near (up to NearDistance): 20 Hz. Mid: one packet every MidIntervalMs. Far (> FarRelayDistance): one every FarIntervalMs", "NearDistance=2500", "MidIntervalMs=100", "FarIntervalMs=250", "# Prints statistics (bandwidth, CPU, memory) every N seconds. 0 = off (use /stats)",
				"StatsIntervalSec=0", "# SteamID64 of the admins, comma separated (e.g. Admins=76561198000000000,76561198111111111)", "Admins=", "# Welcome message sent to each player when they join (empty = off). Use \\n for a new line. Placeholders: {name} {server} {players} {max}", "# Admin weather test commands (/newwind /wind /storm /weather). Keep false on a real server", "TestCommands=false", "WelcomeEnabled=true", "WelcomeMessage=", "# Public server list: Public=true makes this server appear in the list inside the game", "Public=false",
				"PublicName=", "# Address of the registry that keeps the list (https://sailwindmmo.duckdns.org/register)", "RegistryUrl=", "# true = THIS server also hosts the list (TCP port RegistryPort must be open). PublicHost = this server's public IP/domain", "RunRegistry=false", "RegistryPort=7778", "PublicHost="
			});
			return;
		}
		AdminSteamIds.Clear();
		TestCommands = false;
		bool flag = false;
		string[] array = File.ReadAllLines(path);
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (string.IsNullOrEmpty(text) || text.StartsWith("#"))
			{
				continue;
			}
			int num = text.IndexOf('=');
			if (num <= 0)
			{
				continue;
			}
			string text2 = text.Substring(0, num).Trim();
			string text3 = text.Substring(num + 1).Trim();
			int result;
			int result2;
			float result3;
			float result4;
			int result5;
			int result6;
			int result7;
			int result8;
			if (text2.Equals("ServerName", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(text3))
			{
				ServerName = text3;
			}
			else if (text2.Equals("Port", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out result))
			{
				Port = result;
			}
			else if (text2.Equals("SteamQueryPort", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out var queryPort))
			{
				SteamQueryPort = Math.Clamp(queryPort, 1, 65535);
			}
			else if (text2.Equals("SteamWebApiKey", StringComparison.OrdinalIgnoreCase))
			{
				SteamWebApiKey = text3.Trim();
			}
			else if (text2.Equals("MaxPlayers", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out result2))
			{
				MaxPlayers = Math.Clamp(result2, 2, 255);
			}
			else if (text2.Equals("FarRelayDistance", StringComparison.OrdinalIgnoreCase) && float.TryParse(text3, NumberStyles.Float, CultureInfo.InvariantCulture, out result3))
			{
				FarRelayDistance = Math.Max(1000f, result3);
			}
			else if (text2.Equals("NearDistance", StringComparison.OrdinalIgnoreCase) && float.TryParse(text3, NumberStyles.Float, CultureInfo.InvariantCulture, out result4))
			{
				NearDistance = Math.Max(200f, result4);
			}
			else if (text2.Equals("MidIntervalMs", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out result5))
			{
				MidIntervalMs = Math.Clamp(result5, 0, 1000);
			}
			else if (text2.Equals("FarIntervalMs", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out result6))
			{
				FarIntervalMs = Math.Clamp(result6, 0, 2000);
			}
			else if (text2.Equals("StatsIntervalSec", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out result7))
			{
				StatsIntervalSec = Math.Max(0, result7);
			}
			else if (text2.Equals("TestCommands", StringComparison.OrdinalIgnoreCase))
			{
				TestCommands = text3.Equals("true", StringComparison.OrdinalIgnoreCase) || text3 == "1";
			}
			else if (text2.Equals("WelcomeEnabled", StringComparison.OrdinalIgnoreCase))
			{
				WelcomeEnabled = !text3.Equals("false", StringComparison.OrdinalIgnoreCase) && text3 != "0";
			}
			else if (text2.Equals("WelcomeMessage", StringComparison.OrdinalIgnoreCase))
			{
				WelcomeMessage = text3.Replace("\\n", "\n");
				flag = true;
			}
			else if (text2.Equals("Public", StringComparison.OrdinalIgnoreCase))
			{
				PublicList.Public = text3.Equals("true", StringComparison.OrdinalIgnoreCase) || text3 == "1";
			}
			else if (text2.Equals("PublicName", StringComparison.OrdinalIgnoreCase))
			{
				PublicList.PublicName = text3;
			}
			else if (text2.Equals("RegistryUrl", StringComparison.OrdinalIgnoreCase))
			{
				PublicList.RegistryUrl = text3;
			}
			else if (text2.Equals("RunRegistry", StringComparison.OrdinalIgnoreCase))
			{
				PublicList.RunRegistry = text3.Equals("true", StringComparison.OrdinalIgnoreCase) || text3 == "1";
			}
			else if (text2.Equals("RegistryPort", StringComparison.OrdinalIgnoreCase) && int.TryParse(text3, out result8))
			{
				PublicList.RegistryPort = Math.Clamp(result8, 1, 65535);
			}
			else if (text2.Equals("PublicHost", StringComparison.OrdinalIgnoreCase))
			{
				PublicList.PublicHost = text3;
			}
			else
			{
				if (!text2.Equals("Admins", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string[] array2 = text3.Split(new char[3] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
				for (int j = 0; j < array2.Length; j++)
				{
					if (ulong.TryParse(array2[j].Trim(), out var result9) && result9 != 0)
					{
						AdminSteamIds.Add(result9);
					}
				}
			}
		}
		if (!flag)
		{
			File.AppendAllLines(path, new string[13]
			{
				"", "# Welcome message sent to each player when they join (empty = off). Use \\n for a new line. Placeholders: {name} {server} {players} {max}", "WelcomeEnabled=true", "WelcomeMessage=", "# Public server list: Public=true makes this server appear in the list inside the game", "Public=false", "PublicName=", "# Address of the registry that keeps the list (https://sailwindmmo.duckdns.org/register)", "RegistryUrl=", "# true = THIS server also hosts the list (TCP port RegistryPort must be open). PublicHost = this server's public IP/domain",
				"RunRegistry=false", "RegistryPort=7778", "PublicHost="
			});
		}
	}

	private static void LoadBans()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "bans.txt");
		if (!File.Exists(path))
		{
			return;
		}
		BannedSteamIds.Clear();
		string[] array = File.ReadAllLines(path);
		for (int i = 0; i < array.Length; i++)
		{
			if (ulong.TryParse(array[i].Trim(), out var result) && result != 0)
			{
				BannedSteamIds.Add(result);
			}
		}
	}

	private static void SaveBans()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "bans.txt");
		List<string> list = new List<string>();
		foreach (ulong bannedSteamId in BannedSteamIds)
		{
			list.Add(bannedSteamId.ToString());
		}
		File.WriteAllLines(path, list);
	}
}

// Copies everything printed on the console to logs/server-YYYY-MM-DD.log (old files are deleted after 14 days).
internal static class FileLog
{
	private sealed class Tee : System.IO.TextWriter
	{
		private readonly System.IO.TextWriter console;

		private readonly System.IO.StreamWriter file;

		private bool lineStart = true;

		public Tee(System.IO.TextWriter c, System.IO.StreamWriter f)
		{
			console = c;
			file = f;
		}

		public override System.Text.Encoding Encoding => console.Encoding;

		public override void Write(char value)
		{
			console.Write(value);
			lock (file)
			{
				if (lineStart)
				{
					file.Write(DateTime.Now.ToString("HH:mm:ss") + " ");
					lineStart = false;
				}
				file.Write(value);
				if (value == '\n')
				{
					lineStart = true;
					file.Flush();
				}
			}
		}
	}

	public static void Start()
	{
		try
		{
			string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "logs");
			System.IO.Directory.CreateDirectory(dir);
			foreach (string old in System.IO.Directory.GetFiles(dir, "server-*.log"))
			{
				if ((DateTime.Now - System.IO.File.GetLastWriteTime(old)).TotalDays > 14.0)
				{
					System.IO.File.Delete(old);
				}
			}
			System.IO.StreamWriter f = new System.IO.StreamWriter(System.IO.Path.Combine(dir, "server-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log"), append: true);
			Console.SetOut(new Tee(Console.Out, f));
		}
		catch (Exception ex)
		{
			Console.WriteLine("[log] File logging disabled: " + ex.Message);
		}
	}
}
