using System;
using System.IO;
using System.Text;
using Steamworks;

namespace SailwindMP.Server;

internal static class SteamAuth
{
	public const uint AppId = 1764530u;

	public static bool Enabled;

	public static Action<ulong, EAuthSessionResponse, ulong> OnResult;

	private static Callback<ValidateAuthTicketResponse_t> cbValidate;

	private static Callback<SteamServersConnected_t> cbConnected;

	private static Callback<SteamServerConnectFailure_t> cbFailed;

	public static bool LoggedOn;

	private static bool selfTested;

	public static bool Init(ushort gamePort, ushort queryPort, out string error)
	{
		error = null;
		try
		{
			File.WriteAllText(Path.Combine(Environment.CurrentDirectory, "steam_appid.txt"), 1764530u.ToString());
			Environment.SetEnvironmentVariable("SteamAppId", 1764530u.ToString());
			Environment.SetEnvironmentVariable("SteamGameId", 1764530u.ToString());
			if (!GameServer.Init(0u, gamePort, queryPort, EServerMode.eServerModeAuthentication, "1.0.0.0"))
			{
				error = "GameServer.Init returned false (Steam could not start the game server interface).";
				return false;
			}
			cbValidate = Callback<ValidateAuthTicketResponse_t>.CreateGameServer(delegate(ValidateAuthTicketResponse_t r)
			{
				OnResult?.Invoke(r.m_SteamID.m_SteamID, r.m_eAuthSessionResponse, r.m_OwnerSteamID.m_SteamID);
			});
			cbConnected = Callback<SteamServersConnected_t>.CreateGameServer(delegate
			{
				LoggedOn = true;
				Console.WriteLine("[steam] Connected to Steam (anonymous game server).");
			});
			cbFailed = Callback<SteamServerConnectFailure_t>.CreateGameServer(delegate(SteamServerConnectFailure_t r)
			{
				LoggedOn = false;
				Console.WriteLine("[steam] Connection to Steam failed: " + r.m_eResult.ToString() + " (will keep retrying)");
			});
			SteamGameServer.SetModDir("sailwind");
			SteamGameServer.SetProduct(1764530u.ToString());
			SteamGameServer.SetGameDescription("Sailwind \"MMO\"");
			SteamGameServer.SetDedicatedServer(bDedicated: true);
			SteamGameServer.LogOnAnonymous();
			return true;
		}
		catch (DllNotFoundException ex)
		{
			error = "Steam native library not found (steam_api64.dll on Windows / libsteam_api.so on Linux must be next to the server executable): " + ex.Message;
			return false;
		}
		catch (Exception ex2)
		{
			error = ex2.GetType().Name + ": " + ex2.Message;
			return false;
		}
	}

	public static void Pump()
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			GameServer.RunCallbacks();
		}
		catch
		{
		}
	}

	public static EBeginAuthSessionResult Begin(byte[] ticket, ulong steamId)
	{
		CSteamID steamID = new CSteamID(steamId);
		if (!selfTested)
		{
			selfTested = true;
			try
			{
				byte[] array = new byte[234];
				new Random(1).NextBytes(array);
				CSteamID steamID2 = new CSteamID(76561197960265729uL);
				Console.WriteLine("[steam] self-test with a garbage ticket -> " + SteamGameServer.BeginAuthSession(array, array.Length, steamID2).ToString() + "  (expected: InvalidTicket; if it says DuplicateRequest the Steam binding itself is wrong)");
				SteamGameServer.EndAuthSession(steamID2);
			}
			catch (Exception ex)
			{
				Console.WriteLine("[steam] self-test failed: " + ex.Message);
			}
		}
		string text = BitConverter.ToString(ticket, 0, Math.Min(8, ticket.Length));
		string text2 = "?";
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			for (int i = 52; i + 4 <= ticket.Length && i < 92; i += 4)
			{
				stringBuilder.Append(BitConverter.ToUInt32(ticket, i)).Append(' ');
			}
			text2 = stringBuilder.ToString().Trim();
		}
		catch
		{
		}
		Console.WriteLine("[steam] auth v3: ticket " + ticket.Length + " bytes (" + text + ") for " + steamId + " | ticket dwords@52: [" + text2 + "] (the game AppID should be among them; server expects " + 1764530u + ") | logged on: " + LoggedOn);
		try
		{
			SteamGameServer.EndAuthSession(steamID);
		}
		catch
		{
		}
		EBeginAuthSessionResult eBeginAuthSessionResult = SteamGameServer.BeginAuthSession(ticket, ticket.Length, steamID);
		Console.WriteLine("[steam] BeginAuthSession -> " + eBeginAuthSessionResult);
		if (eBeginAuthSessionResult == EBeginAuthSessionResult.k_EBeginAuthSessionResultDuplicateRequest)
		{
			try
			{
				SteamGameServer.EndAuthSession(steamID);
			}
			catch
			{
			}
			eBeginAuthSessionResult = SteamGameServer.BeginAuthSession(ticket, ticket.Length, steamID);
			Console.WriteLine("[steam] BeginAuthSession (2nd try) -> " + eBeginAuthSessionResult);
		}
		return eBeginAuthSessionResult;
	}

	public static void End(ulong steamId)
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			SteamGameServer.EndAuthSession(new CSteamID(steamId));
		}
		catch
		{
		}
	}

	public static bool DefinitelyNoLicense(ulong steamId)
	{
		try
		{
			return SteamGameServer.UserHasLicenseForApp(new CSteamID(steamId), new AppId_t(1764530u)) == EUserHasLicenseForAppResult.k_EUserHasLicenseResultDoesNotHaveLicense;
		}
		catch
		{
			return false;
		}
	}

	public static void Shutdown()
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			SteamGameServer.LogOff();
			GameServer.Shutdown();
		}
		catch
		{
		}
	}
}
