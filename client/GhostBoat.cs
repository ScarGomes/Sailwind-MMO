using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SailwindMP;

public class GhostBoat
{
	private struct BoatSnap
	{
		public float T;

		public Vector3 Real;

		public float Rel;

		public Quaternion Rot;
	}

	private struct PlayerSnap
	{
		public float T;

		public Vector3 Pos;

		public float Yaw;

		public bool Local;
	}

	public struct Box
	{
		public Vector3 Center;

		public Quaternion Rot;

		public Vector3 Half;
	}

	private class SailSlot
	{
		public Transform T;

		public Component SailComp;

		public FieldInfo UnrollField;

		public Cloth Cloth;

		public float StaticMult = 1f;

		public float Unroll;

		public float TargetUnroll;

		public Quaternion TargetRot = Quaternion.identity;

		public bool GotState;

		public bool ClothOn = true;

		public float LastSet = -99f;
	}

	private class SailSigItem
	{
		public string MastPath = "";

		public string SailName = "";

		public int ColorIndex = -1;

		public int PrefabIndex = -1;

		public float InstallOffset;

		public bool HasScale;

		public Vector3 Scale = Vector3.one;
	}

	private class ParsedSig
	{
		public int SceneIndex = -1;

		public string CleanBoatName = "";

		public int RandomSeed = -1;

		public readonly HashSet<string> ActiveParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		public readonly List<SailSigItem> Sails = new List<SailSigItem>();

		public int[] Paint;
	}

	private const float AvatarFeetOffsetY = -0.95f;

	private const float InterpDelay = 0.13f;

	private const float MaxExtrapolation = 0.25f;

	private const int MaxSnapshots = 32;

	private const float TeleportDistance = 400f;

	private const float ClothDistance = 150f;

	private const float FarLodDistance = 1200f;

	private float farLodAcc;

	private Renderer[] hullRenderers;

	private bool shadowsOn = true;

	private float shadowTimer;

	private const float ShadowDistance = 150f;

	public readonly int Id;

	public string Name;

	public string BoatSig;

	public bool Allowed;

	public static int BuildBudget = 2;

	private bool modelDirty = true;

		private float sailMismatchSince = -1f;

		private float sailHealTimer;

		private bool clothReset;

	private float unloadedFor;

	private GameObject root;

	private GameObject avatarRoot;

	private GameObject boatVisual;

	private Transform rudderTransform;

	private Transform wheelTransform;

	private readonly List<SailSlot> sailSlots = new List<SailSlot>();

	private readonly WaterSampler water = new WaterSampler();

	private bool hasClock;

	private float clockOffset;

	private bool hasSmoothPos;

	private Vector3 smoothPos;

	private Quaternion smoothRot = Quaternion.identity;

	private bool hasLastTs;

	private float lastTs;

	private readonly List<BoatSnap> boatSnaps = new List<BoatSnap>();

	private readonly List<PlayerSnap> playerSnaps = new List<PlayerSnap>();

	private bool hasBoat;

	private bool hasPlayer;

	private Quaternion targetRudder = Quaternion.identity;

	private Quaternion targetWheel = Quaternion.identity;

	private bool gotRudder;

	private Vector3 boatVelocity;

	private bool avatarWasLocal;

	private Vector3 avatarSmoothLocal;

	private bool avatarInit;

	private float clothTimer;

	private static Box myBox;

	private static bool hasMyBox;

	private Bounds localHull;

	private bool hasLocalHull;

	private float overlapHideUntil;

	private float avatarInsideUntil;

	private const float OverlapShrink = 0.85f;

	private const float OverlapShowDelay = 0.6f;

	private static readonly Dictionary<string, GameObject> sailTemplateCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

	private static BoatRefs[] cachedBoatRefs;

	private static float nextBoatRefsCacheTime;

	private static readonly string[] hullExclude = new string[12]
	{
		"mast", "boom", "yard", "spar", "flag", "rig", "gaff", "sail", "rope", "anchor",
		"rail", "pole"
	};

	private static BoatRefs[] cachedAllBoatRefs;

	private static float nextAllBoatRefs;

	private Transform randomSrc;

	private AvatarRig rig;

	private byte[] pendingLook;

	private bool rigDirty = true;

	private float nextRigTry;

	private Vector3 avLastPos;

	private bool avHasLast;

	private float avSpeed;

	private bool poseCrouch;

	private bool poseSwim;

	private float avLodAcc;

	private int avLodFrame;

	private float avGroundDy;

	private float avGroundTarget;

	public bool IsVisible { get; private set; }

	public bool HasBoat => hasBoat;

	public bool IsLoaded
	{
		get
		{
			if (Allowed)
			{
				return (Object)(object)boatVisual != (Object)null;
			}
			return false;
		}
	}

	public bool HasPosition { get; private set; }

	public Vector3 LastRealPosition { get; private set; }

	public int SailSlotCount => sailSlots.Count;

	public bool PlayerOffBoat
	{
		get
		{
			if (hasPlayer && playerSnaps.Count > 0)
			{
				return !playerSnaps[playerSnaps.Count - 1].Local;
			}
			return false;
		}
	}

	public bool IsSwimming => poseSwim;

	public string BoatTitle
	{
		get
		{
			if (string.IsNullOrEmpty(BoatSig))
			{
				return "";
			}
			string[] array = BoatSig.Split(new char[1] { '|' });
			foreach (string text in array)
			{
				if (text.StartsWith("NAME:"))
				{
					return text.Substring(5).Trim();
				}
			}
			return "";
		}
	}

	public bool TryGetTagPos(out Vector3 p)
	{
		p = Vector3.zero;
		if ((Object)(object)root == (Object)null || !IsVisible || !Allowed || (Object)(object)boatVisual == (Object)null || !boatVisual.activeSelf)
		{
			return false;
		}
		p = root.transform.position + Vector3.up * 9f;
		return true;
	}

	public bool TryGetLocalPos(out Vector3 p)
	{
		p = Vector3.zero;
		if (hasBoat && boatSnaps.Count > 0)
		{
			p = MPPlugin.ToLocal(boatSnaps[boatSnaps.Count - 1].Real);
			return true;
		}
		if (hasPlayer && playerSnaps.Count > 0)
		{
			p = MPPlugin.ToLocal(playerSnaps[playerSnaps.Count - 1].Pos);
			return true;
		}
		return false;
	}

	public static void SetMyBox(Vector3 center, Quaternion rot, Vector3 half)
	{
		myBox = new Box
		{
			Center = center,
			Rot = rot,
			Half = half
		};
		hasMyBox = true;
	}

	public static void ClearMyBox()
	{
		hasMyBox = false;
	}

	private bool AvatarInsideMyBoat()
	{
		if (!hasMyBox || (Object)(object)avatarRoot == (Object)null)
		{
			return false;
		}
		Quaternion val = Quaternion.Inverse(myBox.Rot);
		Vector3 position = avatarRoot.transform.position;
		Vector3 val2 = myBox.Half + Vector3.one * 0.1f;
		bool flag = false;
		float[] array = new float[3] { 0.15f, 1f, 1.75f };
		for (int i = 0; i < array.Length; i++)
		{
			if (flag)
			{
				break;
			}
			Vector3 val3 = val * (position + Vector3.up * array[i] - myBox.Center);
			flag = Mathf.Abs(val3.x) <= val2.x && Mathf.Abs(val3.y) <= val2.y && Mathf.Abs(val3.z) <= val2.z;
		}
		if (flag)
		{
			avatarInsideUntil = Time.unscaledTime + 0.35f;
		}
		return Time.unscaledTime < avatarInsideUntil;
	}

	public GhostBoat(int id, string name, string boatSig)
	{
		Id = id;
		Name = (string.IsNullOrEmpty(name) ? ("Player " + id) : name);
		BoatSig = boatSig ?? "";
		AvatarParseSig(BoatSig);
		ParseLamps(BoatSig);
		root = new GameObject("SailwindMP_Ghost_" + id);
		Object.DontDestroyOnLoad((Object)(object)root);
		BuildAvatar();
		modelDirty = true;
	}

	public void UpdateMeta(string name, string boatSig)
	{
		if (!string.IsNullOrEmpty(name))
		{
			Name = name;
		}
		string text = boatSig ?? "";
		AvatarParseSig(text);
		bool num = StripAvatarSig(text) != StripAvatarSig(BoatSig);
		BoatSig = text;
		ParseLamps(text);
		if (num)
		{
			modelDirty = true;
		}
	}

