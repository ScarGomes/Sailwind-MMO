using System.Numerics;
using LiteNetLib;

namespace SailwindMP.Server;

internal class PlayerSession
{
	public NetPeer Peer;

	public int Id;

	public ulong SteamId;

	public string Name = "Sailor";

	public string BoatSig = "";

	public bool IsAdmin;

	public bool HasPos;

	public long RateWindowMs;

	public int RateCount;

	public int RateStrikes;

	public Vector3 RealPos;

	public int Slot;

	public long[] LastSentMs = new long[256];

	public string Region = "";

	public bool IsRegionAuth;

	public bool RegionAuthKnown;

	public long JoinSeq;

	public int BetterStreak;

	public long LastMetaMs;

	public bool MetaPending;

	public long LastMetaFlushMs;

	public int EffPing
	{
		get
		{
			int num = ((Peer != null) ? Peer.Ping : 0);
			if (num > 0)
			{
				return num * 2;
			}
			return 9999;
		}
	}
}
