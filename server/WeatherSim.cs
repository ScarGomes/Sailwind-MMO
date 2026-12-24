using System;
using System.Collections.Generic;
using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;

namespace SailwindMP.Server;

// Server-side wind and storm simulation, one state per weather region.
// Rules follow the game's own Wind / WanderingStorm logic (see SailwindMP_weather dumps).
internal static class WeatherSim
{
	private sealed class Profile
	{
		public float MagChaos;

		public float DirChaos;

		public Vector3 Trade;
	}

	private sealed class RegionState
	{
		public Profile P;

		public Vector3 Base;

		public Vector3 Target;

		public Vector3 Gust;

		public float ChangeTimer;

		public float GustTimer;

		public Vector3[] Storms = new Vector3[3];

		public bool StormsInit;

		public bool HasAnchor;

		public Vector3 AnchorPos;

		public float RecenterTimer = 1f;
	}

	private const float MinMagnitude = 6f;

	private const float MaxMagnitude = 18f;

	private const float ChangeBase = 40f;

	private const float TradeInfluence = 0.25f;

	private const float StormSpeed = 12f;

	private const float StormRecenterDistance = 44000f;

	private static readonly Dictionary<string, RegionState> States = new Dictionary<string, RegionState>();

	private static readonly Random Rng = new Random();

	private static long lastTickMs;

	private static float Range(float a, float b)
	{
		return a + (float)Rng.NextDouble() * (b - a);
	}

	private static Vector3 Norm(Vector3 v)
	{
		float num = v.Length();
		return (num > 0.0001f) ? (v / num) : Vector3.Zero;
	}

	private static Profile Pick(string key)
	{
		string text = (key ?? "").ToLowerInvariant();
		if (text.Contains("lagoon"))
		{
			return new Profile { MagChaos = 11f, DirChaos = 0.25f, Trade = Vector3.Zero };
		}
		if (text.Contains("emerald"))
		{
			return new Profile { MagChaos = 5f, DirChaos = 0.18f, Trade = Norm(new Vector3(-1f, 0f, -0.5f)) };
		}
		if (text.Contains("ankh"))
		{
			return new Profile { MagChaos = 3f, DirChaos = 0.14f, Trade = Norm(new Vector3(0.75f, 0f, 0.75f)) };
		}
		return new Profile { MagChaos = 8f, DirChaos = 0.21f, Trade = Norm(new Vector3(1f, 0f, 0.5f)) };
	}

	private static void NewWind(RegionState s)
	{
		Vector3 a = Norm(new Vector3(Range(-1f, 1f), 0f, Range(-1f, 1f)));
		Vector3 b = Norm(Vector3.Lerp(a, s.P.Trade, TradeInfluence));
		Vector3 v = Norm(Vector3.Lerp(Norm(s.Base), b, s.P.DirChaos));
		if (v == Vector3.Zero)
		{
			v = Norm(new Vector3(1f, 0f, -0.25f));
		}
		float num = s.Base.Length();
		float num2 = Range(num - s.P.MagChaos, num + s.P.MagChaos);
		num2 = Math.Clamp(num2, MinMagnitude, MaxMagnitude);
		s.Base = v * num2;
		s.Target = s.Base;
	}

	private static void UpdateState(RegionState s, float dt, bool hasAnchor, Vector3 anchor)
	{
		s.ChangeTimer -= dt;
		if (s.ChangeTimer <= 0f)
		{
			s.ChangeTimer = Range(ChangeBase * 0.5f, ChangeBase * 2f);
			NewWind(s);
		}
		s.GustTimer -= dt;
		if (s.GustTimer <= 0f)
		{
			s.GustTimer = 0.5f;
			s.Gust = s.Target * Range(0.67f, 1.33f);
		}
		s.HasAnchor = hasAnchor;
		s.AnchorPos = anchor;
		if (!hasAnchor)
		{
			return;
		}
		if (!s.StormsInit)
		{
			for (int i = 0; i < s.Storms.Length; i++)
			{
				float num = Range(0f, (float)Math.PI * 2f);
				float num2 = Range(8000f, 30000f);
				s.Storms[i] = new Vector3(anchor.X + MathF.Cos(num) * num2, 0f, anchor.Z + MathF.Sin(num) * num2);
			}
			s.StormsInit = true;
		}
		Vector3 vector = Norm(new Vector3(s.Base.X, 0f, s.Base.Z)) * (StormSpeed * dt);
		for (int j = 0; j < s.Storms.Length; j++)
		{
			s.Storms[j] += vector;
		}
		s.RecenterTimer -= dt;
		if (s.RecenterTimer > 0f)
		{
			return;
		}
		s.RecenterTimer = 1f;
		for (int k = 0; k < s.Storms.Length; k++)
		{
			Vector3 vector2 = s.Storms[k] - anchor;
			vector2.Y = 0f;
			if (vector2.Length() > StormRecenterDistance)
			{
				s.Storms[k] = SpawnStorm(s, anchor);
			}
		}
	}

	private static readonly List<Vector3> CurPts = new List<Vector3>();

	// A storm that reaches the limit dissipates and a new one forms upwind, far from every player.
	private static Vector3 SpawnStorm(RegionState s, Vector3 anchor)
	{
		Vector3 up = Norm(new Vector3(-s.Base.X, 0f, -s.Base.Z));
		if (up == Vector3.Zero)
		{
			up = new Vector3(-1f, 0f, 0f);
		}
		Vector3 best = anchor;
		for (int attempt = 0; attempt < 10; attempt++)
		{
			float ang = Range(-0.9f, 0.9f);
			float ca = MathF.Cos(ang);
			float sa = MathF.Sin(ang);
			Vector3 dir = new Vector3(up.X * ca - up.Z * sa, 0f, up.X * sa + up.Z * ca);
			float dist = Range(26000f, 40000f);
			best = new Vector3(anchor.X + dir.X * dist, 0f, anchor.Z + dir.Z * dist);
			bool ok = true;
			for (int i = 0; i < CurPts.Count; i++)
			{
				Vector3 d = CurPts[i] - best;
				d.Y = 0f;
				if (d.Length() < 18000f)
				{
					ok = false;
					break;
				}
			}
			if (ok)
			{
				break;
			}
		}
		return best;
	}