	public void PushState(float ts, bool hasBoatNow, Vector3 real, float rel, Quaternion rot, bool hasPlayerNow, bool isPlayerLocal, Vector3 pPos, float pyaw, Quaternion rudderRot, Quaternion wheelRot, float[] unrolls, Quaternion[] sailRots)
	{
		if (hasLastTs && ts <= lastTs)
		{
			return;
		}
		hasLastTs = true;
		lastTs = ts;
		float num = Time.realtimeSinceStartup - ts;
		if (!hasClock || num < clockOffset)
		{
			clockOffset = num;
			hasClock = true;
		}
		else
		{
			clockOffset += (num - clockOffset) * 0.02f;
		}
		hasBoat = hasBoatNow;
		Vector3 val;
		if (hasBoatNow)
		{
			if (boatSnaps.Count > 0)
			{
				val = real - boatSnaps[boatSnaps.Count - 1].Real;
				if (val.sqrMagnitude > 160000f)
				{
					boatSnaps.Clear();
				}
			}
			boatSnaps.Add(new BoatSnap
			{
				T = ts,
				Real = real,
				Rel = rel,
				Rot = rot
			});
			if (boatSnaps.Count > 32)
			{
				boatSnaps.RemoveAt(0);
			}
		}
		else
		{
			boatSnaps.Clear();
		}
		hasPlayer = hasPlayerNow;
		if (hasPlayerNow)
		{
			if (playerSnaps.Count > 0)
			{
				PlayerSnap playerSnap = playerSnaps[playerSnaps.Count - 1];
				if (playerSnap.Local != isPlayerLocal)
				{
					goto IL_017a;
				}
				if (!isPlayerLocal)
				{
					val = pPos - playerSnap.Pos;
					if (val.sqrMagnitude > 160000f)
					{
						goto IL_017a;
					}
				}
			}
			goto IL_0185;
		}
		playerSnaps.Clear();
		goto IL_01e5;
		IL_017a:
		playerSnaps.Clear();
		goto IL_0185;
		IL_01e5:
		if (hasBoatNow && (!hasPlayerNow || isPlayerLocal))
		{
			LastRealPosition = real;
			HasPosition = true;
		}
		else if (hasPlayerNow && !isPlayerLocal)
		{
			LastRealPosition = pPos;
			HasPosition = true;
		}
		targetRudder = rudderRot;
		targetWheel = wheelRot;
		gotRudder = true;
		if (unrolls == null || sailRots == null)
		{
			return;
		}
		if (unrolls.Length != sailSlots.Count)
		{
			if (sailMismatchSince < 0f)
			{
				sailMismatchSince = Time.unscaledTime;
			}
			else if (Time.unscaledTime - sailMismatchSince > 6f && (Object)(object)boatVisual != (Object)null)
			{
				Debug.LogWarning((object)("Sailwind \"MMO\": sail count mismatch for ghost " + Id + " (slots " + sailSlots.Count + ", packet " + unrolls.Length + "): rebuilding the boat model."));
				sailMismatchSince = Time.unscaledTime + 25f;
				modelDirty = true;
			}
		}
		else
		{
			sailMismatchSince = -1f;
		}
		int sailCount = Mathf.Min(sailSlots.Count, Mathf.Min(unrolls.Length, sailRots.Length));
		for (int i = 0; i < sailCount; i++)
		{
			SailSlot sailSlot = sailSlots[i];
			sailSlot.TargetUnroll = Mathf.Clamp01(unrolls[i]);
			sailSlot.TargetRot = sailRots[i];
			if (!sailSlot.GotState)
			{
				sailSlot.Unroll = sailSlot.TargetUnroll;
				sailSlot.GotState = true;
				if ((Object)(object)sailSlot.T != (Object)null)
				{
					sailSlot.T.localRotation = sailSlot.TargetRot;
				}
			}
		}
		return;
		IL_0185:
		playerSnaps.Add(new PlayerSnap
		{
			T = ts,
			Pos = pPos,
			Yaw = pyaw,
			Local = isPlayerLocal
		});
		if (playerSnaps.Count > 32)
		{
			playerSnaps.RemoveAt(0);
		}
		goto IL_01e5;
	}

	public void Tick(float dt, Vector3 myLocalPos, bool hasRefPos, float maxRenderDist)
	{
		if ((Object)(object)root == (Object)null)
		{
			return;
		}
		LogVisibilityChange(myLocalPos);
		if (!Allowed)
		{
			IsVisible = false;
			if ((Object)(object)boatVisual != (Object)null)
			{
				if (boatVisual.activeSelf)
				{
					boatVisual.SetActive(false);
				}
				unloadedFor += dt;
				if (unloadedFor > 10f)
				{
					Object.Destroy((Object)(object)boatVisual);
					boatVisual = null;
					ReleasePaint();
					sailSlots.Clear();
					rudderTransform = null;
					wheelTransform = null;
					hasLocalHull = false;
					modelDirty = true;
				}
			}
			if ((Object)(object)avatarRoot != (Object)null && avatarRoot.activeSelf)
			{
				avatarRoot.SetActive(false);
			}
			return;
		}
		unloadedFor = 0f;
		if (retryModelAt > 0f && Time.unscaledTime >= retryModelAt)
		{
			retryModelAt = Time.unscaledTime + 10f;
			// rebuild only when it would change something, so a substitute boat does not blink
			ParsedSig wanted = ParseSignature(BoatSig);
			if ((Object)(object)boatVisual == (Object)null || wanted.RandomSeed >= 0 || (Object)(object)FindExactBoatSource(wanted) != (Object)null)
			{
				modelDirty = true;
			}
		}
		if (modelDirty)
		{
			if (BuildBudget <= 0)
			{
				return;
			}
			BuildBudget--;
			modelDirty = false;
			BuildBoatModel();
		}
		if (!hasClock)
		{
			return;
		}
		Vector3 val;
		if (hasRefPos && (Object)(object)boatVisual != (Object)null)
		{
			val = root.transform.position - myLocalPos;
			if (val.sqrMagnitude > 1440000f)
			{
				farLodAcc += dt;
				if (farLodAcc < 0.1f)
				{
					return;
				}
				dt = farLodAcc;
				farLodAcc = 0f;
			}
		}
		float rt = Time.realtimeSinceStartup - clockOffset - 0.13f;
		Vector3 val2 = root.transform.position;
		bool flag = false;
		if (hasBoat && SampleBoat(rt, out var real, out var rel, out var rot, out boatVelocity))
		{
			val2 = MPPlugin.ToLocal(real);
			if (!float.IsNaN(rel))
			{
				float num = water.Height(val2);
				if (!float.IsNaN(num))
				{
					val2.y = rel + num;
				}
			}
			if (!hasSmoothPos || (val2 - smoothPos).sqrMagnitude > 900f)
			{
				smoothPos = val2;
				smoothRot = rot;
				hasSmoothPos = true;
			}
			else
			{
				float sk = 1f - Mathf.Exp(-Mathf.Min(dt, 0.1f) * 22f);
				smoothPos = Vector3.Lerp(smoothPos, val2, sk);
				smoothRot = Quaternion.Slerp(smoothRot, rot, sk);
			}
			val2 = smoothPos;
			root.transform.position = val2;
			root.transform.rotation = smoothRot;
			flag = true;
		}
		bool flag2 = true;
		if (hasRefPos && maxRenderDist > 0f)
		{
			val = (flag ? val2 : ((hasPlayer && playerSnaps.Count > 0 && !playerSnaps[playerSnaps.Count - 1].Local) ? MPPlugin.ToLocal(playerSnaps[playerSnaps.Count - 1].Pos) : val2)) - myLocalPos;
			flag2 = val.sqrMagnitude <= maxRenderDist * maxRenderDist;
		}
		IsVisible = flag2 && (hasBoat || hasPlayer);
		if (flag && hasLocalHull && hasMyBox)
		{
			Box a = new Box
			{
				Center = root.transform.TransformPoint(localHull.center),
				Rot = root.transform.rotation,
				Half = localHull.extents * 0.85f
			};
			Box b = new Box
			{
				Center = myBox.Center,
				Rot = myBox.Rot,
				Half = myBox.Half * 0.85f
			};
			if (BoxesOverlap(a, b))
			{
				overlapHideUntil = Time.unscaledTime + 0.6f;
			}
		}
		bool flag3 = Time.unscaledTime < overlapHideUntil;
		if ((Object)(object)boatVisual != (Object)null)
		{
			bool flag4 = flag2 && flag && !flag3;
			if (boatVisual.activeSelf != flag4)
			{
				boatVisual.SetActive(flag4);
				if (flag4)
				{
					clothReset = true;
				}
			}
		}
		bool flag5 = flag2 && hasPlayer && playerSnaps.Count > 0;
		if (!flag2)
		{
			if ((Object)(object)avatarRoot != (Object)null && avatarRoot.activeSelf)
			{
				avatarRoot.SetActive(false);
			}
			return;
		}
		if (flag5)
		{
			UpdateAvatar(rt, dt, flag);
		}
		bool flag6 = flag5 && !AvatarInsideMyBoat();
		if ((Object)(object)avatarRoot != (Object)null && avatarRoot.activeSelf != flag6)
		{
			avatarRoot.SetActive(flag6);
		}
		if (flag && (Object)(object)boatVisual != (Object)null)
		{
			UpdateBoatParts(dt, myLocalPos);
		}
	}

	private bool SampleBoat(float rt, out Vector3 real, out float rel, out Quaternion rot, out Vector3 vel)
	{
		real = Vector3.zero;
		rel = float.NaN;
		rot = Quaternion.identity;
		vel = Vector3.zero;
		int count = boatSnaps.Count;
		if (count == 0)
		{
			return false;
		}
		BoatSnap boatSnap = boatSnaps[count - 1];
		if (count >= 2)
		{
			BoatSnap boatSnap2 = boatSnaps[count - 2];
			float num = boatSnap.T - boatSnap2.T;
			if (num > 0.001f)
			{
				vel = (boatSnap.Real - boatSnap2.Real) / num;
			}
		}
		while (boatSnaps.Count > 2 && boatSnaps[1].T < rt - 0.5f)
		{
			boatSnaps.RemoveAt(0);
		}
		count = boatSnaps.Count;
		if (count == 1 || rt <= boatSnaps[0].T)
		{
			BoatSnap boatSnap3 = boatSnaps[0];
			real = boatSnap3.Real;
			rel = boatSnap3.Rel;
			rot = boatSnap3.Rot;
			return true;
		}
		if (rt >= boatSnap.T)
		{
			float num2 = Mathf.Min(rt - boatSnap.T, 0.25f);
			real = boatSnap.Real + vel * num2;
			rel = boatSnap.Rel;
			rot = boatSnap.Rot;
			return true;
		}
		int num3 = count - 2;
		while (num3 > 0 && boatSnaps[num3].T > rt)
		{
			num3--;
		}
		BoatSnap boatSnap4 = boatSnaps[num3];
		BoatSnap boatSnap5 = boatSnaps[num3 + 1];
		float num4 = Mathf.Clamp01((rt - boatSnap4.T) / Mathf.Max(0.0001f, boatSnap5.T - boatSnap4.T));
		real = Vector3.Lerp(boatSnap4.Real, boatSnap5.Real, num4);
		rot = Quaternion.Slerp(boatSnap4.Rot, boatSnap5.Rot, num4);
		rel = ((float.IsNaN(boatSnap4.Rel) || float.IsNaN(boatSnap5.Rel)) ? float.NaN : Mathf.Lerp(boatSnap4.Rel, boatSnap5.Rel, num4));
		return true;
	}

	private bool SamplePlayer(float rt, out Vector3 pos, out float yaw, out bool local)
	{
		pos = Vector3.zero;
		yaw = 0f;
		local = false;
		if (playerSnaps.Count == 0)
		{
			return false;
		}
		while (playerSnaps.Count > 2 && playerSnaps[1].T < rt - 0.5f)
		{
			playerSnaps.RemoveAt(0);
		}
		int count = playerSnaps.Count;
		PlayerSnap playerSnap = playerSnaps[count - 1];
		local = playerSnap.Local;
		if (count == 1 || rt <= playerSnaps[0].T)
		{
			PlayerSnap playerSnap2 = playerSnaps[0];
			pos = playerSnap2.Pos;
			yaw = playerSnap2.Yaw;
			return true;
		}
		if (rt >= playerSnap.T)
		{
			pos = playerSnap.Pos;
			yaw = playerSnap.Yaw;
			return true;
		}
		int num = count - 2;
		while (num > 0 && playerSnaps[num].T > rt)
		{
			num--;
		}
		PlayerSnap playerSnap3 = playerSnaps[num];
		PlayerSnap playerSnap4 = playerSnaps[num + 1];
		float num2 = Mathf.Clamp01((rt - playerSnap3.T) / Mathf.Max(0.0001f, playerSnap4.T - playerSnap3.T));
		pos = Vector3.Lerp(playerSnap3.Pos, playerSnap4.Pos, num2);
		yaw = Mathf.LerpAngle(playerSnap3.Yaw, playerSnap4.Yaw, num2);
		return true;
	}

	private void UpdateAvatar(float rt, float dt, bool boatOk)
	{
		if (!SamplePlayer(rt, out var pos, out var yaw, out var local) || (local && !boatOk))
		{
			return;
		}
		Vector3 val2;
		Quaternion rotation;
		if (local)
		{
			Vector3 val = pos + new Vector3(0f, -0.95f, 0f);
			if (!avatarInit || !avatarWasLocal)
			{
				avatarSmoothLocal = val;
				avatarInit = true;
			}
			else
			{
				avatarSmoothLocal = Vector3.Lerp(avatarSmoothLocal, val, 1f - Mathf.Exp((0f - dt) * 20f));
			}
			val2 = root.transform.TransformPoint(avatarSmoothLocal);
			rotation = root.transform.rotation * Quaternion.Euler(0f, yaw, 0f);
		}
		else
		{
			val2 = MPPlugin.ToLocal(pos) + new Vector3(0f, -0.95f, 0f);
			rotation = Quaternion.Euler(0f, yaw, 0f);
			avatarInit = false;
		}
		avatarWasLocal = local;
		avatarRoot.transform.position = val2;
		avatarRoot.transform.rotation = rotation;
		AvatarAfterUpdate(dt, local ? avatarSmoothLocal : val2);
	}

	private void UpdateBoatParts(float dt, Vector3 myLocalPos)
	{
		float num = 1f - Mathf.Exp((0f - dt) * 14f);
		if (gotRudder)
		{
			if ((Object)(object)rudderTransform != (Object)null)
			{
				rudderTransform.localRotation = Quaternion.Slerp(rudderTransform.localRotation, targetRudder, num);
			}
			if ((Object)(object)wheelTransform != (Object)null)
			{
				wheelTransform.localRotation = Quaternion.Slerp(wheelTransform.localRotation, targetWheel, num);
			}
		}
		shadowTimer -= dt;
		Vector3 val;
		if (shadowTimer <= 0f && hullRenderers != null)
		{
			shadowTimer = 0.5f;
			val = root.transform.position - myLocalPos;
			float sqrMagnitude = val.sqrMagnitude;
			bool flag = (shadowsOn ? (sqrMagnitude < 32400f) : (sqrMagnitude < 22500f));
			if (flag != shadowsOn)
			{
				shadowsOn = flag;
				ShadowCastingMode shadowCastingMode = (ShadowCastingMode)(flag ? 1 : 0);
				for (int i = 0; i < hullRenderers.Length; i++)
				{
					if ((Object)(object)hullRenderers[i] != (Object)null)
					{
						hullRenderers[i].shadowCastingMode = shadowCastingMode;
					}
				}
			}
		}
		sailHealTimer -= dt;
		bool sailHeal = sailHealTimer <= 0f;
		if (sailHeal)
		{
			sailHealTimer = 4f;
		}
		clothTimer -= dt;
		bool flag2 = clothTimer <= 0f;
		if (flag2)
		{
			clothTimer = 0.15f;
		}
		val = root.transform.position - myLocalPos;
		bool flag3 = val.sqrMagnitude < 22500f;
		UpdateLamps(val.magnitude);
		Vector3 val2 = Vector3.zero;
		if (flag2 && flag3)
		{
			val2 = Wind.currentWind - boatVelocity;
		}
		if (flag2)
		{
			foreach (FlagSlot flagSlot in flags)
			{
				Cloth cloth = flagSlot.Cloth;
				if ((Object)(object)cloth == (Object)null)
				{
					continue;
				}
				if (cloth.enabled != flag3)
				{
					cloth.enabled = flag3;
					if (flag3)
					{
						cloth.ClearTransformMotion();
					}
				}
				if (flag3)
				{
					cloth.externalAcceleration = val2 * flagSlot.Multiplier;
				}
			}
		}
		for (int j = 0; j < sailSlots.Count; j++)
		{
			SailSlot sailSlot = sailSlots[j];
			if (clothReset && j == 0)
			{
				foreach (FlagSlot flagSlot in flags)
				{
					if ((Object)(object)flagSlot.Cloth != (Object)null && flagSlot.Cloth.enabled)
					{
						flagSlot.Cloth.ClearTransformMotion();
					}
				}
			}
			if ((Object)(object)sailSlot.T == (Object)null || !sailSlot.GotState)
			{
				continue;
			}
			if (sailHeal)
			{
				sailSlot.LastSet = -99f;
			}
			if (clothReset && (Object)(object)sailSlot.Cloth != (Object)null && sailSlot.Cloth.enabled)
			{
				sailSlot.Cloth.ClearTransformMotion();
			}
			sailSlot.T.localRotation = Quaternion.Slerp(sailSlot.T.localRotation, sailSlot.TargetRot, num);
			sailSlot.Unroll = Mathf.Lerp(sailSlot.Unroll, sailSlot.TargetUnroll, 1f - Mathf.Exp((0f - dt) * 10f));
			if (sailSlot.UnrollField != null && (Object)(object)sailSlot.SailComp != (Object)null && Mathf.Abs(sailSlot.Unroll - sailSlot.LastSet) > 0.003f)
			{
				sailSlot.LastSet = sailSlot.Unroll;
				try
				{
					sailSlot.UnrollField.SetValue(sailSlot.SailComp, sailSlot.Unroll);
				}
				catch
				{
				}
			}
			if ((Object)(object)sailSlot.Cloth != (Object)null && flag2)
			{
				if (sailSlot.ClothOn != flag3 || sailSlot.Cloth.enabled != flag3)
				{
					sailSlot.ClothOn = flag3;
					sailSlot.Cloth.enabled = flag3;
					if (flag3)
					{
						sailSlot.Cloth.ClearTransformMotion();
					}
				}
				if (flag3 && sailSlot.Cloth.enabled)
				{
					sailSlot.Cloth.externalAcceleration = val2 * (sailSlot.StaticMult * sailSlot.Unroll);
				}
				}
				}
				clothReset = false;
	}

	private void BuildAvatar()
	{
		int id = Id;
		avatarRoot = new GameObject("SailwindMP_Avatar_" + id);
		Object.DontDestroyOnLoad((Object)(object)avatarRoot);
		GameObject obj = GameObject.CreatePrimitive((PrimitiveType)2);
		((Object)obj).name = "Body";
		obj.transform.SetParent(avatarRoot.transform, false);
		obj.transform.localPosition = new Vector3(0f, 0.85f, 0f);
		obj.transform.localScale = new Vector3(0.42f, 0.85f, 0.42f);
		Object.Destroy((Object)(object)obj.GetComponent<Collider>());
		Renderer component = obj.GetComponent<Renderer>();
		if ((Object)(object)component != (Object)null)
		{
			component.material.color = new Color(0.18f, 0.45f, 0.85f, 1f);
		}
		GameObject obj2 = GameObject.CreatePrimitive((PrimitiveType)0);
		((Object)obj2).name = "Head";
		obj2.transform.SetParent(avatarRoot.transform, false);
		obj2.transform.localPosition = new Vector3(0f, 1.92f, 0f);
		obj2.transform.localScale = new Vector3(0.36f, 0.4f, 0.36f);
		Object.Destroy((Object)(object)obj2.GetComponent<Collider>());
		Renderer component2 = obj2.GetComponent<Renderer>();
		if ((Object)(object)component2 != (Object)null)
		{
			component2.material.color = new Color(0.92f, 0.78f, 0.64f, 1f);
		}
		avatarRoot.SetActive(false);
	}

	private readonly List<Material> paintMaterials = new List<Material>();