	private static void PutV(NetDataWriter w, Vector3 v)
	{
		w.Put(v.X);
		w.Put(v.Y);
		w.Put(v.Z);
	}

	public static string Describe(string region)
	{
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, RegionState> kv in States)
		{
			if (!string.IsNullOrEmpty(region) && kv.Key != region)
			{
				continue;
			}
			Vector3 b = kv.Value.Base;
			list.Add(kv.Key + ": wind " + b.Length().ToString("0.0") + " toward " + ((Math.Atan2(b.X, b.Z) * 180.0 / Math.PI + 360.0) % 360.0).ToString("0") + " deg, anchor=" + kv.Value.HasAnchor);
		}
		return (list.Count == 0) ? "No active region." : string.Join(" | ", list);
	}

	private static List<RegionState> Pickr(string region)
	{
		List<RegionState> list = new List<RegionState>();
		foreach (KeyValuePair<string, RegionState> kv in States)
		{
			if (string.IsNullOrEmpty(region) || kv.Key == region)
			{
				list.Add(kv.Value);
			}
		}
		return list;
	}

	public static int NewWindNow(string region)
	{
		List<RegionState> list = Pickr(region);
		foreach (RegionState s in list)
		{
			s.ChangeTimer = ChangeBase;
			Vector3 rd = Norm(new Vector3(Range(-1f, 1f), 0f, Range(-1f, 1f)));
			if (rd == Vector3.Zero)
			{
				rd = new Vector3(1f, 0f, 0f);
			}
			s.Base = rd * Range(MinMagnitude, MaxMagnitude);
			s.Target = s.Base;
			s.Gust = s.Base;
		}
		return list.Count;
	}

	public static int SetWind(string region, float angleDeg, float speed)
	{
		List<RegionState> list = Pickr(region);
		float a = angleDeg * (float)Math.PI / 180f;
		float m = Math.Clamp(speed, 0f, 40f);
		foreach (RegionState s in list)
		{
			s.Base = new Vector3(MathF.Sin(a), 0f, MathF.Cos(a)) * m;
			s.Target = s.Base;
			s.Gust = s.Base;
			s.ChangeTimer = 600f;
		}
		return list.Count;
	}

	public static int StormNear(string region, Vector3? pos, float dist)
	{
		List<RegionState> list = Pickr(region);
		foreach (RegionState s in list)
		{
			Vector3 c = pos ?? new Vector3(0f, 0f, 0f);
			if (!pos.HasValue && s.HasAnchor)
			{
				c = s.AnchorPos;
			}
			for (int i = 0; i < s.Storms.Length; i++)
			{
				float a = (float)Math.PI * 2f * i / s.Storms.Length;
				s.Storms[i] = new Vector3(c.X + MathF.Cos(a) * dist, 0f, c.Z + MathF.Sin(a) * dist);
			}
			s.StormsInit = true;
			s.RecenterTimer = 1f;
		}
		return list.Count;
	}

	public static void Reset()
	{
		States.Clear();
		lastTickMs = 0L;
	}

	public static void Tick(List<PlayerSession> players, long now, NetDataWriter w)
	{
		if (now - lastTickMs < 200)
		{
			return;
		}
		float dt = ((lastTickMs == 0L) ? 0.2f : Math.Min((float)(now - lastTickMs) / 1000f, 1f));
		lastTickMs = now;
		HashSet<string> hashSet = new HashSet<string>();
		for (int i = 0; i < players.Count; i++)
		{
			string region = players[i].Region;
			if (!string.IsNullOrEmpty(region))
			{
				hashSet.Add(region);
			}
		}
		foreach (string item in hashSet)
		{
			if (!States.TryGetValue(item, out var value))
			{
				value = new RegionState();
				value.P = Pick(item);
				value.Base = Norm(new Vector3(1f, 0f, -0.25f)) * 9f;
				value.Target = value.Base;
				value.Gust = value.Base;
				value.ChangeTimer = Range(10f, 30f);
				value.GustTimer = 0.5f;
				States[item] = value;
			}
			Vector3 zero = Vector3.Zero;
			int num = 0;
			CurPts.Clear();
			for (int j = 0; j < players.Count; j++)
			{
				if (players[j].Region == item && players[j].HasPos)
				{
					zero += players[j].RealPos;
					num++;
					CurPts.Add(players[j].RealPos);
				}
			}
			UpdateState(value, dt, num > 0, (num > 0) ? (zero / (float)num) : Vector3.Zero);
			w.Reset();
			w.Put((byte)14);
			PutV(w, value.Base);
			PutV(w, value.Target);
			PutV(w, value.Gust);
			w.Put((byte)value.Storms.Length);
			for (int k = 0; k < value.Storms.Length; k++)
			{
				w.Put(value.HasAnchor && value.StormsInit);
				if (value.HasAnchor && value.StormsInit)
				{
					PutV(w, value.Storms[k]);
				}
			}
			for (int l = 0; l < players.Count; l++)
			{
				PlayerSession playerSession = players[l];
				if (playerSession.Region == item && playerSession.Peer != null && playerSession.Peer.ConnectionState == ConnectionState.Connected)
				{
					Program.Send(playerSession.Peer, w, DeliveryMethod.Unreliable);
				}
			}
		}
	}
}