	private void ReleasePaint()
	{
		foreach (Material material in paintMaterials)
		{
			if ((Object)(object)material != (Object)null)
			{
				Object.Destroy((Object)(object)material);
			}
		}
		paintMaterials.Clear();
	}

	private void BuildBoatModel()
	{
		if ((Object)(object)boatVisual != (Object)null)
		{
			Object.Destroy((Object)(object)boatVisual);
			boatVisual = null;
		}
		ReleasePaint();
		sailSlots.Clear();
		flags.Clear();
		rudderTransform = null;
		wheelTransform = null;
		hasLocalHull = false;
		retryModelAt = 0f;
		if (StripAvatarSig(BoatSig).Length == 0)
		{
			return; // boat description not received yet: UpdateMeta rebuilds when it arrives
		}
		ParsedSig parsedSig = ParseSignature(BoatSig);
		if (parsedSig.RandomSeed >= 0)
		{
			parsedSig = ResolveRandomBoat(parsedSig);
		}
		Transform val = FindExactBoatSource(parsedSig);
		if ((Object)(object)val == (Object)null)
		{
			retryModelAt = Time.unscaledTime + 10f;
			val = FindSubstituteBoat();
			if (BoatSig != loggedMissingSig)
			{
				loggedMissingSig = BoatSig;
				Debug.LogWarning((object)("Sailwind \"MMO\": boat model not found for ghost " + Id + ", using " + (((Object)(object)val != (Object)null) ? ((Object)val).name : "nothing") + " and retrying. Signature: " + BoatSig));
			}
			if ((Object)(object)val == (Object)null)
			{
				return;
			}
		}
		boatVisual = new GameObject("GhostHull_" + ((Object)val).name);
		boatVisual.transform.SetParent(root.transform, false);
		boatVisual.SetActive(false);
		HashSet<Transform> hashSet = new HashSet<Transform>();
		MonoBehaviour[] componentsInChildren = ((Component)val).GetComponentsInChildren<MonoBehaviour>(true);
		foreach (MonoBehaviour val2 in componentsInChildren)
		{
			if (!((Object)(object)val2 == (Object)null) && !(((object)val2).GetType().Name != "Mast"))
			{
				Transform val3 = ((Component)val2).transform;
				while ((Object)(object)val3 != (Object)null && (Object)(object)val3 != (Object)(object)val)
				{
					hashSet.Add(val3);
					val3 = val3.parent;
				}
			}
		}
		CloneNode(val, boatVisual.transform, noRenderers: false, hashSet);
		CloneClipMasks(val, boatVisual.transform);
		CloneFlags(val, boatVisual.transform);
		ApplyParts(boatVisual, parsedSig, val);
		ApplyPaint(boatVisual, parsedSig, val);
		AttachSails(boatVisual, parsedSig);
		boatVisual.SetActive(true);
		hullRenderers = boatVisual.GetComponentsInChildren<Renderer>(true);
		shadowsOn = true;
		hasLocalHull = HullBounds(boatVisual.transform, out localHull);
		Transform[] componentsInChildren2 = boatVisual.GetComponentsInChildren<Transform>(true);
		foreach (Transform val4 in componentsInChildren2)
		{
			string text = ((Object)val4).name.ToLowerInvariant();
			if ((Object)(object)rudderTransform == (Object)null && text == "rudder")
			{
				rudderTransform = val4;
			}
			else if ((Object)(object)wheelTransform == (Object)null && text.Contains("wheel"))
			{
				wheelTransform = val4;
			}
		}
	}

	public static bool HullBounds(Transform root, out Bounds bounds)
	{
		bounds = new Bounds(Vector3.zero, Vector3.zero);
		bool flag = false;
		MeshFilter[] componentsInChildren = ((Component)root).GetComponentsInChildren<MeshFilter>(false);
		foreach (MeshFilter val in componentsInChildren)
		{
			if ((Object)(object)val == (Object)null || (Object)(object)val.sharedMesh == (Object)null)
			{
				continue;
			}
			MeshRenderer component = ((Component)val).GetComponent<MeshRenderer>();
			if ((Object)(object)component == (Object)null || !((Renderer)component).enabled)
			{
				continue;
			}
			string text = ((Object)val).name.ToLowerInvariant();
			bool flag2 = false;
			for (int j = 0; j < hullExclude.Length; j++)
			{
				if (text.Contains(hullExclude[j]))
				{
					flag2 = true;
					break;
				}
			}
			if (flag2)
			{
				continue;
			}
			Bounds bounds2 = val.sharedMesh.bounds;
			for (int k = 0; k < 8; k++)
			{
				Vector3 val2 = bounds2.center + Vector3.Scale(bounds2.extents, new Vector3((float)(((k & 1) != 0) ? 1 : (-1)), (float)(((k & 2) != 0) ? 1 : (-1)), (float)(((k & 4) != 0) ? 1 : (-1))));
				Vector3 val3 = root.InverseTransformPoint(((Component)val).transform.TransformPoint(val2));
				if (!flag)
				{
					bounds = new Bounds(val3, Vector3.zero);
					flag = true;
				}
				else
				{
					bounds.Encapsulate(val3);
				}
			}
		}
		if (flag)
		{
			Vector3 extents = bounds.extents;
			return extents.sqrMagnitude > 0.25f;
		}
		return false;
	}

	private static bool BoxesOverlap(Box a, Box b)
	{
		Vector3[] array = (Vector3[])(object)new Vector3[3]
		{
			a.Rot * Vector3.right,
			a.Rot * Vector3.up,
			a.Rot * Vector3.forward
		};
		Vector3[] array2 = (Vector3[])(object)new Vector3[3]
		{
			b.Rot * Vector3.right,
			b.Rot * Vector3.up,
			b.Rot * Vector3.forward
		};
		float[] hA = new float[3]
		{
			a.Half.x,
			a.Half.y,
			a.Half.z
		};
		float[] hB = new float[3]
		{
			b.Half.x,
			b.Half.y,
			b.Half.z
		};
		Vector3 d = b.Center - a.Center;
		for (int i = 0; i < 3; i++)
		{
			if (!OverlapOnAxis(array[i], d, array, hA, array2, hB))
			{
				return false;
			}
		}
		for (int j = 0; j < 3; j++)
		{
			if (!OverlapOnAxis(array2[j], d, array, hA, array2, hB))
			{
				return false;
			}
		}
		for (int k = 0; k < 3; k++)
		{
			for (int l = 0; l < 3; l++)
			{
				Vector3 val = Vector3.Cross(array[k], array2[l]);
				if (!(val.sqrMagnitude < 1E-06f) && !OverlapOnAxis(val.normalized, d, array, hA, array2, hB))
				{
					return false;
				}
			}
		}
		return true;
	}

	private static bool OverlapOnAxis(Vector3 axis, Vector3 d, Vector3[] axA, float[] hA, Vector3[] axB, float[] hB)
	{
		float num = 0f;
		float num2 = 0f;
		for (int i = 0; i < 3; i++)
		{
			num += hA[i] * Mathf.Abs(Vector3.Dot(axA[i], axis));
			num2 += hB[i] * Mathf.Abs(Vector3.Dot(axB[i], axis));
		}
		return Mathf.Abs(Vector3.Dot(d, axis)) <= num + num2;
	}

	internal static bool ShouldSkipVisualNode(Transform node)
	{
		if ((Object)(object)node == (Object)null)
		{
			return true;
		}
		string text = ((Object)node).name.ToLowerInvariant();
		if (text == "hull" || text.StartsWith("hull_") || text.Contains("upper_hull"))
		{
			return false;
		}
		if (text.Contains("rope") || text.Contains("anchor") || text.Contains("mooring") || text.Contains("col") || text.Contains("trigger") || text.Contains("sail") || text.Contains("mask") || text.Contains("splash") || text.Contains("audio") || text.Contains("wincenter") || text.Contains("obstruction") || text.Contains("outline"))
		{
			return true;
		}
		if ((Object)(object)((Component)node).GetComponent("ShipItem") != (Object)null || (Object)(object)((Component)node).GetComponent("Good") != (Object)null || (Object)(object)((Component)node).GetComponent("PickupableBoatMooringRope") != (Object)null || (Object)(object)((Component)node).GetComponent("Anchor") != (Object)null || (Object)(object)((Component)node).GetComponent("BoatEmbarkCollider") != (Object)null || (Object)(object)((Component)node).GetComponent("SailShadowCol") != (Object)null || (Object)(object)((Component)node).GetComponent("RegisterClipSurfaceInput") != (Object)null)
		{
			return true;
		}
		return false;
	}

	private static void CloneNode(Transform srcNode, Transform dstNode, bool noRenderers, HashSet<Transform> required)
	{
		if (!noRenderers)
		{
			MeshFilter component = ((Component)srcNode).GetComponent<MeshFilter>();
			MeshRenderer component2 = ((Component)srcNode).GetComponent<MeshRenderer>();
			if ((Object)(object)component != (Object)null && (Object)(object)component2 != (Object)null && ((Renderer)component2).enabled && (Object)(object)component.sharedMesh != (Object)null)
			{
				((Component)dstNode).gameObject.AddComponent<MeshFilter>().sharedMesh = component.sharedMesh;
				MeshRenderer obj = ((Component)dstNode).gameObject.AddComponent<MeshRenderer>();
				((Renderer)obj).sharedMaterials = ((Renderer)component2).sharedMaterials;
				((Renderer)obj).shadowCastingMode = ((Renderer)component2).shadowCastingMode;
				((Renderer)obj).receiveShadows = ((Renderer)component2).receiveShadows;
			}
			SkinnedMeshRenderer component3 = ((Component)srcNode).GetComponent<SkinnedMeshRenderer>();
			if ((Object)(object)component3 != (Object)null && ((Renderer)component3).enabled && (Object)(object)component3.sharedMesh != (Object)null)
			{
				SkinnedMeshRenderer obj2 = ((Component)dstNode).gameObject.AddComponent<SkinnedMeshRenderer>();
				obj2.sharedMesh = component3.sharedMesh;
				((Renderer)obj2).sharedMaterials = ((Renderer)component3).sharedMaterials;
				obj2.updateWhenOffscreen = true;
			}
		}
		for (int i = 0; i < srcNode.childCount; i++)
		{
			Transform child = srcNode.GetChild(i);
			bool flag = ShouldSkipVisualNode(child);
			if (!flag || required.Contains(child))
			{
				GameObject val = new GameObject(((Object)child).name);
				val.SetActive(((Component)child).gameObject.activeSelf);
				val.transform.SetParent(dstNode, false);
				val.transform.localPosition = child.localPosition;
				val.transform.localRotation = child.localRotation;
				val.transform.localScale = child.localScale;
				CloneNode(child, val.transform, flag, required);
			}
		}
	}

	// The real boat has a 'mask' node that cuts the water out of the hull (Crest clip surface).
	// Copy it so the water does not show inside the ghost hull.
	private static void CloneClipMasks(Transform srcRoot, Transform dstRoot)
	{
		try
		{
			MonoBehaviour[] all = ((Component)srcRoot).GetComponentsInChildren<MonoBehaviour>(true);
			foreach (MonoBehaviour mb in all)
			{
				if ((Object)(object)mb == (Object)null || ((object)mb).GetType().Name != "RegisterClipSurfaceInput")
				{
					continue;
				}
				Transform node = ((Component)mb).transform;
				Transform srcParent = node.parent;
				List<string> path = new List<string>();
				Transform walk = srcParent;
				while ((Object)(object)walk != (Object)null && (Object)(object)walk != (Object)(object)srcRoot)
				{
					path.Insert(0, ((Object)walk).name);
					walk = walk.parent;
				}
				Transform dstParent = dstRoot;
				foreach (string part in path)
				{
					Transform next = dstParent.Find(part);
					if ((Object)(object)next == (Object)null)
					{
						dstParent = null;
						break;
					}
					dstParent = next;
				}
				if ((Object)(object)dstParent == (Object)null)
				{
					continue;
				}
				GameObject clone = Object.Instantiate<GameObject>(((Component)node).gameObject, dstParent, false);
				((Object)clone).name = "GhostClipMask";
				clone.transform.localPosition = node.localPosition;
				clone.transform.localRotation = node.localRotation;
				clone.transform.localScale = node.localScale;
				clone.SetActive(true);
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning((object)("Sailwind \"MMO\": ghost clip mask failed: " + ex.Message));
		}
	}

	// ---- Lanterns: a shadowless light up close, only a small glow further away ----

	public static bool LampsEnabled = true;

	private const float LampLightRange = 100f;

	private const int MaxLightsPerBoat = 2;

	private const int MaxLightsTotal = 8;

	private static int lampFrame = -1;

	private static int lampLightsThisFrame;

	private class Lamp
	{
		public Vector3 Pos;

		public float Range;

		public float Intensity;

		public Color Color;

		public Light Light;

	}

	private readonly List<Lamp> lamps = new List<Lamp>();

	private string lampSection = "";

	private bool lampsDirty;

	private GameObject lampRoot;

	private void ParseLamps(string sig)
	{
		string section = "";
		foreach (string part in (sig ?? "").Split(new char[1] { '|' }))
		{
			if (part.StartsWith("LAMPS:"))
			{
				section = part.Substring(6);
			}
		}
		if (section != lampSection)
		{
			lampSection = section;
			lampsDirty = true;
		}
	}

	// One material per colour, shared by all boats, so rebuilding lanterns does not pile up materials
	private static readonly Dictionary<Color, Material> glowMaterials = new Dictionary<Color, Material>();

	private static Material GlowMaterial(Color color)
	{
		if (glowMaterials.TryGetValue(color, out var material) && (Object)(object)material != (Object)null)
		{
			return material;
		}
		Shader unlit = Shader.Find("Sprites/Default");
		if ((Object)(object)unlit == (Object)null)
		{
			return null;
		}
		material = new Material(unlit);
		material.color = color;
		glowMaterials[color] = material;
		return material;
	}

	private void BuildLamps()
	{
		lampsDirty = false;
		if ((Object)(object)lampRoot != (Object)null)
		{
			Object.Destroy((Object)(object)lampRoot);
			lampRoot = null;
		}
		lamps.Clear();
		lampRoot = new GameObject("Lanterns");
		lampRoot.transform.SetParent(boatVisual.transform, false);
		CultureInfo inv = CultureInfo.InvariantCulture;
		foreach (string entry in lampSection.Split(new char[1] { ';' }))
		{
			string[] f = entry.Split(new char[1] { ',' });
			if (f.Length < 6 || lamps.Count >= 6)
			{
				continue;
			}
			if (!float.TryParse(f[0], NumberStyles.Float, inv, out var x) || !float.TryParse(f[1], NumberStyles.Float, inv, out var y) || !float.TryParse(f[2], NumberStyles.Float, inv, out var z) || !float.TryParse(f[3], NumberStyles.Float, inv, out var range) || !float.TryParse(f[4], NumberStyles.Float, inv, out var intensity) || !ColorUtility.TryParseHtmlString("#" + f[5], out var color))
			{
				continue;
			}
			lamps.Add(new Lamp
			{
				Pos = new Vector3(x, y, z),
				Range = Mathf.Clamp(range, 1f, 30f),
				Intensity = Mathf.Clamp(intensity, 0f, 4f),
				Color = color
			});
		}
	}

	private void UpdateLamps(float distance)
	{
		if ((Object)(object)boatVisual == (Object)null || !boatVisual.activeInHierarchy)
		{
			return;
		}
		// lampRoot also disappears when the boat model is rebuilt
		if (lampsDirty || (lampSection.Length > 0 && (Object)(object)lampRoot == (Object)null))
		{
			BuildLamps();
		}
		if ((Object)(object)lampRoot == (Object)null)
		{
			return;
		}
		if (lampRoot.activeSelf != LampsEnabled)
		{
			lampRoot.SetActive(LampsEnabled);
		}
		if (!LampsEnabled)
		{
			return;
		}
		if (lampFrame != Time.frameCount)
		{
			lampFrame = Time.frameCount;
			lampLightsThisFrame = 0;
		}
		int lightsHere = 0;
		foreach (Lamp lamp in lamps)
		{
			bool wantLight = distance < LampLightRange && lightsHere < MaxLightsPerBoat && lampLightsThisFrame < MaxLightsTotal;
			if (wantLight)
			{
				lightsHere++;
				lampLightsThisFrame++;
				if ((Object)(object)lamp.Light == (Object)null)
				{
					GameObject go = new GameObject("LanternLight");
					go.transform.SetParent(lampRoot.transform, false);
					go.transform.localPosition = lamp.Pos;
					lamp.Light = go.AddComponent<Light>();
					lamp.Light.type = LightType.Point;
					lamp.Light.shadows = LightShadows.None;
					lamp.Light.range = lamp.Range;
					lamp.Light.intensity = lamp.Intensity;
					lamp.Light.color = lamp.Color;
				}
			}
			if ((Object)(object)lamp.Light != (Object)null && lamp.Light.enabled != wantLight)
			{
				lamp.Light.enabled = wantLight;
			}
		}
	}

	private class FlagSlot
	{
		public Cloth Cloth;

		public float Multiplier;
	}

	private readonly List<FlagSlot> flags = new List<FlagSlot>();

	// The wind flags are cloth. The plain visual copy is stiff, so copy the whole flag node instead
	private void CloneFlags(Transform srcRoot, Transform dstRoot)
	{
		try
		{
			foreach (WindClothSimple src in ((Component)srcRoot).GetComponentsInChildren<WindClothSimple>(true))
			{
				Transform node = ((Component)src).transform;
				if (!((Object)node).name.StartsWith("flag", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				List<string> path = new List<string>();
				Transform walk = node.parent;
				while ((Object)(object)walk != (Object)null && (Object)(object)walk != (Object)(object)srcRoot)
				{
					path.Insert(0, ((Object)walk).name);
					walk = walk.parent;
				}
				Transform dstParent = dstRoot;
				foreach (string part in path)
				{
					dstParent = (((Object)(object)dstParent != (Object)null) ? dstParent.Find(part) : null);
				}
				if ((Object)(object)dstParent == (Object)null)
				{
					continue;
				}
				Transform stiff = dstParent.Find(((Object)node).name);
				GameObject clone = Object.Instantiate<GameObject>(((Component)node).gameObject, dstParent, false);
				clone.transform.localPosition = node.localPosition;
				clone.transform.localRotation = node.localRotation;
				clone.transform.localScale = node.localScale;
				float multiplier = MPPlugin.F<float>(src, "staticMultiplier");
				// The game script would read the wind for the source boat; this boat drives the cloth itself
				foreach (WindClothSimple script in clone.GetComponentsInChildren<WindClothSimple>(true))
				{
					Object.DestroyImmediate((Object)(object)script);
				}
				Cloth cloth = clone.GetComponent<Cloth>();
				if ((Object)(object)stiff != (Object)null)
				{
					clone.SetActive(((Component)stiff).gameObject.activeSelf);
					((Component)stiff).gameObject.SetActive(false);
				}
				if ((Object)(object)cloth != (Object)null)
				{
					cloth.capsuleColliders = new CapsuleCollider[0];
					cloth.sphereColliders = new ClothSphereColliderPair[0];
					flags.Add(new FlagSlot
					{
						Cloth = cloth,
						Multiplier = multiplier
					});
				}
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning((object)("Sailwind \"MMO\": ghost flag failed: " + ex.Message));
		}
	}

	private void ApplyParts(GameObject go, ParsedSig sig, Transform srcBoat)
	{
		if (sig.ActiveParts.Count == 0)
		{
			return;
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		MonoBehaviour[] componentsInChildren = ((Component)srcBoat).GetComponentsInChildren<MonoBehaviour>(true);
		foreach (MonoBehaviour val in componentsInChildren)
		{
			if ((Object)(object)val != (Object)null && ((object)val).GetType().Name == "BoatPartOption")
			{
				hashSet.Add(MPPlugin.Sanitize(((Object)((Component)val).gameObject).name));
			}
		}
		Transform[] componentsInChildren2 = go.GetComponentsInChildren<Transform>(true);
		foreach (Transform val2 in componentsInChildren2)
		{
			string item = MPPlugin.Sanitize(((Object)val2).name);
			if (hashSet.Contains(item))
			{
				((Component)val2).gameObject.SetActive(sig.ActiveParts.Contains(item));
			}
		}
	}

	private void AttachSails(GameObject go, ParsedSig sig)
	{
		if (sig.Sails.Count == 0)
		{
			return;
		}
		Dictionary<string, Transform> dictionary = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, Transform> dictionary2 = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
		Transform[] componentsInChildren = go.GetComponentsInChildren<Transform>(true);
		foreach (Transform val in componentsInChildren)
		{
			string key = MPPlugin.RelPath(val, go.transform);
			if (!dictionary.ContainsKey(key))
			{
				dictionary[key] = val;
			}
			string key2 = MPPlugin.Sanitize(((Object)val).name);
			if (!dictionary2.ContainsKey(key2))
			{
				dictionary2[key2] = val;
			}
		}
		for (int j = 0; j < sig.Sails.Count; j++)
		{
			SailSigItem sailSigItem = sig.Sails[j];
			if (!dictionary.TryGetValue(sailSigItem.MastPath, out var value))
			{
				string text = sailSigItem.MastPath;
				int num = text.LastIndexOf('/');
				if (num >= 0)
				{
					text = text.Substring(num + 1);
				}
				dictionary2.TryGetValue(text, out value);
			}
			GameObject val2 = FindSailTemplate(sailSigItem.SailName, sailSigItem.PrefabIndex);
			if ((Object)(object)val2 == (Object)null || (Object)(object)value == (Object)null)
			{
				Debug.LogWarning((object)("Sailwind \"MMO\": sail '" + sailSigItem.SailName + "' skipped (" + (((Object)(object)val2 == (Object)null) ? "prefab not found" : ("mast '" + sailSigItem.MastPath + "' not found")) + ")."));
				sailSlots.Add(new SailSlot());
				continue;
			}
			GameObject val3 = Object.Instantiate<GameObject>(val2, value, false);
			((Object)val3).name = "GhostSail_" + sailSigItem.SailName;
			val3.transform.localPosition = new Vector3(0f, 0f, sailSigItem.InstallOffset);
			val3.transform.localRotation = Quaternion.identity;
			PrepareGhostSail(val3);
			Sail val4 = val3.GetComponent<Sail>() ?? val3.GetComponentInChildren<Sail>(true);
			SailSlot sailSlot = new SailSlot
			{
				T = val3.transform,
				SailComp = (Component)(object)val4
			};
			if ((Object)(object)val4 != (Object)null)
			{
				sailSlot.UnrollField = typeof(Sail).GetField("currentUnroll", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				sailSlot.Cloth = MPPlugin.F<Cloth>(val4, "cloth");
				if (sailSigItem.ColorIndex >= 0)
				{
					try
					{
						MethodInfo method = typeof(Sail).GetMethod("ChangeSailColor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
						if (method != null)
						{
							method.Invoke(val4, new object[1] { sailSigItem.ColorIndex });
						}
					}
					catch (Exception ex)
					{
						Debug.LogWarning((object)("Sailwind \"MMO\": sail color: " + ex.Message));
					}
				}
				if ((Object)(object)sailSlot.Cloth != (Object)null && sailSigItem.HasScale)
				{
					Transform parent = ((Component)sailSlot.Cloth).transform.parent;
					if ((Object)(object)parent != (Object)null)
					{
						parent.localScale = sailSigItem.Scale;
					}
				}
				WindCloth componentInChildren = val3.GetComponentInChildren<WindCloth>(true);
				if ((Object)(object)componentInChildren != (Object)null)
				{
					float num2 = MPPlugin.F<float>(componentInChildren, "staticMultiplier");
					if (num2 > 0f)
					{
						sailSlot.StaticMult = num2;
					}
				}
			}
			sailSlots.Add(sailSlot);
		}
	}

	private static void PrepareGhostSail(GameObject sailGo)
	{
		MonoBehaviour[] componentsInChildren = sailGo.GetComponentsInChildren<MonoBehaviour>(true);
		foreach (MonoBehaviour val in componentsInChildren)
		{
			if (!((Object)(object)val == (Object)null) && !((object)val).GetType().Name.StartsWith("ReefEffect", StringComparison.Ordinal))
			{
				((Behaviour)val).enabled = false;
			}
		}
		Rigidbody[] componentsInChildren2 = sailGo.GetComponentsInChildren<Rigidbody>(true);
		foreach (Rigidbody val2 in componentsInChildren2)
		{
			if (!((Object)(object)val2 == (Object)null))
			{
				val2.collisionDetectionMode = (CollisionDetectionMode)0;
				val2.useGravity = false;
				val2.isKinematic = true;
				val2.detectCollisions = false;
				val2.velocity = Vector3.zero;
				val2.angularVelocity = Vector3.zero;
			}
		}
		Joint[] componentsInChildren3 = sailGo.GetComponentsInChildren<Joint>(true);
		foreach (Joint val3 in componentsInChildren3)
		{
			if (!((Object)(object)val3 == (Object)null))
			{
				val3.connectedBody = null;
				val3.enableCollision = false;
			}
		}
		Collider[] componentsInChildren4 = sailGo.GetComponentsInChildren<Collider>(true);
		foreach (Collider val4 in componentsInChildren4)
		{
			if ((Object)(object)val4 != (Object)null)
			{
				val4.enabled = false;
			}
		}
		LineRenderer[] componentsInChildren5 = sailGo.GetComponentsInChildren<LineRenderer>(true);
		foreach (LineRenderer val5 in componentsInChildren5)
		{
			if ((Object)(object)val5 != (Object)null)
			{
				((Renderer)val5).enabled = false;
			}
		}
		AudioSource[] componentsInChildren6 = sailGo.GetComponentsInChildren<AudioSource>(true);
		foreach (AudioSource val6 in componentsInChildren6)
		{
			if ((Object)(object)val6 != (Object)null)
			{
				((Behaviour)val6).enabled = false;
			}
		}
		SkinnedMeshRenderer[] componentsInChildren7 = sailGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		foreach (SkinnedMeshRenderer val7 in componentsInChildren7)
		{
			if ((Object)(object)val7 != (Object)null)
			{
				val7.updateWhenOffscreen = true;
			}
		}
		Transform[] componentsInChildren8 = sailGo.GetComponentsInChildren<Transform>(true);
		foreach (Transform val8 in componentsInChildren8)
		{
			string text = ((Object)val8).name.ToLowerInvariant();
			if (text.Contains("col_parent") || text.Contains("shadow col") || text.Contains("wincenter"))
			{
				((Component)val8).gameObject.SetActive(false);
			}
		}
	}

	private GameObject FindSailTemplate(string sailName, int prefabIndex)
	{
		string text = (string.IsNullOrEmpty(sailName) ? "" : sailName.Replace("(Clone)", "").Trim());
		if (prefabIndex < 0 && text.Length == 0)
		{
			return null;
		}
		string key = ((prefabIndex >= 0) ? ("prefab:" + prefabIndex) : ("name:" + text));
		if (sailTemplateCache.TryGetValue(key, out var value) && (Object)(object)value != (Object)null)
		{
			return value;
		}
		PrefabsDirectory instance = PrefabsDirectory.instance;
		if ((Object)(object)instance != (Object)null && instance.sails != null)
		{
			if (prefabIndex >= 0 && prefabIndex < instance.sails.Length && (Object)(object)instance.sails[prefabIndex] != (Object)null)
			{
				sailTemplateCache[key] = instance.sails[prefabIndex];
				return instance.sails[prefabIndex];
			}
			for (int i = 0; i < instance.sails.Length; i++)
			{
				GameObject val = instance.sails[i];
				if (!((Object)(object)val == (Object)null))
				{
					Sail componentInChildren = val.GetComponentInChildren<Sail>(true);
					if (NameMatches(((Object)val).name, text) || ((Object)(object)componentInChildren != (Object)null && NameMatches(componentInChildren.sailName, text)))
					{
						sailTemplateCache[key] = val;
						return val;
					}
				}
			}
		}
		return null;
	}

	private static bool NameMatches(string candidate, string clean)
	{
		if (!string.IsNullOrEmpty(candidate))
		{
			return MPPlugin.StripLeadingId(candidate.Replace("(Clone)", "").Trim()).Equals(MPPlugin.StripLeadingId(clean), StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private void ApplyPaint(GameObject go, ParsedSig sig, Transform srcBoat)
	{
		if (sig.Paint == null || sig.Paint.Length < 5)
		{
			return;
		}
		BoatCustomColors componentInChildren = ((Component)srcBoat).GetComponentInChildren<BoatCustomColors>(true);
		if ((Object)(object)componentInChildren == (Object)null)
		{
			return;
		}
		Color[] palette = (((Object)(object)PrefabsDirectory.instance != (Object)null) ? PrefabsDirectory.instance.sailColors : null);
		Dictionary<string, Transform> dictionary = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
		Transform[] componentsInChildren = go.GetComponentsInChildren<Transform>(true);
		foreach (Transform val in componentsInChildren)
		{
			string key = MPPlugin.RelPath(val, go.transform);
			if (!dictionary.ContainsKey(key))
			{
				dictionary[key] = val;
			}
		}
		PaintCategory(componentInChildren, srcBoat, dictionary, "trims", "initialTrimMat", "paintedTrimMat", sig.Paint[0], palette);
		PaintCategory(componentInChildren, srcBoat, dictionary, "mainHulls", "initialMainHullMat", "paintedMainHullMat", sig.Paint[1], palette);
		PaintCategory(componentInChildren, srcBoat, dictionary, "mainHullsExtra", "initialMainHullExtraMat", "paintedMainHullExtraMat", sig.Paint[1], palette);
		PaintCategory(componentInChildren, srcBoat, dictionary, "upperHulls", "initialUpperHullMat", "paintedUpperHullMat", sig.Paint[2], palette);
		PaintCategory(componentInChildren, srcBoat, dictionary, "roofs", "initialRoofMat", "paintedRoofMat", sig.Paint[3], palette);
		PaintCategory(componentInChildren, srcBoat, dictionary, "masts", "initialMastMat", "paintedMastMat", sig.Paint[4], palette);
	}

	private void PaintCategory(BoatCustomColors bcc, Transform srcBoat, Dictionary<string, Transform> byPath, string arrField, string initialField, string paintedField, int index, Color[] palette)
	{
		MeshRenderer[] array = MPPlugin.F<MeshRenderer[]>(bcc, arrField);
		if (array == null || array.Length == 0)
		{
			return;
		}
		Material val;
		if (index < 0)
		{
			val = MPPlugin.F<Material>(bcc, initialField);
		}
		else
		{
			Material val2 = MPPlugin.F<Material>(bcc, paintedField);
			if ((Object)(object)val2 == (Object)null || palette == null || index >= palette.Length)
			{
				return;
			}
			val = new Material(val2);
			val.color = palette[index];
			paintMaterials.Add(val);
		}
		if ((Object)(object)val == (Object)null)
		{
			return;
		}
		foreach (MeshRenderer val3 in array)
		{
			if ((Object)(object)val3 == (Object)null || !byPath.TryGetValue(MPPlugin.RelPath(((Component)val3).transform, srcBoat), out var value))
			{
				continue;
			}
			MeshRenderer component = ((Component)value).GetComponent<MeshRenderer>();
			if (!((Object)(object)component == (Object)null))
			{
				Material[] sharedMaterials = ((Renderer)component).sharedMaterials;
				if (sharedMaterials != null && sharedMaterials.Length != 0)
				{
					sharedMaterials[sharedMaterials.Length - 1] = val;
					((Renderer)component).sharedMaterials = sharedMaterials;
				}
			}
		}
	}

	private static BoatRefs[] GetCachedBoatRefs()
	{
		if (cachedBoatRefs == null || Time.unscaledTime >= nextBoatRefsCacheTime)
		{
			cachedBoatRefs = Object.FindObjectsOfType<BoatRefs>();
			nextBoatRefsCacheTime = Time.unscaledTime + 15f;
		}
		return cachedBoatRefs;
	}

	private ParsedSig ResolveRandomBoat(ParsedSig orig)
	{
		if (cachedAllBoatRefs == null || Time.unscaledTime >= nextAllBoatRefs)
		{
			cachedAllBoatRefs = Resources.FindObjectsOfTypeAll<BoatRefs>();
			nextAllBoatRefs = Time.unscaledTime + 30f;
		}
		BoatRefs[] array = cachedAllBoatRefs;
		SortedDictionary<string, Transform> sortedDictionary = new SortedDictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (BoatRefs val in array)
		{
			if ((Object)(object)val == (Object)null || ((Object)val).name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) >= 0 || ((Object)((Component)val).transform.root).name.StartsWith("SailwindMP_"))
			{
				continue;
			}
			Scene scene = ((Component)val).gameObject.scene;
			bool flag = scene.IsValid();
			string text = MPPlugin.CleanBoatTitle(((Object)val).name);
			if (!string.IsNullOrEmpty(text) && (!sortedDictionary.ContainsKey(text) || (flag && !hashSet.Contains(text))))
			{
				sortedDictionary[text] = ((Component)val).transform;
				if (flag)
				{
					hashSet.Add(text);
				}
			}
		}
		if (sortedDictionary.Count == 0)
		{
			return orig;
		}
		int num = (int)((uint)orig.RandomSeed % (uint)sortedDictionary.Count);
		int num2 = 0;
		foreach (KeyValuePair<string, Transform> item in sortedDictionary)
		{
			if (num2++ == num)
			{
				randomSrc = item.Value;
				ParsedSig parsedSig = ParseSignature(MPPlugin.SignatureOf(item.Value, inactiveOk: true));
				parsedSig.RandomSeed = -1;
				return parsedSig;
			}
		}
		return orig;
	}

	private Transform FindExactBoatSource(ParsedSig sig)
	{
		if ((Object)(object)randomSrc != (Object)null)
		{
			Transform result = randomSrc;
			randomSrc = null;
			return result;
		}
		Transform found = SearchBoat(sig, GetCachedBoatRefs());
		return ((Object)(object)found != (Object)null) ? found : SearchBoat(sig, Array.FindAll(Resources.FindObjectsOfTypeAll<BoatRefs>(), InScene));
	}

	private static Transform FindSubstituteBoat()
	{
		Transform best = null;
		foreach (BoatRefs boat in Array.FindAll(Resources.FindObjectsOfTypeAll<BoatRefs>(), InScene))
		{
			string name = ((Object)boat).name;
			if (name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) < 0 && ((Object)(object)best == (Object)null || string.CompareOrdinal(name, ((Object)best).name) < 0))
			{
				best = ((Component)boat).transform;
			}
		}
		return best;
	}

	private static bool InScene(BoatRefs boat)
	{
		Scene scene = ((Component)boat).gameObject.scene;
		return scene.IsValid() && !((Object)((Component)boat).transform.root).name.StartsWith("SailwindMP_");
	}

	private Transform SearchBoat(ParsedSig sig, BoatRefs[] array)
	{
		if (sig.SceneIndex >= 0)
		{
			foreach (BoatRefs val in array)
			{
				if (!((Object)(object)val == (Object)null) && ((Object)val).name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) < 0)
				{
					Component val2 = ((Component)val).GetComponent("SaveableObject") ?? ((Component)val).GetComponentInParent(typeof(SaveableObject));
					if ((Object)(object)val2 != (Object)null && MPPlugin.F<int>(val2, "sceneIndex") == sig.SceneIndex)
					{
						return ((Component)val).transform;
					}
				}
			}
		}
		if (!string.IsNullOrEmpty(sig.CleanBoatName))
		{
			foreach (BoatRefs val3 in array)
			{
				if (!((Object)(object)val3 == (Object)null) && ((Object)val3).name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) < 0 && MPPlugin.CleanBoatTitle(((Object)val3).name).Equals(sig.CleanBoatName, StringComparison.OrdinalIgnoreCase))
				{
					return ((Component)val3).transform;
				}
			}
		}
		return null;
	}

	private static float PF(string s, float def)
	{
		if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return def;
		}
		return result;
	}

	private ParsedSig ParseSignature(string raw)
	{
		ParsedSig parsedSig = new ParsedSig();
		if (string.IsNullOrEmpty(raw))
		{
			return parsedSig;
		}
		string[] array = raw.Split(new char[1] { '|' });
		foreach (string text in array)
		{
			if (text.StartsWith("IDX:"))
			{
				int.TryParse(text.Substring(4), out parsedSig.SceneIndex);
			}
			else if (text.StartsWith("NAME:"))
			{
				parsedSig.CleanBoatName = text.Substring(5).Trim();
			}
			else if (text.StartsWith("RND:"))
			{
				int.TryParse(text.Substring(4), out parsedSig.RandomSeed);
			}
			else if (text.StartsWith("PARTS:"))
			{
				string[] array2 = text.Substring(6).Split(new char[1] { ',' });
				foreach (string text2 in array2)
				{
					if (!string.IsNullOrWhiteSpace(text2))
					{
						parsedSig.ActiveParts.Add(text2.Trim());
					}
				}
			}
			else if (text.StartsWith("SAILS:"))
			{
				string[] array2 = text.Substring(6).Split(new char[1] { ';' });
				foreach (string text3 in array2)
				{
					if (string.IsNullOrEmpty(text3))
					{
						continue;
					}
					string[] array3 = text3.Split(new char[1] { '~' });
					if (array3.Length >= 5)
					{
						SailSigItem sailSigItem = new SailSigItem
						{
							MastPath = array3[0],
							SailName = array3[1]
						};
						int.TryParse(array3[2], out sailSigItem.ColorIndex);
						sailSigItem.InstallOffset = PF(array3[3], 0f);
						int.TryParse(array3[4], out sailSigItem.PrefabIndex);
						if (array3.Length >= 8)
						{
							sailSigItem.HasScale = true;
							sailSigItem.Scale = new Vector3(PF(array3[5], 1f), PF(array3[6], 1f), PF(array3[7], 1f));
						}
						parsedSig.Sails.Add(sailSigItem);
					}
				}
			}
			else if (text.StartsWith("PAINT:"))
			{
				string[] array4 = text.Substring(6).Split(new char[1] { ',' });
				int[] array5 = new int[array4.Length];
				for (int k = 0; k < array4.Length; k++)
				{
					array5[k] = (int.TryParse(array4[k], out var result) ? result : (-1));
				}
				parsedSig.Paint = array5;
			}
		}
		return parsedSig;
	}

	private float retryModelAt;

	private string loggedMissingSig;

	private string lastVisibility = "";

	private float nextVisibilityLog;

	// Records why a boat or avatar appears and disappears (at most once per second)
	private void LogVisibilityChange(Vector3 me)
	{
		string state = "boat=" + ((Object)(object)boatVisual != (Object)null && boatVisual.activeSelf) + " avatar=" + ((Object)(object)avatarRoot != (Object)null && avatarRoot.activeSelf) + " allowed=" + Allowed + " hasBoat=" + hasBoat + " hasPlayer=" + hasPlayer;
		if (state == lastVisibility || Time.unscaledTime < nextVisibilityLog)
		{
			return;
		}
		lastVisibility = state;
		nextVisibilityLog = Time.unscaledTime + 1f;
		Debug.Log((object)("Sailwind \"MMO\": ghost " + Id + " " + state + " distance=" + Vector3.Distance(root.transform.position, me).ToString("0") + " overlapHidden=" + (Time.unscaledTime < overlapHideUntil) + " insideMyBoat=" + (Time.unscaledTime < avatarInsideUntil)));
	}

	public string DebugInfo()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("  sig=").Append(BoatSig).Append(" model=").Append((Object)(object)boatVisual != (Object)null ? ((Object)boatVisual).name : "none").AppendLine();
		stringBuilder.Append("  allowed=").Append(Allowed).Append(" hasBoat=").Append(hasBoat).Append(" hasPlayer=").Append(hasPlayer)
			.Append(" playerSnaps=").Append(playerSnaps.Count)
			.Append(" avatarActive=").Append((Object)(object)avatarRoot != (Object)null && avatarRoot.activeSelf)
			.Append(" rig=").Append(rig != null)
			.Append(" rigActive=").Append(rig != null && (Object)(object)rig.Root != (Object)null && rig.Root.activeSelf)
			.Append("\n");
		stringBuilder.Append("[").Append(Id).Append("] ")
			.Append(Name)
			.Append(" visible=")
			.Append(IsVisible)
			.Append(" snaps=")
			.Append(boatSnaps.Count)
			.Append(" sails=")
			.Append(sailSlots.Count);
		for (int i = 0; i < sailSlots.Count; i++)
		{
			SailSlot sailSlot = sailSlots[i];
			stringBuilder.Append("\n    sail ").Append(i).Append(": ")
				.Append(((Object)(object)sailSlot.T != (Object)null) ? ((Object)sailSlot.T).name : "<MISSING>");
			if ((Object)(object)sailSlot.T != (Object)null)
			{
				stringBuilder.Append(" active=").Append(((Component)sailSlot.T).gameObject.activeInHierarchy).Append(" unroll=")
					.Append(sailSlot.Unroll.ToString("F2"))
					.Append(" cloth=")
					.Append((Object)(object)sailSlot.Cloth != (Object)null)
					.Append(" reefFx=")
					.Append(((Component)sailSlot.T).GetComponentsInChildren<MonoBehaviour>(true).Length);
			}
		}
		return stringBuilder.ToString();
	}

	public void Destroy()
	{
		AvatarDestroy();
		ReleasePaint();
		if ((Object)(object)root != (Object)null)
		{
			Object.Destroy((Object)(object)root);
			root = null;
		}
		if ((Object)(object)avatarRoot != (Object)null)
		{
			Object.Destroy((Object)(object)avatarRoot);
			avatarRoot = null;
		}
	}

	public void SetLook(byte[] data)
	{
		pendingLook = data;
		rigDirty = true;
		nextRigTry = 0f;
	}

	public void SetPose(byte flags)
	{
		poseCrouch = (flags & 1) != 0;
		poseSwim = (flags & 2) != 0;
	}

	internal static string StripAvatarSig(string sig)
	{
		if (string.IsNullOrEmpty(sig))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = sig.Split(new char[1] { '|' });
		foreach (string text in array)
		{
			if (!text.StartsWith("LOOK:") && !text.StartsWith("POSE:") && !text.StartsWith("LAMPS:"))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append('|');
				}
				stringBuilder.Append(text);
			}
		}
		return stringBuilder.ToString();
	}

	// The sections StripAvatarSig removes (lanterns, look, pose)
	internal static string ExtraSig(string sig)
	{
		List<string> list = new List<string>();
		foreach (string text in (sig ?? "").Split(new char[1] { '|' }))
		{
			if (text.StartsWith("LOOK:") || text.StartsWith("POSE:") || text.StartsWith("LAMPS:"))
			{
				list.Add(text);
			}
		}
		return string.Join("|", list);
	}

	private static bool SameBytes(byte[] a, byte[] b)
	{
		if (a == null || b == null || a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] != b[i])
			{
				return false;
			}
		}
		return true;
	}

	public bool TryGetAvatarTagPos(out Vector3 p)
	{
		p = Vector3.zero;
		if ((Object)(object)avatarRoot == (Object)null || !avatarRoot.activeInHierarchy)
		{
			return false;
		}
		p = avatarRoot.transform.position + Vector3.up * 2.15f;
		return true;
	}

	public float EstimatedSpeed()
	{
		int count = boatSnaps.Count;
		if (!hasBoat || count < 2)
		{
			return 0f;
		}
		BoatSnap boatSnap = boatSnaps[count - 2];
		BoatSnap boatSnap2 = boatSnaps[count - 1];
		float num = boatSnap2.T - boatSnap.T;
		if (num < 0.001f)
		{
			return 0f;
		}
		Vector3 val = boatSnap2.Real - boatSnap.Real;
		val.y = 0f;
		return val.magnitude / num;
	}

	private void AvatarParseSig(string sig)
	{
		if (string.IsNullOrEmpty(sig))
		{
			return;
		}
		string[] array = sig.Split(new char[1] { '|' });
		foreach (string text in array)
		{
			int result;
			if (text.StartsWith("LOOK:"))
			{
				try
				{
					byte[] array2 = Convert.FromBase64String(text.Substring(5));
					if (!SameBytes(array2, pendingLook))
					{
						SetLook(array2);
					}
				}
				catch
				{
				}
			}
			else if (text.StartsWith("POSE:") && int.TryParse(text.Substring(5), out result))
			{
				SetPose((byte)result);
			}
		}
	}

	private void AvatarAfterUpdate(float dt, Vector3 p)
	{
		EnsureRig();
		if (avHasLast && dt > 0.0001f)
		{
			Vector3 val = p - avLastPos;
			val.y = 0f;
			float num = val.magnitude / dt;
			if (num > 12f)
			{
				num = avSpeed;
			}
			avSpeed = Mathf.Lerp(avSpeed, num, 1f - Mathf.Exp((0f - dt) * 10f));
		}
		avLastPos = p;
		avHasLast = true;
		if (rig == null)
		{
			return;
		}
		float num2 = 0f;
		Camera main = Camera.main;
		if ((Object)(object)main != (Object)null)
		{
			Vector3 val2 = ((Component)main).transform.position - p;
			num2 = val2.magnitude;
		}
		bool flag = num2 > 450f;
		if (!flag && num2 < 60f && (Object)(object)avatarRoot != (Object)null)
		{
			float num3 = 0f;
			if (!poseSwim && (avLodFrame & 1) == 0)
			{
				RaycastHit val3 = default(RaycastHit);
				if (Physics.Raycast(avatarRoot.transform.position + Vector3.up * 0.5f, Vector3.down, out val3, 1f, -1, (QueryTriggerInteraction)1))
				{
					num3 = Mathf.Clamp(val3.point.y - avatarRoot.transform.position.y, -0.3f, 0.3f);
				}
				avGroundTarget = num3;
			}
			avGroundDy = Mathf.Lerp(avGroundDy, poseSwim ? 0f : avGroundTarget, 1f - Mathf.Exp((0f - dt) * 12f));
			Transform transform = avatarRoot.transform;
			transform.position += Vector3.up * avGroundDy;
		}
		if ((Object)(object)rig.Root != (Object)null && rig.Root.activeSelf == flag)
		{
			rig.Root.SetActive(!flag);
		}
		if (!flag)
		{
			avLodAcc += dt;
			avLodFrame++;
			if (num2 < 120f || (avLodFrame & 3) == 0)
			{
				rig.Animate(avLodAcc, avSpeed, poseCrouch, poseSwim);
				avLodAcc = 0f;
			}
		}
	}

	private void EnsureRig()
	{
		if ((Object)(object)avatarRoot == (Object)null || (!rigDirty && rig != null) || Time.unscaledTime < nextRigTry)
		{
			return;
		}
		nextRigTry = Time.unscaledTime + 2f;
		AvatarLook look = AvatarLook.FromBytes(pendingLook) ?? AvatarLook.Random(Id);
		if (rig != null)
		{
			rig.Destroy();
			rig = null;
		}
		rig = AvatarRig.Create(look, prune: true);
		if (rig != null)
		{
			Transform transform = rig.Root.transform;
			transform.SetParent(avatarRoot.transform, false);
			transform.localPosition = new Vector3(0f, MPPlugin.AvatarYOffset, 0f);
			transform.localRotation = Quaternion.identity;
			transform.localScale *= MPPlugin.AvatarScale;
			rigDirty = false;
		}
		string[] array = new string[2] { "Body", "Head" };
		foreach (string text in array)
		{
			Transform val = avatarRoot.transform.Find(text);
			if ((Object)(object)val != (Object)null)
			{
				((Component)val).gameObject.SetActive(rig == null);
			}
		}
	}

	private void AvatarDestroy()
	{
		if (rig != null)
		{
			rig.Destroy();
			rig = null;
		}
	}
}
