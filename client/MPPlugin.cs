using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using LiteNetLib;
using LiteNetLib.Utils;
using PsychoticLab;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using UnityEngine.SceneManagement;

namespace SailwindMP;

[BepInPlugin("com.sailwindmmo.mod", "Sailwind \"MMO\"", MPPlugin.ModVersion)]
public partial class MPPlugin : BaseUnityPlugin, INetEventListener
{
	internal class ChatLine
	{
		public string Name;

		public string Text;

		public Color NameColor;

		public bool System;

		public float Born;

		public int Channel;
	}

	private class Toast
	{
		public string Text;

		public ToastKind Kind;

		public float Born;
	}

	private struct TagItem
	{
		public string Name;

		public float D;

		public Vector2 Sp;

		public int Id;

		public bool OnAvatar;
	}

	private class ServerEntry
	{
		public string Name;

		public string Ip;

		public int Port;

		public bool IsPublic;

		// Network protocol reported by the server (0 = unknown). Only this decides compatibility, not the mod version
		public int Protocol;

		public string Status = "Waiting...";

		public int Players = -1;

		public int MaxPlayers = 64;

		public int PingMs = -1;

			public Queue<int> PingSamples = new Queue<int>();

		public bool Online;

		public float LastQuerySent = -999f;

		public float LastReply = -999f;

		public string ResolvedIp;

		public bool Resolving;
	}

	private struct ArchipelagoZone
	{
		public string Label;

		public Vector3 CenterReal;

		public float Radius;
	}

	private sealed class OptItem
	{
		public Behaviour Comp;

		public Transform Tr;

		public bool Far;

		public int Bucket;
	}

	private sealed class OptFloat
	{
		public Behaviour Comp;

		public Rigidbody Rb;

		public bool Off;
	}

	private struct RankItem
	{
		public GhostBoat G;

		public float D;
	}

	private struct MapPort
	{
		public string Name;

		public Vector3 Real;
	}

	private class NpcCache
	{
		public Renderer[] R;

		public Collider[] C;

		public AudioSource[] A;

		public Behaviour[] M;

		public float Refresh = -1f;
	}

	private class SleepSnapshot
	{
		public double AbsTime;

		public float Timescale;

		public float RealStart;

		public Vector3 Wind;

		public Vector3 BaseWind;

		public Vector3 WindTarget;

		public Vector3 GustTarget;

		public Vector3[] StormsReal;
	}

	private static readonly Vector3 PreviewOrigin = new Vector3(0f, -3000f, 0f);

	private GameObject avHolder;

	private GameObject avCamGo;

	private GameObject avLightGo;

	private Camera avCam;

	private RenderTexture avRT;

	private AvatarRig avRig;

	private float avYaw = 160f;

	private int avMode;

	private bool avDirty = true;

	private string avMsg = "Loading character model...";

	private Vector2 avScroll;

	private GUIStyle sCenter;

	internal static float AvatarYOffset = 0f;

	internal static float AvatarScale = 1f;

	internal const float AvatarLodNear = 120f;

	internal const float AvatarLodHide = 450f;

	internal AvatarLook myLook;

	private ConfigEntry<string> cfgLook;

	private ConfigEntry<float> cfgAvatarYOffset;

	private ConfigEntry<float> cfgAvatarScale;

	private PlayerCrouching crouchComp;

	private PlayerSwimming swimComp;

	private float nextAvFind;

	private float poseTimer;

	private float candSince;

	private byte curPose;

	private byte candPose;

	internal static MPPlugin Instance;

	internal readonly List<ChatLine> chatLines = new List<ChatLine>();

		private int chatTab;

		private readonly int[] chatUnread = new int[2];

		private const float LocalChatRange = 1500f;

	internal bool chatOpen;

	internal string chatInput = "";

	internal bool chatFocusPending;

	internal int chatOpenedFrame = -1;

	private readonly HashSet<int> mutedIds = new HashSet<int>();

	private float lastChatSent;

	private const int MaxChatLength = 200;

	private const int MaxChatLines = 120;

	private readonly Dictionary<int, Queue<float>> chatTimes = new Dictionary<int, Queue<float>>();

	private static readonly Color cParchment = new Color(0.93f, 0.86f, 0.7f, 1f);

	private static readonly Color cParchmentDark = new Color(0.84f, 0.75f, 0.58f, 1f);

	private static readonly Color cWood = new Color(0.33f, 0.2f, 0.11f, 1f);

	private static readonly Color cWoodLight = new Color(0.48f, 0.31f, 0.17f, 1f);

	private static readonly Color cInk = new Color(0.2f, 0.12f, 0.06f, 1f);

	private static readonly Color cGold = new Color(0.86f, 0.66f, 0.22f, 1f);

	private static readonly Color cGood = new Color(0.13f, 0.47f, 0.34f, 1f);

	private static readonly Color cBad = new Color(0.64f, 0.18f, 0.14f, 1f);

	private bool uiReady;

	private float menuAnim;

	private float tabAnimX;

	private float uiScale = 1f;

	private Texture2D tPanel;

	private Texture2D tPanelDark;

	private Texture2D tWoodBtn;

	private Texture2D tWoodBtnHover;

	private Texture2D tWoodBtnDown;

	private Texture2D tPrimary;

	private Texture2D tPrimaryHover;

	private Texture2D tDanger;

	private Texture2D tDangerHover;

	private Texture2D tInput;

	private Texture2D tRowA;

	private Texture2D tRowB;

	private Texture2D tRowHover;

	private Texture2D tRowSel;

	private Texture2D tToast;

	private Texture2D tChat;

	private Texture2D tDot;

	private Texture2D tLine;

	private Texture2D tSwitchOn;

	private Texture2D tSwitchOff;

	private Texture2D tKnob;

	private Texture2D tTrack;

	private Texture2D tThumb;

	private Texture2D tThumbHover;

	private Texture2D tSlideKnob;

	private Texture2D tSlideKnobHover;

	private GUIStyle sScrollV;

	private GUIStyle sScrollThumbV;

	private GUIStyle sNoBtn;

	private GUIStyle sSliderH;

	private GUIStyle sSliderKnob;

	private GUIStyle sWindow;

	private GUIStyle sTitle;

	private GUIStyle sSub;

	private GUIStyle sLabel;

	private GUIStyle sBold;

	private GUIStyle sSmall;

	private GUIStyle sInput;

	private GUIStyle sBtn;

	private GUIStyle sBtnPrimary;

	private GUIStyle sBtnDanger;

	private GUIStyle sTab;

	private GUIStyle sTabActive;

	private GUIStyle sHud;

	private GUIStyle sChip;

	private GUIStyle sChipBad;

	private GUIStyle sRow;

	private GUIStyle sRowSel;

	private GUIStyle sToast;

	private GUIStyle sChatLine;

	private GUIStyle sChatBox;

	private GUIStyle sChatInput;

	private GUIStyle sCard;

	private GUIStyle sRowLabel;

	private int hoveredRow = -1;

	private bool rebindChatKey;

	private string[] localAddresses = new string[0];

	private float nextAddressScan;

	private string copiedNote = "";

	private float copiedNoteTime;

	private Vector2 settingsScroll;

	private readonly List<Toast> toasts = new List<Toast>();

	private const int SwW = 46;

	private const int SwH = 24;

	private const int SwS = 4;

	private readonly Dictionary<string, float> switchAnim = new Dictionary<string, float>();

	private readonly List<TagItem> tagList = new List<TagItem>();

	private static readonly Comparison<TagItem> tagCmp = (TagItem a, TagItem b) => a.D.CompareTo(b.D);

	private GUIStyle sTag;

	private GUIStyle sTagShadow;

	private Texture2D tTagBg;

	private GUIStyle sTagBox;

	private GUIStyle sTagName;

	private GUIStyle sTagDist;

	private GUIStyle sTagNameSmall;

	private Vector2 playersScroll;

	private float nextArchRescan;

	internal readonly Dictionary<int, int> playerPings = new Dictionary<int, int>();

	internal static bool IsMenuOpen = false;

	private bool showMenu;

	private int activeTab;

	private readonly List<ServerEntry> serverList = new List<ServerEntry>();

	private int selectedServerIndex = -1;

	private Vector2 serverScrollPos = Vector2.zero;

	private Vector2 regionScrollPos = Vector2.zero;

	private bool showAddForm;

	private string newServerName = "My Server";

	private string newServerIp = "127.0.0.1";

	private string newServerPortStr = "7777";

	private string adminCmdInput = "/kick ";

	private const string DefaultRegistryUrl = "https://sailwindmmo.duckdns.org/servers";

	private string publicRegistryUrl = DefaultRegistryUrl;

	private bool loadingPublic;

	private float nextPublicRefresh;

	private string publicStatusMsg = "";

	private NetManager pingNet;

	private EventBasedNetListener pingListener;

	private readonly NetDataWriter pingWriter = new NetDataWriter();

	private float nextAutoRefresh;

	private readonly List<ArchipelagoZone> knownArchipelagos = new List<ArchipelagoZone>();

	private bool archipelagosScanned;

	private readonly List<KeyValuePair<string, string>> regionAliases = new List<KeyValuePair<string, string>>();

	private NetManager net;

	private NetPeer serverPeer;

	private readonly NetDataWriter writer = new NetDataWriter();

	private int myId;

	private Dictionary<int, string> playerBoatPaths = new Dictionary<int, string>();

	private Dictionary<int, string> playerNames = new Dictionary<int, string>();

	private Dictionary<int, ulong> playerSteamIds = new Dictionary<int, ulong>();

	private string lastSentBoatSig = "";

	private float nextMetaCheck;

	internal string lastDisconnectReason = "";

	private bool connectedOnce;

	private bool reconnecting;

	private float reconnectAt;

	private int reconnectTries;

	private readonly byte[] prevPkt = new byte[1024];

	private int prevPktLen = -1;

	private float prevPktTime;

	private const int DumpDetailCount = 2;

	private const int DumpMaxNamesPerList = 80;

	internal ConfigEntry<bool> cfgOptEnabled;

	internal ConfigEntry<bool> cfgOptItems;

	internal ConfigEntry<bool> cfgOptOutline;

	internal ConfigEntry<bool> cfgOptMeter;

	internal ConfigEntry<bool> cfgOptFloat;

	internal ConfigEntry<float> cfgOptItemDist;

	internal ConfigEntry<float> cfgOptShadowCap;

	internal ConfigEntry<float> cfgOptLodCap;

	private readonly float[] ftRing = new float[240];

	private int ftPos;

	private int ftCount;

	private float ftAvgFps;

	private float ftLowFps;

	private float ftNextCalc;

	private const int PulseFrames = 15;

	private static Type tShipItem;

	private static FieldInfo fiHeld;

	private static FieldInfo fiLooked;

	private static bool itemReflectionTried;

	private static bool itemReflectionOk;

	private readonly List<OptItem> optItems = new List<OptItem>();

	private readonly List<OptItem> optPulsed = new List<OptItem>();

	private readonly Dictionary<Type, bool> optTypeOk = new Dictionary<Type, bool>();

	private float optNextScan;

	private float optNextCamPos;

	private int optClassifyIndex;

	private Vector3 optCamPos;

	private int optFarCount;

	private static Type tOutlineEffect;

	private static FieldInfo fiOutlines;

	private static FieldInfo fiOutlineInstance;

	private static bool outlineTried;

	private static bool outlineOk;

	private Behaviour outlineBeh;

	private float outlineEmptySince = -1f;

	private float outlineNextCheck;

	private bool outlineWeDisabled;

	private bool qualityCaptured;

	private float origShadow;

	private float origLod;

	private float qualityNext;

	private static Type tFloating;

	private static bool floatTried;

	private readonly List<OptFloat> optFloats = new List<OptFloat>();

	private float optFloatNextScan;

	private int optFloatIdx;

	private int optFloatOff;

	private GUIStyle sMeter;

	internal static bool IsHost;

	internal static bool IsClient;

	internal static bool IsWorldAuthority;

	internal static bool IsAdmin;

	internal static bool IsRegionAuthority;

	private string reportedRegion = "";

	private string pendingRegion = "";

	private float nextRegionCheck;

	private float pendingRegionSince;

	internal static bool HideNpcActive;

	internal static bool GhostRopes;

	internal static bool ProtectWorld;

	internal static float RenderDistance = 6000f;

	internal static int MaxLoadedBoats = 24;

	internal const string ModVersion = "0.12.7";

	private const int ProtocolVersion = 16;

	private const uint SailwindAppId = 1764530u;

	private float worldClock;

	private bool wasWarping;

	internal ConfigEntry<string> cfgName;

	internal ConfigEntry<string> cfgHostIp;

	internal ConfigEntry<int> cfgPort;

	internal ConfigEntry<int> cfgMaxPlayers;

	internal ConfigEntry<float> cfgRenderDistance;

	internal ConfigEntry<int> cfgMaxLoadedBoats;

	internal ConfigEntry<bool> cfgNameTags;

	internal ConfigEntry<bool> cfgGhostLamps;

	internal ConfigEntry<bool> cfgAutoReconnect;

	internal ConfigEntry<bool> cfgHideArchCounts;

	internal ConfigEntry<float> cfgNameTagDistance;

	internal ConfigEntry<bool> cfgBlockSkip;

	internal ConfigEntry<bool> cfgGhostRopes;

	internal ConfigEntry<bool> cfgFixLowFpsDrain;

	internal ConfigEntry<float> cfgDrainRefFps;

	internal ConfigEntry<float> cfgChatFadeSeconds;

		internal ConfigEntry<bool> cfgDisclaimerSeen;

		internal ConfigEntry<bool> cfgHideButton;

		internal ConfigEntry<bool> cfgOceanSync;

		internal ConfigEntry<bool> cfgVerbose;

	internal ConfigEntry<KeyCode> cfgChatKey;

	internal readonly Dictionary<int, GhostBoat> ghosts = new Dictionary<int, GhostBoat>();

	private PlayerEmbarkerNew embarker;

	private Transform cachedPlayerBody;

	private object lastBoat;

	private WaterSampler myWater = new WaterSampler();

	private float sendTimer;

	private float worldTimer;

	internal bool pendingStop;

	internal static ulong LocalSteamId64 = 0uL;

	private static uint currentTicketHandle = 0u;

	private static string steamBackendMode = "NONE";

	private static IntPtr loadedSteamDll = IntPtr.Zero;

	private static bool appIdLogged;

	private readonly List<RankItem> rankList = new List<RankItem>();

	private static readonly Comparison<RankItem> rankCmp = (RankItem a, RankItem b) => a.D.CompareTo(b.D);

	private float nextRank;

	private Transform boundsBoat;

	private Bounds myHullBounds;

	private bool hasMyHullBounds;

	private float nextFindTime;

	private Transform fallbackBoat;

	private float nextFallbackSearch;

	internal Transform cachedBoatT;

	internal readonly List<Sail> cachedSails = new List<Sail>();

	internal Rudder cachedRudder;

	internal GPButtonSteeringWheel cachedWheel;

	private static Dictionary<Type, Dictionary<string, FieldInfo>> fcache = new Dictionary<Type, Dictionary<string, FieldInfo>>();

	private static MethodInfo mSetEmission;

	private static Func<FloatingOriginManager, Vector3, Vector3> fReal;

	private static Func<FloatingOriginManager, Vector3, Vector3> fLocal;

	private static bool methodsInit;

	private readonly List<MapPort> mapPorts = new List<MapPort>();

	private float nextPortScan;

	private bool stormFirst = true;

	private Vector3[] stormTargets;

	private float nextNpcHide;

	private bool hasTimeTarget;

	private float tgtGlobalTime;

	private float tgtTimescale;

	private float tgtRecvAt;

	private int tgtDay;

	private bool windOverridden;

	private readonly Dictionary<GameObject, NpcCache> npcCache = new Dictionary<GameObject, NpcCache>();

	private readonly HashSet<Object> npcTouched = new HashSet<Object>();

	private GameObject[] npcBoatObjs = (GameObject[])(object)new GameObject[0];

	private bool npcCullHooked;

	private SleepSnapshot sleepSnap;

	private bool sleepWarpActive;

	private float lastRegionWeatherAt;

	private string ServersFilePath => Path.Combine(Path.GetDirectoryName(((BaseUnityPlugin)this).Info.Location), "SailwindMP_servers.txt");

	private string RegionAliasPath => Path.Combine(Path.GetDirectoryName(((BaseUnityPlugin)this).Info.Location), "SailwindMP_regions.txt");

	internal static bool Warping
	{
		get
		{
			if (ProtectWorld && (IsHost || IsClient))
			{
				if (!GameState.sleeping)
				{
					return Time.timeScale > 1.01f;
				}
				return true;
			}
			return false;
		}
	}

	private void AvatarPreviewTick()
	{
		if (!showMenu || activeTab != 4)
		{
			if (avRig != null || (Object)(object)avCamGo != (Object)null)
			{
				DestroyAvatarPreview();
			}
		}
		else
		{
			if (myLook == null)
			{
				return;
			}
			try
			{
				if (avRig == null)
				{
					avRig = AvatarRig.Create(myLook, prune: false);
					if (avRig == null)
					{
						avMsg = "Waiting for the game's NPC models to load...";
						return;
					}
					if ((Object)(object)avHolder == (Object)null)
					{
						avHolder = new GameObject("SailwindMP_PreviewHolder");
						Object.DontDestroyOnLoad((Object)(object)avHolder);
					}
					avHolder.transform.position = PreviewOrigin;
					Transform transform = avRig.Root.transform;
					transform.SetParent(avHolder.transform, false);
					transform.localPosition = Vector3.zero;
					transform.localRotation = Quaternion.identity;
					avDirty = false;
					BuildPreviewCamera();
				}
				if (avDirty)
				{
					avRig.Apply(myLook, prune: false);
					avDirty = false;
				}
				avHolder.transform.rotation = Quaternion.Euler(0f, avYaw, 0f);
				avRig.Animate(Time.unscaledDeltaTime, (avMode == 1) ? 2.6f : 0f, avMode == 2, avMode == 3);
				if ((Object)(object)avCam != (Object)null)
				{
					avCam.Render();
				}
			}
			catch (Exception ex)
			{
				avMsg = "Preview error: " + ex.Message;
			}
		}
	}

	private void BuildPreviewCamera()
	{
		if ((Object)(object)avRT == (Object)null)
		{
			avRT = new RenderTexture(480, 660, 24, (RenderTextureFormat)0);
			avRT.antiAliasing = 4;
			((Object)avRT).hideFlags = (HideFlags)61;
		}
		if ((Object)(object)avCamGo == (Object)null)
		{
			avCamGo = new GameObject("SailwindMP_PreviewCam");
			Object.DontDestroyOnLoad((Object)(object)avCamGo);
			avCam = avCamGo.AddComponent<Camera>();
			((Behaviour)avCam).enabled = false;
			avCam.clearFlags = (CameraClearFlags)2;
			avCam.backgroundColor = new Color(0.28f, 0.21f, 0.14f, 1f);
			avCam.fieldOfView = 28f;
			avCam.nearClipPlane = 0.1f;
			avCam.farClipPlane = 14f;
			avCam.allowHDR = false;
			avCam.depth = -100f;
			avCam.targetTexture = avRT;
			avCamGo.transform.position = PreviewOrigin + new Vector3(0f, 0.95f, 5.4f);
			avCamGo.transform.rotation = Quaternion.LookRotation(PreviewOrigin + new Vector3(0f, 0.95f, 0f) - avCamGo.transform.position);
			avLightGo = new GameObject("SailwindMP_PreviewLight");
			Object.DontDestroyOnLoad((Object)(object)avLightGo);
			Light obj = avLightGo.AddComponent<Light>();
			obj.type = (LightType)2;
			obj.range = 12f;
			obj.intensity = 1.4f;
			obj.color = new Color(1f, 0.95f, 0.85f);
			avLightGo.transform.position = PreviewOrigin + new Vector3(1.6f, 2.6f, 3.2f);
		}
	}

	private void DestroyAvatarPreview()
	{
		if (avRig != null)
		{
			avRig.Destroy();
			avRig = null;
		}
		if ((Object)(object)avCamGo != (Object)null)
		{
			Object.Destroy((Object)(object)avCamGo);
			avCamGo = null;
			avCam = null;
		}
		if ((Object)(object)avLightGo != (Object)null)
		{
			Object.Destroy((Object)(object)avLightGo);
			avLightGo = null;
		}
		if ((Object)(object)avHolder != (Object)null)
		{
			Object.Destroy((Object)(object)avHolder);
			avHolder = null;
		}
		if ((Object)(object)avRT != (Object)null)
		{
			avRT.Release();
			Object.Destroy((Object)(object)avRT);
			avRT = null;
		}
		avMsg = "Loading character model...";
	}

	private void LookChanged()
	{
		avDirty = true;
		AvatarLookChanged();
	}

	private void SetLookSlot(LookSlot s, int v)
	{
		myLook.Set(s, v);
		LookChanged();
	}

	private void PartRow(string label, LookSlot s, string[] names = null)
	{
		int num = myLook.Min(s);
		int num2 = myLook.Max(s);
		int num3 = myLook.Get(s);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel(label, 120f, 26f);
		GUI.enabled = num2 > num;
		if (Btn("<", 30f, 26f))
		{
			SetLookSlot(s, (num3 <= num) ? num2 : (num3 - 1));
		}
		GUILayout.Label((num3 < 0) ? "None" : ((names != null && num3 < names.Length) ? names[num3] : (num3 + 1 + " / " + (num2 + 1))), sCenter, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(96f),
			GUILayout.Height(26f)
		});
		if (Btn(">", 30f, 26f))
		{
			SetLookSlot(s, (num3 >= num2) ? num : (num3 + 1));
		}
		GUI.enabled = true;
		GUILayout.EndHorizontal();
	}

	private static bool SameColor(Color32 a, Color32 b)
	{
		if (a.r == b.r && a.g == b.g)
		{
			return a.b == b.b;
		}
		return false;
	}

	private void ColorRow(string label, LookColor c)
	{
		Color32[] array = AvatarLook.Palette(c);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.Label(label, sBold, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(120f),
			GUILayout.Height(22f)
		});
		for (int i = 0; i < array.Length; i++)
		{
			Rect rect = GUILayoutUtility.GetRect(20f, 22f, (GUILayoutOption[])(object)new GUILayoutOption[2]
			{
				GUILayout.Width(20f),
				GUILayout.Height(22f)
			});
			bool num = SameColor(myLook.C[(int)c], array[i]);
			Color color = GUI.color;
			GUI.color = (num ? cGold : cWood);
			GUI.DrawTexture(rect, (Texture)(object)Texture2D.whiteTexture);
			GUI.color = (Color)array[i];
			GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), (Texture)(object)Texture2D.whiteTexture);
			GUI.color = color;
			if ((int)Event.current.type == 0 && rect.Contains(Event.current.mousePosition))
			{
				myLook.C[(int)c] = array[i];
				if (c == LookColor.Skin)
				{
					myLook.C[3] = array[i];
				}
				if (c == LookColor.Hair)
				{
					myLook.C[2] = array[i];
				}
				LookChanged();
				Event.current.Use();
			}
			GUILayout.Space(2f);
		}
		GUILayout.EndHorizontal();
	}

	private void DrawAvatarTab()
	{
		if (myLook == null)
		{
			GUILayout.Label("Character data not ready.", sChipBad, Array.Empty<GUILayoutOption>());
			return;
		}
		if (sCenter == null)
		{
			sCenter = new GUIStyle(sLabel)
			{
				alignment = (TextAnchor)4,
				wordWrap = false,
				margin = new RectOffset(0, 0, 3, 3)
			};
		}
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.BeginVertical(sCard, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(264f) });
		Rect rect = GUILayoutUtility.GetRect(240f, 330f);
		if ((Object)(object)avRT != (Object)null && avRig != null)
		{
			GUI.DrawTexture(rect, (Texture)(object)avRT, (ScaleMode)0, false);
		}
		else
		{
			GUI.Label(rect, avMsg, sSmall);
		}
		Event current = Event.current;
		if ((int)current.type == 3 && rect.Contains(current.mousePosition))
		{
			avYaw -= current.delta.x * 0.9f;
			current.Use();
		}
		GUILayout.Label("Drag the preview to rotate", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		string[] array = new string[4] { "Idle", "Walk", "Crouch", "Swim" };
		for (int i = 0; i < array.Length; i++)
		{
			if (Btn(array[i], 55f, 24f, (i == avMode) ? sBtnPrimary : sBtn))
			{
				avMode = i;
			}
		}
		GUILayout.EndHorizontal();
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		if (Btn("Randomize", 118f, 28f))
		{
			myLook = AvatarLook.Random(Environment.TickCount);
			LookChanged();
		}
		if (Btn("Reset", 118f, 28f, sBtnDanger))
		{
			myLook = AvatarLook.Random((int)(LocalSteamId64 % int.MaxValue) + 17);
			LookChanged();
		}
		GUILayout.EndHorizontal();
		GUILayout.EndVertical();
		GUILayout.Space(8f);
		avScroll = GUILayout.BeginScrollView(avScroll, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(425f) });
		GUILayout.Label("Body", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Body type", 120f, 26f);
		if (Btn("Male", 80f, 26f, myLook.Female ? sBtn : sBtnPrimary))
		{
			SetLookSlot(LookSlot.Gender, 0);
		}
		if (Btn("Female", 80f, 26f, myLook.Female ? sBtnPrimary : sBtn))
		{
			SetLookSlot(LookSlot.Gender, 1);
		}
		GUILayout.EndHorizontal();
		PartRow("Head type", LookSlot.HeadNoElem, new string[2] { "Detailed", "Plain" });
		PartRow("Head", LookSlot.Head);
		PartRow("Eyebrows", LookSlot.Eyebrow);
		if (!myLook.Female)
		{
			PartRow("Facial hair", LookSlot.FacialHair);
		}
		PartRow("Hair", LookSlot.Hair);
		PartRow("Head cover", LookSlot.HatType, new string[4] { "None", "Cap + hair", "Hat / no beard", "Hood / no hair" });
		if (myLook.Get(LookSlot.HatType) > 0)
		{
			PartRow("Cover model", LookSlot.Hat);
		}
		PartRow("Elf ears", LookSlot.Ear);
		GUILayout.Space(6f);
		GUILayout.Label("Clothes", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		PartRow("Torso", LookSlot.Torso);
		PartRow("Arms", LookSlot.Arms);
		PartRow("Hands", LookSlot.Hands);
		PartRow("Hips", LookSlot.Hips);
		PartRow("Legs", LookSlot.Legs);
		GUILayout.Space(6f);
		GUILayout.Label("Accessories", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		PartRow("Back", LookSlot.Back);
		PartRow("Shoulders", LookSlot.Shoulders);
		PartRow("Elbows", LookSlot.Elbows);
		PartRow("Belt / hips", LookSlot.HipsAtt);
		PartRow("Knees", LookSlot.Knees);
		GUILayout.Space(6f);
		GUILayout.Label("Colors", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		ColorRow("Skin", LookColor.Skin);
		ColorRow("Hair", LookColor.Hair);
		ColorRow("Cloth 1", LookColor.Primary);
		ColorRow("Cloth 2", LookColor.Secondary);
		ColorRow("Leather 1", LookColor.LeatherPrimary);
		ColorRow("Leather 2", LookColor.LeatherSecondary);
		ColorRow("Metal 1", LookColor.MetalPrimary);
		ColorRow("Metal 2", LookColor.MetalSecondary);
		GUILayout.Space(6f);
		GUILayout.Label((IsHost || IsClient) ? "Changes are sent to other players automatically." : "Saved locally. Other players see it when you join a server.", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.EndScrollView();
		GUILayout.EndHorizontal();
	}

	private void AvatarInit()
	{
		cfgLook = ((BaseUnityPlugin)this).Config.Bind<string>("Avatar", "Look", "", "Encoded character look (use the Character tab in the F9 menu)");
		cfgAvatarYOffset = ((BaseUnityPlugin)this).Config.Bind<float>("Avatar", "YOffset", 0f, "Vertical offset of other players' character models (meters). Raise it if feet sink into the deck");
		cfgAvatarScale = ((BaseUnityPlugin)this).Config.Bind<float>("Avatar", "Scale", 1f, "Size multiplier of other players' character models (1 = about 1.85 m tall)");
		AvatarYOffset = cfgAvatarYOffset.Value;
		AvatarScale = Mathf.Clamp(cfgAvatarScale.Value, 0.5f, 2f);
		myLook = AvatarLook.FromBase64(cfgLook.Value);
		if (myLook == null)
		{
			myLook = AvatarLook.Random((int)(LocalSteamId64 % int.MaxValue) + 17);
			cfgLook.Value = myLook.ToBase64();
		}
	}

	private void AvatarShutdown()
	{
		DestroyAvatarPreview();
	}

	internal string AvatarSigSuffix()
	{
		if (myLook == null)
		{
			return "";
		}
		return "|LOOK:" + myLook.ToBase64() + "|POSE:" + curPose;
	}

	internal void AvatarLookChanged()
	{
		myLook.Clamp();
		cfgLook.Value = myLook.ToBase64();
		nextMetaCheck = 0f;
	}

	private void AvatarNetTick(float dt)
	{
		if (net == null)
		{
			return;
		}
		poseTimer += dt;
		if (poseTimer < 0.1f)
		{
			return;
		}
		poseTimer = 0f;
		if (((Object)(object)crouchComp == (Object)null || (Object)(object)swimComp == (Object)null) && Time.unscaledTime >= nextAvFind)
		{
			nextAvFind = Time.unscaledTime + 2f;
			if ((Object)(object)crouchComp == (Object)null)
			{
				crouchComp = Object.FindObjectOfType<PlayerCrouching>();
			}
			if ((Object)(object)swimComp == (Object)null)
			{
				swimComp = Object.FindObjectOfType<PlayerSwimming>();
			}
		}
		byte b = 0;
		try
		{
			if ((Object)(object)crouchComp != (Object)null && F<bool>(crouchComp, "crouching"))
			{
				b |= 1;
			}
			if ((Object)(object)swimComp != (Object)null && F<bool>(swimComp, "swimming"))
			{
				b |= 2;
			}
		}
		catch
		{
		}
		float unscaledTime = Time.unscaledTime;
		if (b != candPose)
		{
			candPose = b;
			candSince = unscaledTime;
		}
		if (candPose != curPose && unscaledTime - candSince >= 0.3f)
		{
			curPose = candPose;
			nextMetaCheck = 0f;
			if (cfgVerbose.Value) Logger.LogInfo((object)("Avatar pose -> " + curPose + " (1=crouch, 2=swim) crouchComp=" + ((Object)(object)crouchComp != (Object)null) + " swimComp=" + ((Object)(object)swimComp != (Object)null)));
		}
	}

	internal static Color ColorForId(int id)
	{
		return Color.HSVToRGB((float)((uint)(id * 2654435761u) % 360) / 360f, 0.55f, 0.55f);
	}

	internal static string SanitizeChat(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(Mathf.Min(s.Length, 200));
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

	internal void AddChatLine(int senderId, string name, string text, bool system = false, int channel = 0)
	{
		if (system || !mutedIds.Contains(senderId))
		{
			chatLines.Add(new ChatLine
			{
				Name = name,
				Text = text,
				System = system,
				Born = Time.unscaledTime,
				Channel = channel,
				NameColor = (Color)(system ? new Color(0.35f, 0.25f, 0.1f) : ColorForId(senderId))
				});
				if (!system && (!chatOpen || chatTab != channel))
				{
					chatUnread[channel & 1]++;
				}
			while (chatLines.Count > 120)
			{
				chatLines.RemoveAt(0);
			}
		}
	}

	internal void SystemMessage(string text)
	{
		AddChatLine(0, "", text, system: true);
	}

	private void HandleChatKeys()
	{
		if (!IsHost && !IsClient)
		{
			if (chatOpen)
			{
				SetChatOpen(open: false);
			}
		}
		else if (!chatOpen && !showMenu && Input.GetKeyDown(cfgChatKey.Value))
		{
			SetChatOpen(open: true);
		}
		else if (chatOpen && Input.GetKeyDown((KeyCode)27))
		{
			SetChatOpen(open: false);
		}
	}

	internal void SetChatOpen(bool open)
	{
		if (chatOpen != open)
		{
			chatOpen = open;
			if (open)
			{
				chatInput = "";
				chatFocusPending = true;
				chatOpenedFrame = Time.frameCount;
			}
			try
			{
				MouseLook.ToggleMouseLookAndCursor(!open);
			}
			catch
			{
				Cursor.visible = open;
				Cursor.lockState = (open ? CursorLockMode.None : CursorLockMode.Locked);
			}
			SetPlayerMovementEnabled(!open);
		}
	}

	private static void SetPlayerMovementEnabled(bool enabled)
	{
		try
		{
			FieldInfo field = typeof(Refs).GetField("ovrController", BindingFlags.Static | BindingFlags.Public);
			object obj = ((field != null) ? field.GetValue(null) : null);
			if (obj == null)
			{
				return;
			}
			string[] array = new string[2] { "EnableLinearMovement", "EnableRotation" };
			foreach (string name in array)
			{
				FieldInfo field2 = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public);
				if (field2 != null && field2.FieldType == typeof(bool))
				{
					field2.SetValue(obj, enabled);
				}
			}
		}
		catch
		{
		}
	}

	internal void SubmitChat()
	{
		string text = SanitizeChat(chatInput);
		chatInput = "";
		SetChatOpen(open: false);
		if (text.Length != 0 && !(Time.unscaledTime - lastChatSent < 0.4f))
		{
			lastChatSent = Time.unscaledTime;
			if (text.StartsWith("/"))
			{
				HandleChatCommand(text);
				return;
			}
			AddChatLine(myId, cfgName.Value, text, system: false, chatTab);
			SendChatPacket(text, chatTab);
		}
	}

	private void SendChatPacket(string text, int channel)
	{
		if (net != null)
		{
			writer.Reset();
			writer.Put((byte)10);
			writer.Put(myId);
			writer.Put(text);
			writer.Put((byte)channel);
			if (IsHost)
			{
				net.SendToAll(writer, DeliveryMethod.ReliableOrdered);
			}
			else if (serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected)
			{
				SecureSend(writer, DeliveryMethod.ReliableOrdered);
			}
		}
	}

	private void HandleChatCommand(string cmd)
	{
		string text = cmd.ToLowerInvariant();
		if (text.StartsWith("/mute ") || text.StartsWith("/unmute "))
		{
			bool flag = text.StartsWith("/mute ");
			string text2 = cmd.Substring(cmd.IndexOf(' ') + 1).Trim();
			foreach (KeyValuePair<int, string> playerName in playerNames)
			{
				if (playerName.Key != myId && playerName.Value.IndexOf(text2, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					if (flag)
					{
						mutedIds.Add(playerName.Key);
					}
					else
					{
						mutedIds.Remove(playerName.Key);
					}
					SystemMessage((flag ? "Muted " : "Unmuted ") + playerName.Value + ".");
					return;
				}
			}
			SystemMessage("No player matches \"" + text2 + "\".");
		}
		else if (text == "/help")
		{
			SystemMessage("Commands: /mute <name>, /unmute <name>, /kick <name>, /newwind, /wind <angle> <speed>, /storm [dist|off], /weather (admin).");
		}
		else if (text.StartsWith("/kick ") || text.StartsWith("/newwind") || text.StartsWith("/wind") || text.StartsWith("/storm") || text.StartsWith("/weather"))
		{
			SendAdminCommand(cmd);
		}
		else
		{
			SystemMessage("Unknown command. Type /help.");
		}
	}

	private void OnChatPacket(NetPeer peer, NetPacketReader r)
	{
		int num = r.GetInt();
		string text = SanitizeChat(r.GetString());
		int channel = ((r.AvailableBytes >= 1) ? r.GetByte() : 0);
		if (channel < 0 || channel > 1)
		{
			channel = 0;
		}
		if (text.Length == 0)
		{
			return;
		}
		if (IsHost && peer != null && peer.Tag is int num2)
		{
			num = num2;
			if (!ChatRateOk(num2))
			{
				return;
			}
			writer.Reset();
			writer.Put((byte)10);
			writer.Put(num);
			writer.Put(text);
			writer.Put((byte)channel);
			net.SendToAll(writer, DeliveryMethod.ReliableOrdered, peer);
		}
		if (num != myId)
		{
			string value;
			string name = (playerNames.TryGetValue(num, out value) ? value : ("Player " + num));
			if (channel == 1 && !IsSenderNear(num))
			{
				return;
			}
			AddChatLine(num, name, text, system: false, channel);
		}
	}

	private bool IsSenderNear(int id)
	{
		if (ghosts.TryGetValue(id, out var value) && value != null && value.HasPosition && value.TryGetLocalPos(out var p))
		{
			Transform val = GetMyBoatTransform() ?? GetMyPlayerTransform();
			if ((Object)(object)val == (Object)null)
			{
				return false;
			}
			return (p - val.position).sqrMagnitude <= LocalChatRange * LocalChatRange;
		}
		return false;
	}

	private GUIStyle sChatTabText;

	private void DrawChatTab(Rect r, int idx, string label)
	{
		if (sChatTabText == null)
		{
			sChatTabText = new GUIStyle(sChatLine);
			sChatTabText.alignment = (TextAnchor)4;
		}
		bool flag = chatTab == idx;
		Color color = GUI.color;
		GUI.color = (flag ? new Color(1f, 0.85f, 0.45f, 1f) : new Color(1f, 1f, 1f, 0.6f));
		GUI.Box(r, GUIContent.none, sChatBox);
		string text = label + ((!flag && chatUnread[idx] > 0) ? (" (" + chatUnread[idx] + ")") : "");
		GUI.color = (flag ? new Color(1f, 0.92f, 0.6f, 1f) : new Color(1f, 1f, 1f, 0.8f));
		if (GUI.Button(r, text, sChatTabText))
		{
			chatTab = idx;
			chatUnread[idx] = 0;
			chatFocusPending = true;
		}
		GUI.color = color;
	}

	private bool ChatRateOk(int id)
	{
		if (!chatTimes.TryGetValue(id, out var value))
		{
			value = new Queue<float>();
			chatTimes[id] = value;
		}
		float unscaledTime = Time.unscaledTime;
		while (value.Count > 0 && unscaledTime - value.Peek() > 6f)
		{
			value.Dequeue();
		}
		if (value.Count >= 5)
		{
			return false;
		}
		value.Enqueue(unscaledTime);
		return true;
	}

	internal void PushToast(string text, ToastKind kind = ToastKind.Info)
	{
		if (!string.IsNullOrEmpty(text))
		{
			toasts.Add(new Toast
			{
				Text = text,
				Kind = kind,
				Born = Time.unscaledTime
			});
			while (toasts.Count > 4)
			{
				toasts.RemoveAt(0);
			}
		}
	}

	private static Texture2D Rounded(Color fill, Color border, int borderPx, int radius = 8)
	{
		int num = radius * 2 + 4;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false);
		((Object)val).hideFlags = (HideFlags)61;
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = Mathf.Clamp((float)j + 0.5f, (float)radius, (float)(num - radius));
				float num3 = Mathf.Clamp((float)i + 0.5f, (float)radius, (float)(num - radius));
				float num4 = Mathf.Sqrt(((float)j + 0.5f - num2) * ((float)j + 0.5f - num2) + ((float)i + 0.5f - num3) * ((float)i + 0.5f - num3));
				float num5 = (float)radius - num4;
				float num6 = Mathf.Clamp01(num5 + 0.5f);
				Color val2 = ((num5 < (float)borderPx) ? border : fill);
				if (borderPx <= 0)
				{
					val2 = fill;
				}
				val.SetPixel(j, i, new Color(val2.r, val2.g, val2.b, val2.a * num6));
			}
		}
		val.Apply();
		((Texture)val).filterMode = (FilterMode)1;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static Texture2D Shaded(Color fill, Color border, bool pressed = false, int radius = 7, int borderPx = 2)
	{
		int num = radius * 2 + 4;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, false);
		((Object)val).hideFlags = (HideFlags)61;
		Color val2 = Color.Lerp(fill, Color.white, 0.26f);
		Color val3 = Color.Lerp(fill, Color.black, 0.3f);
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = Mathf.Clamp((float)j + 0.5f, (float)radius, (float)(num - radius));
				float num3 = Mathf.Clamp((float)i + 0.5f, (float)radius, (float)(num - radius));
				float num4 = Mathf.Sqrt(((float)j + 0.5f - num2) * ((float)j + 0.5f - num2) + ((float)i + 0.5f - num3) * ((float)i + 0.5f - num3));
				float num5 = (float)radius - num4;
				float num6 = Mathf.Clamp01(num5 + 0.5f);
				float num7 = (float)i / (float)(num - 1);
				Color val4 = (pressed ? Color.Lerp(val2, val3, num7) : Color.Lerp(val3, val2, num7));
				Color val5 = ((num5 < (float)borderPx) ? border : val4);
				if (!pressed && num5 >= (float)borderPx && num5 < (float)borderPx + 1f && num7 > 0.5f)
				{
					val5 = Color.Lerp(val5, Color.white, 0.38f);
				}
				if (num5 < (float)borderPx && num7 < 0.4f)
				{
					val5 = Color.Lerp(border, Color.black, 0.35f);
				}
				val.SetPixel(j, i, new Color(val5.r, val5.g, val5.b, val5.a * num6));
			}
		}
		val.Apply();
		((Texture)val).filterMode = (FilterMode)1;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		return val;
	}

	private static Texture2D Pill(Color fill, Color border)
	{
		int num = 184;
		int num2 = 96;
		float num3 = (float)num2 * 0.5f;
		float num4 = 8f;
		Texture2D val = new Texture2D(num, num2, (TextureFormat)4, true)
		{
			hideFlags = (HideFlags)61
		};
		Color val2 = Color.Lerp(fill, Color.white, 0.14f);
		Color val3 = Color.Lerp(fill, Color.black, 0.22f);
		Color[] array = (Color[])(object)new Color[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num5 = (float)j + 0.5f;
				float num6 = (float)i + 0.5f;
				float num7 = Mathf.Clamp(num5, num3, (float)num - num3);
				float num8 = Mathf.Sqrt((num5 - num7) * (num5 - num7) + (num6 - num3) * (num6 - num3)) - num3;
				float num9 = Mathf.Clamp01(0.5f - num8);
				if (num9 <= 0f)
				{
					array[i * num + j] = Color.clear;
					continue;
				}
				float num10 = num6 / (float)num2;
				Color val4 = Color.Lerp(val2, val3, num10);
				if (num8 > 0f - num4)
				{
					val4 = Color.Lerp(border, Color.black, (num8 > (0f - num4) * 0.5f && num10 < 0.35f) ? 0.25f : 0f);
				}
				else if (num8 > 0f - num4 - 10f && num10 > 0.5f)
				{
					val4 = Color.Lerp(val4, Color.black, 0.18f);
				}
				array[i * num + j] = new Color(val4.r, val4.g, val4.b, num9);
			}
		}
		val.SetPixels(array);
		val.Apply(true);
		((Texture)val).filterMode = (FilterMode)2;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		((Texture)val).anisoLevel = 4;
		return val;
	}

	private static Texture2D Knob()
	{
		int num = 112;
		float num2 = 40f;
		Texture2D val = new Texture2D(num, num, (TextureFormat)4, true)
		{
			hideFlags = (HideFlags)61
		};
		Color[] array = (Color[])(object)new Color[num * num];
		float num3 = (float)num * 0.5f;
		Color val2 = default(Color);
		val2 = new Color(1f, 0.99f, 0.93f);
		Color val3 = default(Color);
		val3 = new Color(0.86f, 0.81f, 0.7f);
		Color val4 = default(Color);
		val4 = new Color(0.45f, 0.36f, 0.24f);
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num4 = (float)j + 0.5f;
				float num5 = (float)i + 0.5f;
				float num6 = Mathf.Sqrt((num4 - num3) * (num4 - num3) + (num5 - num3) * (num5 - num3)) - num2;
				float num7 = Mathf.Sqrt((num4 - num3) * (num4 - num3) + (num5 - (num3 - 8.8f)) * (num5 - (num3 - 8.8f))) - num2;
				float num8 = 0.38f * Mathf.Clamp01(1f - num7 / 12.8f) * ((num7 > 0f) ? 1f : 1f);
				float num9 = Mathf.Clamp01(0.5f - num6);
				Color val5;
				float num11;
				if (num9 > 0f)
				{
					float num10 = Mathf.Clamp01((num5 - (num3 - num2)) / (2f * num2));
					val5 = Color.Lerp(val3, val2, num10);
					if (num6 > -5.6f)
					{
						val5 = Color.Lerp(val5, val4, 0.55f);
					}
					num11 = 1f;
					val5 = Color.Lerp(new Color(0f, 0f, 0f), val5, num9);
					num11 = Mathf.Max(num9, num8);
				}
				else
				{
					val5 = Color.black;
					num11 = Mathf.Max(0f, num8);
				}
				array[i * num + j] = new Color(val5.r, val5.g, val5.b, num11);
			}
		}
		val.SetPixels(array);
		val.Apply(true);
		((Texture)val).filterMode = (FilterMode)2;
		((Texture)val).wrapMode = (TextureWrapMode)1;
		((Texture)val).anisoLevel = 4;
		return val;
	}

	private static Texture2D Solid(Color c)
	{
		Texture2D val = new Texture2D(1, 1, (TextureFormat)4, false)
		{
			hideFlags = (HideFlags)61
		};
		val.SetPixel(0, 0, c);
		val.Apply();
		return val;
	}

	private static Texture2D Circle(Color c, int size = 16)
	{
		Texture2D val = new Texture2D(size, size, (TextureFormat)4, false)
		{
			hideFlags = (HideFlags)61
		};
		float num = (float)size * 0.5f;
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float num2 = Vector2.Distance(new Vector2((float)j + 0.5f, (float)i + 0.5f), new Vector2(num, num));
				val.SetPixel(j, i, new Color(c.r, c.g, c.b, Mathf.Clamp01(num - num2)));
			}
		}
		val.Apply();
		((Texture)val).filterMode = (FilterMode)1;
		return val;
	}

	private static GUIStyle Box9(Texture2D tex, int border, int pad = 8)
	{
		GUIStyle val = new GUIStyle();
		val.normal.background = tex;
		val.border = new RectOffset(border, border, border, border);
		val.padding = new RectOffset(pad, pad, pad, pad);
		return val;
	}

	private void EnsureUi()
	{
		if (!uiReady)
		{
			uiReady = true;
			tPanel = Rounded(cParchment, cWood, 4, 12);
			tPanelDark = Rounded(cParchmentDark, new Color(0.55f, 0.4f, 0.22f), 1);
			tWoodBtn = Shaded(cWoodLight, cWood);
			tWoodBtnHover = Shaded(new Color(0.58f, 0.38f, 0.21f), cWood);
			tWoodBtnDown = Shaded(new Color(0.4f, 0.25f, 0.13f), cWood, pressed: true);
			tPrimary = Shaded(new Color(0.15f, 0.5f, 0.37f), new Color(0.07f, 0.28f, 0.2f));
			tPrimaryHover = Shaded(new Color(0.19f, 0.6f, 0.45f), new Color(0.07f, 0.28f, 0.2f));
			tDanger = Shaded(new Color(0.62f, 0.2f, 0.16f), new Color(0.35f, 0.1f, 0.08f));
			tDangerHover = Shaded(new Color(0.75f, 0.25f, 0.2f), new Color(0.35f, 0.1f, 0.08f));
			tInput = Rounded(new Color(0.98f, 0.94f, 0.82f), new Color(0.5f, 0.36f, 0.2f), 2, 6);
			tRowA = Solid(new Color(0.88f, 0.8f, 0.63f, 0.55f));
			tRowB = Solid(new Color(0.93f, 0.86f, 0.7f, 0f));
			tRowHover = Solid(new Color(0.97f, 0.88f, 0.6f, 0.85f));
			tRowSel = Solid(new Color(0.86f, 0.66f, 0.22f, 0.55f));
			tToast = Rounded(new Color(0.16f, 0.1f, 0.06f, 0.94f), cGold, 2, 9);
			tChat = Rounded(new Color(0.1f, 0.06f, 0.03f, 0.72f), new Color(0.86f, 0.66f, 0.22f, 0.6f), 1, 8);
			tDot = Circle(Color.white);
			tLine = Solid(new Color(0.4f, 0.27f, 0.14f, 0.9f));
			tSwitchOn = Pill(cGood, new Color(0.07f, 0.28f, 0.2f));
			tSwitchOff = Pill(new Color(0.6f, 0.5f, 0.37f), new Color(0.35f, 0.27f, 0.17f));
			tKnob = Knob();
			tTrack = Rounded(new Color(0.82f, 0.72f, 0.54f), new Color(0.6f, 0.45f, 0.27f), 1, 4);
			tThumb = Rounded(new Color(0.55f, 0.37f, 0.2f), cWood, 1, 4);
			tThumbHover = Rounded(new Color(0.68f, 0.46f, 0.25f), cWood, 1, 4);
			tSlideKnob = Rounded(cWoodLight, cWood, 2, 6);
			tSlideKnobHover = Rounded(new Color(0.7f, 0.48f, 0.27f), cWood, 2, 6);
			sScrollV = Box9(tTrack, 5, 0);
			sScrollV.fixedWidth = 10f;
			sScrollV.margin = new RectOffset(4, 0, 0, 0);
			sScrollThumbV = Box9(tThumb, 5, 0);
			sScrollThumbV.fixedWidth = 10f;
			sScrollThumbV.hover.background = tThumbHover;
			sScrollThumbV.active.background = tThumbHover;
			sNoBtn = new GUIStyle();
			sNoBtn.fixedWidth = 0f;
			sNoBtn.fixedHeight = 0f;
			sSliderH = Box9(tTrack, 5, 0);
			sSliderH.fixedHeight = 8f;
			sSliderH.margin = new RectOffset(0, 0, 0, 0);
			sSliderKnob = new GUIStyle();
			sSliderKnob.normal.background = tSlideKnob;
			sSliderKnob.hover.background = tSlideKnobHover;
			sSliderKnob.active.background = tSlideKnobHover;
			sSliderKnob.border = new RectOffset(8, 8, 8, 8);
			sSliderKnob.fixedWidth = 16f;
			sSliderKnob.fixedHeight = 16f;
			sWindow = Box9(tPanel, 16, 14);
			sTitle = new GUIStyle
			{
				fontSize = 24,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			sTitle.normal.textColor = cInk;
			sSub = new GUIStyle
			{
				fontSize = 15,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			sSub.normal.textColor = cWood;
			sLabel = new GUIStyle
			{
				fontSize = 14,
				alignment = (TextAnchor)3,
				wordWrap = true
			};
			sLabel.normal.textColor = cInk;
			sBold = new GUIStyle(sLabel)
			{
				fontStyle = (FontStyle)1,
				wordWrap = false
			};
			sRowLabel = new GUIStyle(sBold)
			{
				alignment = (TextAnchor)3,
				margin = new RectOffset(0, 0, 3, 3)
			};
			sSmall = new GUIStyle(sLabel)
			{
				fontSize = 12
			};
			sSmall.normal.textColor = new Color(0.36f, 0.25f, 0.14f);
			sInput = Box9(tInput, 6, 6);
			sInput.fontSize = 14;
			sInput.alignment = (TextAnchor)3;
			sInput.clipping = (TextClipping)1;
			sInput.normal.textColor = cInk;
			sInput.focused.textColor = cInk;
			sInput.focused.background = tInput;
			sInput.hover.background = tInput;
			sInput.hover.textColor = cInk;
			sInput.margin = new RectOffset(2, 2, 3, 3);
			sBtn = Box9(tWoodBtn, 7, 6);
			sBtn.fontSize = 14;
			sBtn.fontStyle = (FontStyle)1;
			sBtn.alignment = (TextAnchor)4;
			sBtn.normal.textColor = new Color(0.97f, 0.92f, 0.78f);
			sBtn.hover.background = tWoodBtnHover;
			sBtn.hover.textColor = Color.white;
			sBtn.active.background = tWoodBtnDown;
			sBtn.active.textColor = cGold;
			sBtn.margin = new RectOffset(3, 3, 3, 3);
			sBtnPrimary = new GUIStyle(sBtn);
			sBtnPrimary.normal.background = tPrimary;
			sBtnPrimary.hover.background = tPrimaryHover;
			sBtnPrimary.active.background = tPrimary;
			sBtnDanger = new GUIStyle(sBtn);
			sBtnDanger.normal.background = tDanger;
			sBtnDanger.hover.background = tDangerHover;
			sBtnDanger.active.background = tDanger;
			sTab = new GUIStyle
			{
				fontSize = 15,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)4
			};
			sTab.normal.textColor = new Color(0.45f, 0.32f, 0.18f);
			sTab.hover.textColor = cInk;
			sTabActive = new GUIStyle(sTab);
			sTabActive.normal.textColor = cInk;
			sTabActive.hover.textColor = cInk;
			sHud = Box9(tWoodBtn, 7, 6);
			sHud.fontSize = 13;
			sHud.fontStyle = (FontStyle)1;
			sHud.alignment = (TextAnchor)4;
			sHud.normal.textColor = new Color(0.97f, 0.92f, 0.78f);
			sHud.hover.background = tWoodBtnHover;
			sHud.hover.textColor = Color.white;
			sHud.active.background = tWoodBtnDown;
			sChip = new GUIStyle(sBold)
			{
				fontSize = 13
			};
			sChip.normal.textColor = cGood;
			sChipBad = new GUIStyle(sChip);
			sChipBad.normal.textColor = cBad;
			sRow = new GUIStyle
			{
				padding = new RectOffset(8, 8, 3, 3)
			};
			sRowSel = new GUIStyle(sRow);
			sToast = Box9(tToast, 9, 10);
			sToast.fontSize = 14;
			sToast.alignment = (TextAnchor)3;
			sToast.wordWrap = true;
			sToast.normal.textColor = new Color(0.98f, 0.94f, 0.82f);
			sChatLine = new GUIStyle
			{
				fontSize = 14,
				wordWrap = true,
				richText = false,
				alignment = (TextAnchor)0
			};
			sChatLine.normal.textColor = Color.white;
			sChatBox = Box9(tChat, 8, 8);
			sChatInput = Box9(tInput, 6, 6);
			sChatInput.fontSize = 14;
			sChatInput.normal.textColor = cInk;
			sChatInput.focused.textColor = cInk;
			sChatInput.focused.background = tInput;
			sCard = Box9(tPanelDark, 8, 10);
			sCard.margin = new RectOffset(4, 4, 7, 7);
		}
	}

	private bool Btn(string text, float w, float h = 30f, GUIStyle style = null)
	{
		return GUILayout.Button(text, style ?? sBtn, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(w),
			GUILayout.Height(h)
		});
	}

	private void RowLabel(string text, float w, float h = 28f)
	{
		GUILayout.Label(text, sRowLabel, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(w),
			GUILayout.Height(h)
		});
	}

	private float CenteredSlider(float v, float min, float max, float w)
	{
		GUILayout.BeginVertical((GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(w),
			GUILayout.Height(34f)
		});
		GUILayout.FlexibleSpace();
		v = GUILayout.HorizontalSlider(v, min, max, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(w) });
		GUILayout.FlexibleSpace();
		GUILayout.EndVertical();
		return v;
	}

	private void Dot(Color c, float size = 12f)
	{
		Rect rect = GUILayoutUtility.GetRect(size, size, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(size),
			GUILayout.Height(size)
		});
		rect.y = rect.y + 4f;
		Color color = GUI.color;
		GUI.color = c;
		GUI.DrawTexture(rect, (Texture)(object)tDot);
		GUI.color = color;
	}

	private void Separator()
	{
		GUI.DrawTexture(GUILayoutUtility.GetRect(10f, 2f, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.ExpandWidth(true) }), (Texture)(object)tLine);
	}

	private bool Switch(string label, bool value, float width = 330f)
	{
		GUILayout.BeginHorizontal((GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(width),
			GUILayout.Height(36f)
		});
		GUILayout.Label(label, sLabel, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(width - 62f),
			GUILayout.Height(36f)
		});
		Rect rect = GUILayoutUtility.GetRect(46f, 36f, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(46f),
			GUILayout.Height(36f)
		});
		if (!switchAnim.TryGetValue(label, out var value2))
		{
			value2 = (value ? 1f : 0f);
		}
		if ((int)Event.current.type == 7)
		{
			value2 = Mathf.MoveTowards(value2, value ? 1f : 0f, Time.unscaledDeltaTime * 8f);
			switchAnim[label] = value2;
		}
		float num = value2 * value2 * (3f - 2f * value2);
		Rect val = default(Rect);
		val = new Rect(rect.x, rect.y + 6f, 46f, 24f);
		Color color = GUI.color;
		GUI.DrawTexture(val, (Texture)(object)tSwitchOff);
		GUI.color = new Color(color.r, color.g, color.b, color.a * num);
		GUI.DrawTexture(val, (Texture)(object)tSwitchOn);
		GUI.color = color;
		GUI.DrawTexture(new Rect(val.x + 12f + num * 22f - 14f, val.y + 12f - 14f, 28f, 28f), (Texture)(object)tKnob);
		if ((int)Event.current.type == 0 && rect.Contains(Event.current.mousePosition))
		{
			value = !value;
			Event.current.Use();
		}
		GUILayout.EndHorizontal();
		return value;
	}

	private static void SignalBars(Rect r, int pingMs, bool online)
	{
		int num = (online ? ((pingMs < 60) ? 4 : ((pingMs < 120) ? 3 : ((pingMs >= 220) ? 1 : 2))) : 0);
		for (int i = 0; i < 4; i++)
		{
			float num2 = 5f + (float)i * 4f;
			Rect val = new Rect(r.x + (float)i * 6f, r.y + r.height - num2, 4f, num2);
			Color color = GUI.color;
			GUI.color = (Color)((i < num) ? ((num >= 3) ? cGood : ((num == 2) ? cGold : cBad)) : new Color(0.4f, 0.3f, 0.2f, 0.35f));
			GUI.DrawTexture(val, (Texture)(object)Texture2D.whiteTexture);
			GUI.color = color;
		}
	}

	private string ConnectionStateText()
	{
		if (IsHost)
		{
			return "Hosting";
		}
		if (IsClient)
		{
			if (serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected)
			{
				if (!IsAdmin)
				{
					return "Connected";
				}
				return "Connected (admin)";
			}
			return "Connecting...";
		}
		return "Offline";
	}

	private void CopyBestAddress()
	{
		RefreshLocalAddresses();
		string text = null;
		string[] array = localAddresses;
		foreach (string text2 in array)
		{
			if (text2.IndexOf("(LAN)", StringComparison.Ordinal) < 0)
			{
				text = text2;
				break;
			}
		}
		if (text == null && localAddresses.Length != 0)
		{
			text = localAddresses[0];
		}
		if (text == null)
		{
			PushToast("No network address found", ToastKind.Error);
			return;
		}
		GUIUtility.systemCopyBuffer = text.Substring(0, text.IndexOf(' ')) + ":" + cfgPort.Value;
		PushToast("Address copied to clipboard", ToastKind.Success);
	}

	private void RefreshLocalAddresses()
	{
		nextAddressScan = Time.unscaledTime + 10f;
		List<string> list = new List<string>();
		try
		{
			NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
			foreach (NetworkInterface networkInterface in allNetworkInterfaces)
			{
				if (networkInterface.OperationalStatus != OperationalStatus.Up || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
				{
					continue;
				}
				foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
				{
					if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork)
					{
						string text = unicastAddress.Address.ToString();
						string text2 = ((networkInterface.Name.IndexOf("radmin", StringComparison.OrdinalIgnoreCase) >= 0 || text.StartsWith("26.")) ? "Radmin VPN" : ((networkInterface.Name.IndexOf("hamachi", StringComparison.OrdinalIgnoreCase) >= 0 || text.StartsWith("25.")) ? "Hamachi" : ((networkInterface.Name.IndexOf("zerotier", StringComparison.OrdinalIgnoreCase) >= 0) ? "ZeroTier" : "LAN")));
						list.Add(text + "  (" + text2 + ")");
					}
				}
			}
		}
		catch
		{
		}
		localAddresses = list.ToArray();
	}

	private void OnGUI()
	{
		if (!IsSaveLoaded())
		{
			if (showMenu)
			{
				SetMenuOpen(open: false);
			}
			if (chatOpen)
			{
				SetChatOpen(open: false);
			}
			return;
		}
		EnsureUi();
		if (!cfgDisclaimerSeen.Value && !showMenu)
		{
			SetMenuOpen(open: true);
		}
		if ((int)Event.current.type == 8)
		{
			menuAnim = Mathf.MoveTowards(menuAnim, showMenu ? 1f : 0f, Time.unscaledDeltaTime * 6f);
		}
		uiScale = Mathf.Clamp((float)Screen.height / 1080f, 0.75f, 2.2f);
		Matrix4x4 matrix = GUI.matrix;
		GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
		float vw = (float)Screen.width / uiScale;
		float vh = (float)Screen.height / uiScale;
		try
		{
			DrawNameTags(vw, vh);
			DrawHud(vw);
			DrawChat(vw, vh);
			DrawToasts(vw);
			if (menuAnim > 0.01f)
			{
				GUISkin skin = GUI.skin;
				GUIStyle verticalScrollbar = skin.verticalScrollbar;
				GUIStyle verticalScrollbarThumb = skin.verticalScrollbarThumb;
				GUIStyle verticalScrollbarUpButton = skin.verticalScrollbarUpButton;
				GUIStyle verticalScrollbarDownButton = skin.verticalScrollbarDownButton;
				GUIStyle horizontalSlider = skin.horizontalSlider;
				GUIStyle horizontalSliderThumb = skin.horizontalSliderThumb;
				skin.verticalScrollbar = sScrollV;
				skin.verticalScrollbarThumb = sScrollThumbV;
				skin.verticalScrollbarUpButton = sNoBtn;
				skin.verticalScrollbarDownButton = sNoBtn;
				skin.horizontalSlider = sSliderH;
				skin.horizontalSliderThumb = sSliderKnob;
				try
				{
					DrawWindow(vw, vh);
					return;
				}
				finally
				{
					skin.verticalScrollbar = verticalScrollbar;
					skin.verticalScrollbarThumb = verticalScrollbarThumb;
					skin.verticalScrollbarUpButton = verticalScrollbarUpButton;
					skin.verticalScrollbarDownButton = verticalScrollbarDownButton;
					skin.horizontalSlider = horizontalSlider;
					skin.horizontalSliderThumb = horizontalSliderThumb;
				}
			}
		}
		finally
		{
			GUI.matrix = matrix;
		}
	}

	private static string FormatDist(float m)
	{
		if (!(m < 1000f))
		{
			return (m / 1000f).ToString("0.0") + " km";
		}
		return (Mathf.Round(m / 10f) * 10f).ToString("0") + " m";
	}

	private void DrawNameTags(float vw, float vh)
	{
		if ((!IsHost && !IsClient) || cfgNameTags == null || !cfgNameTags.Value)
		{
			return;
		}
		Camera main = Camera.main;
		if ((Object)(object)main == (Object)null)
		{
			return;
		}
		if (sTagName == null)
		{
			tTagBg = Rounded(new Color(0.1f, 0.07f, 0.04f, 0.74f), new Color(0.86f, 0.66f, 0.22f, 0.65f), 1, 9);
			sTagBox = Box9(tTagBg, 10, 0);
			sTagName = new GUIStyle
			{
				fontSize = 13,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3,
				clipping = (TextClipping)0
			};
			sTagName.normal.textColor = new Color(1f, 0.96f, 0.85f);
			sTagNameSmall = new GUIStyle(sTagName)
			{
				fontSize = 12
			};
			sTagDist = new GUIStyle(sTagName)
			{
				fontStyle = (FontStyle)0,
				fontSize = 12
			};
			sTagDist.normal.textColor = new Color(0.86f, 0.66f, 0.22f);
		}
		Transform val = GetMyBoatTransform() ?? GetMyPlayerTransform();
		Vector3 val2 = (((Object)(object)val != (Object)null) ? val.position : ((Component)main).transform.position);
		float num = Mathf.Max(500f, cfgNameTagDistance.Value);
		tagList.Clear();
		foreach (KeyValuePair<int, GhostBoat> ghost in ghosts)
		{
			GhostBoat value = ghost.Value;
			if (value == null)
			{
				continue;
			}
			bool flag = false;
			Vector3 val3;
			if (value.TryGetAvatarTagPos(out var p))
			{
				val3 = p - val2;
				if (val3.magnitude < 160f)
				{
					flag = true;
					goto IL_01ef;
				}
			}
			if (!value.TryGetTagPos(out p))
			{
				continue;
			}
			goto IL_01ef;
			IL_01ef:
			val3 = p - val2;
			float magnitude = val3.magnitude;
			if (magnitude > num || magnitude < (flag ? 3f : 20f))
			{
				continue;
			}
			Vector3 val4 = main.WorldToScreenPoint(p);
			if (!(val4.z <= 0f))
			{
				if (!playerNames.TryGetValue(ghost.Key, out var value2) || string.IsNullOrEmpty(value2))
				{
					value2 = "Player " + ghost.Key;
				}
				tagList.Add(new TagItem
				{
					Name = value2,
					D = magnitude,
					Sp = new Vector2(val4.x, val4.y),
					Id = ghost.Key,
					OnAvatar = flag
				});
			}
		}
		tagList.Sort(tagCmp);
		Color color = GUI.color;
		Rect val6 = default(Rect);
		for (int num2 = Mathf.Min(tagList.Count, 14) - 1; num2 >= 0; num2--)
		{
			TagItem tagItem = tagList[num2];
			float num3 = Mathf.Clamp01((num - tagItem.D) / (num * 0.35f));
			float num4 = (tagItem.OnAvatar ? Mathf.Lerp(1f, 0.8f, Mathf.Clamp01(tagItem.D / 160f)) : Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(tagItem.D / 1200f)));
			GUIStyle val5 = (tagItem.OnAvatar ? sTagNameSmall : sTagName);
			float x = val5.CalcSize(new GUIContent(tagItem.Name)).x;
			string text = (tagItem.OnAvatar ? null : FormatDist(tagItem.D));
			float num5 = ((text != null) ? sTagDist.CalcSize(new GUIContent(text)).x : 0f);
			float num6 = 18f + x + ((text != null) ? (10f + num5) : 0f) + 14f;
			float num7 = (tagItem.OnAvatar ? 22f : 26f);
			float num8 = tagItem.Sp.x / uiScale;
			float num9 = ((float)Screen.height - tagItem.Sp.y) / uiScale;
			Matrix4x4 matrix = GUI.matrix;
			GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(num8, num9, 0f), Quaternion.identity, new Vector3(num4, num4, 1f)) * Matrix4x4.TRS(new Vector3(0f - num8, 0f - num9, 0f), Quaternion.identity, Vector3.one);
			val6 = new Rect(num8 - num6 * 0.5f, num9 - num7 - 8f, num6, num7);
			GUI.color = new Color(1f, 1f, 1f, num3);
			GUI.Box(val6, GUIContent.none, sTagBox);
			Color val7 = ColorForId(tagItem.Id);
			GUI.color = new Color(val7.r, val7.g, val7.b, num3);
			GUI.DrawTexture(new Rect(val6.x + 8f, val6.y + num7 * 0.5f - 4f, 8f, 8f), (Texture)(object)tDot);
			GUI.color = new Color(1f, 1f, 1f, num3);
			GUI.Label(new Rect(val6.x + 22f, val6.y, x + 6f, num7), tagItem.Name, val5);
			if (text != null)
			{
				GUI.Label(new Rect(val6.x + 22f + x + 10f, val6.y, num5 + 6f, num7), text, sTagDist);
			}
			GUI.color = new Color(0.86f, 0.66f, 0.22f, num3 * 0.9f);
			GUI.DrawTexture(new Rect(num8 - 2.5f, num9 - 7f, 5f, 5f), (Texture)(object)tDot);
			GUI.matrix = matrix;
		}
		GUI.color = color;
	}

	private static string DistanceAndDirection(Vector3 fromReal, Vector3 toReal)
	{
		Vector3 val = toReal - fromReal;
		val.y = 0f;
		float magnitude = val.magnitude;
		if (magnitude < 15f)
		{
			return "nearby";
		}
		float num = Mathf.Atan2(val.x, val.z) * 57.29578f;
		if (num < 0f)
		{
			num += 360f;
		}
		string[] array = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
		return FormatDist(magnitude) + " " + array[Mathf.RoundToInt(num / 45f) % 8];
	}

	private void DrawHud(float vw)
	{
		if (cfgHideButton != null && cfgHideButton.Value)
		{
			return;
		}
		bool num = IsHost || IsClient;
		string text = ((IsClient && serverPeer != null) ? ("  |  " + serverPeer.Ping * 2 + " ms") : "");
		string text2 = (num ? ("ONLINE  " + TotalPlayers() + text + "   [F9]") : "Multiplayer  [F9]");
		Rect val = default(Rect);
		val = new Rect(vw - 240f - 16f, 14f, 240f, 32f);
		Color color = GUI.color;
		if (GUI.Button(val, text2, sHud))
		{
			SetMenuOpen(!showMenu);
		}
		if (num)
		{
			GUI.color = (Color)((ConnectionStateText() == "Connecting...") ? cGold : new Color(0.35f, 0.95f, 0.6f));
			GUI.DrawTexture(new Rect(val.x + 10f, val.y + 11f, 10f, 10f), (Texture)(object)tDot);
		}
		GUI.color = color;
		DrawFrameMeter(val);
	}

	private GUIStyle sToastText;

	private void DrawToasts(float vw)
	{
		float unscaledTime = Time.unscaledTime;
		float life = 4f;
		for (int i = toasts.Count - 1; i >= 0; i--)
		{
			if (unscaledTime - toasts[i].Born > life)
			{
				toasts.RemoveAt(i);
			}
		}
		if (toasts.Count == 0)
		{
			return;
		}
		float y = 56f;
		Color color = GUI.color;
		foreach (Toast toast in toasts)
		{
			float age = unscaledTime - toast.Born;
			float alpha = Mathf.Clamp01(Mathf.Min(age / 0.2f, (life - age) / 0.5f));
			float slide = (1f - Mathf.Clamp01(age / 0.2f)) * -14f;
			bool oneLine = sToast.wordWrap;
			sToast.wordWrap = false;
			Vector2 size = sToast.CalcSize(new GUIContent(toast.Text));
			sToast.wordWrap = oneLine;
			float w = Mathf.Clamp(size.x + 34f, 160f, Mathf.Min(560f, vw - 40f));
			float h = 38f;
			Rect rect = new Rect((vw - w) * 0.5f, y + slide, w, h);
			Color c = ((toast.Kind == ToastKind.Error) ? cBad : ((toast.Kind == ToastKind.Success) ? new Color(0.3f, 0.9f, 0.55f) : Color.white));
			GUI.color = new Color(c.r, c.g, c.b, alpha);
			GUI.Box(rect, toast.Text, sToast);
			y += h + 6f;
		}
		GUI.color = color;
	}

	private string ChatPrefix(ChatLine line)
	{
		return ((line.Channel == 1 && !chatOpen) ? "[Local] " : "") + line.Name + ": ";
	}

	private void DrawChat(float vw, float vh)
	{
		if (!IsHost && !IsClient)
		{
			return;
		}
		float num = Mathf.Min(520f, vw * 0.4f);
		float num2 = 20f;
		float unscaledTime = Time.unscaledTime;
		float num3 = Mathf.Max(3f, cfgChatFadeSeconds.Value);
		List<ChatLine> list = new List<ChatLine>();
		int num4 = chatLines.Count - 1;
		if (chatOpen)
		{
			chatUnread[chatTab] = 0;
		}
		while (num4 >= 0 && list.Count < (chatOpen ? 14 : 8))
		{
			if (chatOpen ? (chatLines[num4].System || chatLines[num4].Channel == chatTab) : (unscaledTime - chatLines[num4].Born < num3))
			{
				list.Insert(0, chatLines[num4]);
			}
			num4--;
		}
		float num5 = (chatOpen ? 34f : 0f);
		float num7 = vh - 40f;
		// Each line is as tall as its wrapped text
		float inner = num - 16f;
		List<float> heights = new List<float>(list.Count);
		List<float> prefixes = new List<float>(list.Count);
		float total = 0f;
		for (int i = 0; i < list.Count; i++)
		{
			ChatLine line = list[i];
			float prefix = (line.System ? 0f : Mathf.Min(sChatLine.CalcSize(new GUIContent(ChatPrefix(line))).x + 2f, inner * 0.5f));
			float height = Mathf.Max(num2, sChatLine.CalcHeight(new GUIContent(line.Text), inner - prefix) + 3f);
			prefixes.Add(prefix);
			heights.Add(height);
			total += height;
		}
		// Drop the oldest lines when the box would get too tall
		float maxHeight = Mathf.Max(120f, vh * 0.45f);
		while (list.Count > 1 && total > maxHeight)
		{
			total -= heights[0];
			list.RemoveAt(0);
			heights.RemoveAt(0);
			prefixes.RemoveAt(0);
		}
		float num6 = total + 10f;
		if (list.Count > 0)
		{
			Color color = GUI.color;
			GUI.color = new Color(1f, 1f, 1f, chatOpen ? 1f : 0.85f);
			GUI.Box(new Rect(18f, num7 - num5 - num6, num, num6), GUIContent.none, sChatBox);
			GUI.color = color;
		}
		if (chatOpen)
		{
			float num10 = num7 - num5 - num6 - 26f;
			DrawChatTab(new Rect(18f, num10, 92f, 24f), 0, "Global");
			DrawChatTab(new Rect(114f, num10, 92f, 24f), 1, "Local");
		}
		float num8 = num7 - num5 - num6 + 5f;
		for (int i = 0; i < list.Count; i++)
		{
			ChatLine item = list[i];
			float num9 = (chatOpen ? 1f : Mathf.Clamp01((num3 - (unscaledTime - item.Born)) / 1.5f));
			Rect val = new Rect(26f, num8, inner, heights[i]);
			Color color2 = GUI.color;
			if (item.System)
			{
				GUI.color = new Color(1f, 0.9f, 0.55f, num9);
				GUI.Label(val, item.Text, sChatLine);
			}
			else
			{
				Color val3 = Color.Lerp(item.NameColor, Color.white, 0.45f);
				GUI.color = new Color(val3.r, val3.g, val3.b, num9);
				GUI.Label(new Rect(val.x, val.y, prefixes[i], num2), ChatPrefix(item), sChatLine);
				GUI.color = new Color(1f, 1f, 1f, num9);
				GUI.Label(new Rect(val.x + prefixes[i], val.y, val.width - prefixes[i], val.height), item.Text, sChatLine);
			}
			GUI.color = color2;
			num8 += heights[i];
		}
		if (!chatOpen)
		{
			return;
		}
		Event current2 = Event.current;
		bool flag = Time.frameCount == chatOpenedFrame;
		if ((int)current2.type == 4 && !flag && ((int)current2.keyCode == 13 || (int)current2.keyCode == 271))
		{
			SubmitChat();
			current2.Use();
			return;
		}
		if ((int)current2.type == 4 && (int)current2.keyCode == 27)
		{
			SetChatOpen(open: false);
			current2.Use();
			return;
		}
		if ((int)current2.type == 4 && (int)current2.keyCode == 9)
		{
			chatTab = 1 - chatTab;
			chatUnread[chatTab] = 0;
			chatFocusPending = true;
			current2.Use();
			return;
		}
		Rect val4 = default(Rect);
		val4 = new Rect(18f, num7 - num5 + 2f, num, 30f);
		GUI.SetNextControlName("swmp_chat");
		chatInput = GUI.TextField(val4, chatInput, 200, sChatInput);
		if (chatFocusPending)
		{
			GUI.FocusControl("swmp_chat");
			if ((int)current2.type == 7)
			{
				chatFocusPending = false;
			}
		}
		if (string.IsNullOrEmpty(chatInput))
		{
			Color color3 = GUI.color;
			GUI.color = new Color(0.4f, 0.3f, 0.2f, 0.7f);
			GUI.Label(new Rect(val4.x + 8f, val4.y, val4.width, val4.height), "Type a message (" + ((chatTab == 0) ? "Global" : "Local") + ")...   Enter = send,  Tab = switch chat,  Esc = cancel", sLabel);
			GUI.color = color3;
		}
	}

	private void DrawWindow(float vw, float vh)
	{
		float num = 1f - Mathf.Pow(1f - menuAnim, 3f);
		float num2 = Mathf.Min(820f, vw - 40f);
		float num3 = Mathf.Min(620f, vh - 40f);
		Rect val = default(Rect);
		val = new Rect((vw - num2) * 0.5f, (vh - num3) * 0.5f + (1f - num) * 26f, num2, num3);
		Color color = GUI.color;
		GUI.color = new Color(0f, 0f, 0f, 0.35f * num);
		GUI.DrawTexture(new Rect(0f, 0f, vw, vh), (Texture)(object)Texture2D.whiteTexture);
		GUI.color = new Color(1f, 1f, 1f, num);
		GUI.Box(val, GUIContent.none, sWindow);
		GUILayout.BeginArea(new Rect(val.x + 22f, val.y + 18f, val.width - 44f, val.height - 36f));
		try
		{
			if (!cfgDisclaimerSeen.Value)
			{
				DrawDisclaimerPanel(val.width - 44f);
				GUI.color = color;
				return;
			}
			DrawHeader();
			Separator();
			GUILayout.Space(6f);
			DrawTabs(val.width - 44f);
			GUILayout.Space(8f);
			if (activeTab == 0)
			{
				DrawServersTab();
			}
			else if (activeTab == 1)
			{
				DrawDirectTab();
			}
			else if (activeTab == 2)
			{
				DrawPlayersTab();
			}
			else if (activeTab == 3)
			{
				DrawSettingsTab();
			}
			else
			{
				DrawAvatarTab();
			}
		}
		catch (Exception ex)
		{
			if ((int)Event.current.type == 7)
			{
				GUILayout.Label("UI error: " + ex.Message, sChipBad, Array.Empty<GUILayoutOption>());
			}
		}
		finally
		{
			GUILayout.EndArea();
		}
		GUI.color = color;
	}

	private GUIStyle sDisclaimer;

	private void DrawDisclaimerPanel(float width)
	{
		if (sDisclaimer == null)
		{
			sDisclaimer = new GUIStyle(sLabel);
			sDisclaimer.wordWrap = true;
			sDisclaimer.fontSize = 15;
		}
		GUILayoutOption[] array = (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(width) };
		GUILayout.Space(10f);
		GUILayout.Label("WELCOME TO SAILWIND \"MMO\"", sTitle, Array.Empty<GUILayoutOption>());
		GUILayout.Label("Early development build - please read", sBold, Array.Empty<GUILayoutOption>());
		GUILayout.Space(14f);
		GUILayout.Label("This mod is still under active development. It can be unstable and may have bugs, such as connection drops, players or boats not showing up, sails or weather out of sync, and other problems.", sDisclaimer, array);
		GUILayout.Space(10f);
		GUILayout.Label("- Back up your save files before playing online.", sDisclaimer, array);
		GUILayout.Label("- Not everything is synchronized yet. For example, NPC boats are hidden while you are connected to a server.", sDisclaimer, array);
		GUILayout.Label("- Found a bug? Press F11 to save a log file (BepInEx/SailwindMP_dump.txt) right after it happens. Post it, together with BepInEx/LogOutput.log, in the mod's post on the official Sailwind Discord server.", sDisclaimer, array);
		GUILayout.Label("- The mod is still in development and can show bugs and be unstable. Thanks for testing!", sDisclaimer, array);
		GUILayout.Label("- Servers check that you own Sailwind on Steam. Your Steam ID and display name are shared with the server you join.", sDisclaimer, array);
		GUILayout.Space(18f);
		if (Btn("I understand", 180f, 36f))
		{
			cfgDisclaimerSeen.Value = true;
			((BaseUnityPlugin)this).Config.Save();
			SetMenuOpen(open: false);
		}
	}

	private void DrawHeader()
	{
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.Label("SAILWIND \"MMO\"", sTitle, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(34f) });
		GUILayout.Label("v" + ModVersion, sSmall, (GUILayoutOption[])(object)new GUILayoutOption[2] { GUILayout.Height(34f), GUILayout.Width(64f) });
		GUILayout.FlexibleSpace();
		Dot((LocalSteamId64 != 0) ? cGood : cBad);
		GUILayout.Label((LocalSteamId64 != 0) ? "Steam verified" : "Steam not detected", (LocalSteamId64 != 0) ? sChip : sChipBad, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(30f) });
		GUILayout.Space(12f);
		Dot((Color)((IsHost || IsClient) ? cGood : new Color(0.5f, 0.4f, 0.3f)));
		GUILayout.Label(ConnectionStateText(), sBold, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(30f) });
		GUILayout.Space(14f);
		if (Btn("Close", 84f, 28f))
		{
			SetMenuOpen(open: false);
		}
		GUILayout.EndHorizontal();
		if (!string.IsNullOrEmpty(lastDisconnectReason))
		{
			GUILayout.Label(lastDisconnectReason, sChipBad, Array.Empty<GUILayoutOption>());
		}
	}

	private void DrawTabs(float width)
	{
		string[] array = new string[5]
		{
			"Servers",
			"Direct / Host",
			"Players (" + TotalPlayers() + ")",
			"Settings",
			"Character"
		};
		float num = width / (float)array.Length;
		Rect rect = GUILayoutUtility.GetRect(width, 34f);
		for (int i = 0; i < array.Length; i++)
		{
			if (GUI.Button(new Rect(rect.x + (float)i * num, rect.y, num, 32f), array[i], (i == activeTab) ? sTabActive : sTab))
			{
				activeTab = i;
				if (i == 0)
				{
					QueryVisibleServers();
				}
			}
		}
		float num2 = rect.x + (float)activeTab * num;
		tabAnimX = (Mathf.Approximately(tabAnimX, 0f) ? num2 : Mathf.Lerp(tabAnimX, num2, Mathf.Clamp01(Time.unscaledDeltaTime * 14f)));
		GUI.DrawTexture(new Rect(tabAnimX + 14f, rect.y + 31f, num - 28f, 3f), (Texture)(object)tLine);
		Color color = GUI.color;
		GUI.color = cGold;
		GUI.DrawTexture(new Rect(tabAnimX + 14f, rect.y + 30f, num - 28f, 4f), (Texture)(object)Texture2D.whiteTexture);
		GUI.color = color;
	}

	private void DrawServersTab()
	{
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		if (Btn("Refresh", 100f))
		{
			RefreshAllServers();
		}
		GUILayout.Space(6f);
		if (Btn(showAddForm ? "Cancel" : "+ Add server", 130f))
		{
			showAddForm = !showAddForm;
		}
		GUILayout.FlexibleSpace();
		if (selectedServerIndex > 0 && selectedServerIndex < serverList.Count && !serverList[selectedServerIndex].IsPublic && Btn("Remove", 90f, 30f, sBtnDanger))
		{
			serverList.RemoveAt(selectedServerIndex);
			selectedServerIndex = -1;
			SaveServersToDisk();
		}
		GUILayout.EndHorizontal();
		if (showAddForm)
		{
			GUILayout.Space(6f);
			GUILayout.BeginVertical(sCard, Array.Empty<GUILayoutOption>());
			GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
			RowLabel("Name", 46f);
			newServerName = GUILayout.TextField(newServerName, 32, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
			{
				GUILayout.Width(170f),
				GUILayout.Height(28f)
			});
			GUILayout.Space(8f);
			RowLabel("IP / host", 64f);
			newServerIp = GUILayout.TextField(newServerIp, 48, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
			{
				GUILayout.Width(160f),
				GUILayout.Height(28f)
			});
			GUILayout.Space(8f);
			RowLabel("Port", 34f);
			newServerPortStr = GUILayout.TextField(newServerPortStr, 6, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
			{
				GUILayout.Width(64f),
				GUILayout.Height(28f)
			});
			GUILayout.Space(8f);
			if (Btn("Save", 70f, 28f, sBtnPrimary) && !string.IsNullOrWhiteSpace(newServerIp))
			{
				int.TryParse(newServerPortStr, out var result);
				if (result <= 0 || result > 65535)
				{
					result = 7777;
				}
				serverList.Add(new ServerEntry
				{
					Name = (string.IsNullOrWhiteSpace(newServerName) ? newServerIp.Trim() : newServerName.Trim()),
					Ip = newServerIp.Trim(),
					Port = result
				});
				SaveServersToDisk();
				showAddForm = false;
				QueryVisibleServers();
			}
			GUILayout.EndHorizontal();
			GUILayout.EndVertical();
		}
		GUILayout.Space(8f);
		// Column titles use the same x positions as the rows below, so they stay aligned
		Rect header = GUILayoutUtility.GetRect(10f, 24f, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.ExpandWidth(true) });
		GUI.Label(new Rect(header.x + 30f, header.y, 245f, header.height), "Server", sSub);
		GUI.Label(new Rect(header.x + 282f, header.y, 190f, header.height), "Address", sSub);
		GUI.Label(new Rect(header.x + 474f, header.y, 80f, header.height), "Players", sSub);
		GUI.Label(new Rect(header.x + 556f, header.y, 104f, header.height), "Ping", sSub);
		GUI.Label(new Rect(header.x + 672f, header.y, 100f, header.height), "Version", sSub);
		Separator();
		float num = (showAddForm ? 190f : 270f);
		serverScrollPos = GUILayout.BeginScrollView(serverScrollPos, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(num) });
		hoveredRow = -1;
		for (int i = 0; i < serverList.Count; i++)
		{
			ServerEntry serverEntry = serverList[i];
			Rect rect = GUILayoutUtility.GetRect(10f, 34f, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.ExpandWidth(true) });
			bool flag = rect.Contains(Event.current.mousePosition);
			bool flag2 = i == selectedServerIndex;
			GUI.DrawTexture(rect, (Texture)(object)(flag2 ? tRowSel : (flag ? tRowHover : ((i % 2 == 0) ? tRowA : tRowB))));
			Color color = GUI.color;
			GUI.color = (serverEntry.Online ? cGood : cBad);
			GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 11f, 12f, 12f), (Texture)(object)tDot);
			GUI.color = color;
			GUI.Label(new Rect(rect.x + 30f, rect.y, 245f, rect.height), serverEntry.Name, sBold);
			GUI.Label(new Rect(rect.x + 282f, rect.y, 190f, rect.height), serverEntry.Ip + ":" + serverEntry.Port, sLabel);
			GUI.Label(new Rect(rect.x + 474f, rect.y, 80f, rect.height), (serverEntry.Players >= 0) ? (serverEntry.Players + "/" + serverEntry.MaxPlayers) : "-", sLabel);
			SignalBars(new Rect(rect.x + 556f, rect.y + 7f, 24f, 20f), serverEntry.PingMs, serverEntry.Online);
			GUI.Label(new Rect(rect.x + 586f, rect.y, 82f, rect.height), serverEntry.Online ? (serverEntry.PingMs + " ms") : serverEntry.Status, serverEntry.Online ? sLabel : sSmall);
			if (serverEntry.Online && serverEntry.Protocol > 0)
			{
				if (sCompatible == null)
				{
					sCompatible = new GUIStyle(sBold);
					sCompatible.normal.textColor = cGood;
					sCompatible.hover.textColor = cGood;
					sIncompatible = new GUIStyle(sBold);
					sIncompatible.normal.textColor = cBad;
					sIncompatible.hover.textColor = cBad;
				}
				GUI.Label(new Rect(rect.x + 672f, rect.y, 100f, rect.height), CompatibilityLabel(serverEntry), IsCompatible(serverEntry) ? sCompatible : sIncompatible);
			}
			if ((int)Event.current.type == 0 && flag)
			{
				selectedServerIndex = i;
				if (Event.current.clickCount == 2)
				{
					ConnectToEntry(serverEntry);
				}
				Event.current.Use();
			}
		}
		if (serverList.Count == 0)
		{
			GUILayout.Label("No servers yet. Use \"+ Add server\" or the Direct / Host tab.", sSmall, Array.Empty<GUILayoutOption>());
		}
		GUILayout.EndScrollView();
		GUILayout.Space(8f);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.FlexibleSpace();
		GUI.enabled = selectedServerIndex >= 0 && selectedServerIndex < serverList.Count && LocalSteamId64 != 0 && IsCompatible(serverList[selectedServerIndex]);
		if (Btn("Join server", 150f, 34f, sBtnPrimary))
		{
			ConnectToEntry(serverList[selectedServerIndex]);
		}
		GUI.enabled = true;
		GUILayout.EndHorizontal();
		if (!string.IsNullOrEmpty(publicStatusMsg))
		{
			GUILayout.Label(publicStatusMsg, sSmall, Array.Empty<GUILayoutOption>());
		}
		if (LocalSteamId64 == 0L)
		{
			GUILayout.Label("Joining requires Steam. Launch the game through Steam.", sChipBad, Array.Empty<GUILayoutOption>());
		}
	}

	private bool rosterReceived;


	private GUIStyle sCompatible;

	private GUIStyle sIncompatible;

	// Unknown (not answered yet) counts as compatible; the server still checks when you connect
	private static bool IsCompatible(ServerEntry s)
	{
		return s.Protocol <= 0 || s.Protocol == ProtocolVersion;
	}

	private static string CompatibilityLabel(ServerEntry s)
	{
		if (s.Protocol == ProtocolVersion)
		{
			return "Compatible";
		}
		return (s.Protocol > ProtocolVersion) ? "Update mod" : "Old server";
	}

	private void ConnectToEntry(ServerEntry s)
	{
		if (s != null && !IsCompatible(s))
		{
			PushToast((s.Protocol > ProtocolVersion) ? "This server needs a newer version of the mod." : "This server runs an older, incompatible version.", ToastKind.Info);
			return;
		}
		if (s != null && IsSaveLoaded())
		{
			cfgHostIp.Value = s.Ip;
			cfgPort.Value = s.Port;
			CancelReconnect();
			StartNet(host: false);
			SetMenuOpen(open: false);
		}
	}

	private void DrawDirectTab()
	{
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.BeginVertical(sCard, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(380f) });
		GUILayout.Label("Join by IP", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Label("Works on LAN and over VPNs such as Radmin VPN, Hamachi or ZeroTier.", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.Space(6f);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("IP / host", 70f);
		cfgHostIp.Value = GUILayout.TextField(cfgHostIp.Value, 64, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(200f),
			GUILayout.Height(28f)
		});
		GUILayout.EndHorizontal();
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Port (UDP)", 70f);
		if (int.TryParse(GUILayout.TextField(cfgPort.Value.ToString(), 5, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(80f),
			GUILayout.Height(28f)
		}), out var result) && result > 0 && result <= 65535)
		{
			cfgPort.Value = result;
		}
		GUILayout.EndHorizontal();
		GUILayout.Space(8f);
		GUI.enabled = LocalSteamId64 != 0 && !IsHost && !IsClient;
		if (GUILayout.Button("Join", sBtnPrimary, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(36f) }))
		{
			CancelReconnect();
			StartNet(host: false);
			SetMenuOpen(open: false);
		}
		GUI.enabled = true;
		GUILayout.EndVertical();
		GUILayout.Space(16f);
		GUILayout.BeginVertical(sCard, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.ExpandWidth(true) });
		GUILayout.Label("Host from my game", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Label("Friends connect to your IP and port. Open the UDP port on your router, or use a VPN.", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.Space(6f);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Max players", 90f);
		if (int.TryParse(GUILayout.TextField(cfgMaxPlayers.Value.ToString(), 3, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(60f),
			GUILayout.Height(28f)
		}), out var result2) && result2 >= 2 && result2 <= 128)
		{
			cfgMaxPlayers.Value = result2;
		}
		GUILayout.EndHorizontal();
		GUILayout.Space(8f);
		GUILayout.Label("Hosting from the game menu is disabled: only the dedicated server can verify every player's Steam ownership. Run the dedicated server (see README) and join it by IP.", sSmall, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(420f) });
		GUILayout.Space(6f);
		if (Btn("Copy my address", 170f, 28f))
		{
			CopyBestAddress();
		}
		GUILayout.EndVertical();
		GUILayout.EndHorizontal();
		GUILayout.Space(8f);
		if (LocalSteamId64 != 0)
		{
			GUILayout.Label("Your SteamID64: " + LocalSteamId64 + "   (put it in server.txt / admin list to become admin)", sSmall, Array.Empty<GUILayoutOption>());
		}
		else
		{
			GUILayout.Label("Steam is required to host or join any server. Launch the game through Steam.", sChipBad, Array.Empty<GUILayoutOption>());
		}
		if (IsHost || IsClient)
		{
			GUILayout.Space(6f);
			if (Btn("Disconnect", 130f, 32f, sBtnDanger))
			{
				CancelReconnect();
				StopNet();
			}
		}
	}

	private void DrawPlayersTab()
	{
		if (Time.unscaledTime >= nextArchRescan)
		{
			nextArchRescan = Time.unscaledTime + 30f;
			archipelagosScanned = false;
		}
		ScanWorldArchipelagos();
		List<string> list = KnownArchipelagoLabels();
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (string item in list)
		{
			dictionary[item] = 0;
		}
		dictionary["Open Sea"] = 0;
		List<(int, string, string, bool, int)> list2 = new List<(int, string, string, bool, int)>();
		string localPlayerArchipelago = GetLocalPlayerArchipelago();
		if (!dictionary.ContainsKey(localPlayerArchipelago))
		{
			dictionary[localPlayerArchipelago] = 0;
		}
		dictionary[localPlayerArchipelago]++;
		GetMyBoatTransform();
		list2.Add((myId, cfgName.Value + " (you)", localPlayerArchipelago, true, (IsClient && serverPeer != null) ? serverPeer.Ping * 2 : ((!IsHost) ? (-1) : 0)));
		if (IsHost || IsClient)
		{
			foreach (KeyValuePair<int, string> playerName in playerNames)
			{
				if (playerName.Key != myId)
				{
					string text = "Open Sea";
					if (ghosts.TryGetValue(playerName.Key, out var value) && value != null && value.HasPosition)
					{
						text = GetArchipelagoForRealPos(value.LastRealPosition);
					}
					if (!playerPings.TryGetValue(playerName.Key, out var value2))
					{
						value2 = -1;
					}
					if (!dictionary.ContainsKey(text))
					{
						dictionary[text] = 0;
					}
					dictionary[text]++;
					list2.Add((playerName.Key, string.IsNullOrEmpty(playerName.Value) ? ("Player " + playerName.Key) : playerName.Value, text, false, value2));
				}
			}
		}
		playersScroll = GUILayout.BeginScrollView(playersScroll, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(440f) });
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.Label("Players per archipelago", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.FlexibleSpace();
		bool flag = Switch("Hide counts", cfgHideArchCounts.Value, 150f);
		if (flag != cfgHideArchCounts.Value)
		{
			cfgHideArchCounts.Value = flag;
		}
		GUILayout.EndHorizontal();
		for (int i = 0; i < list.Count; i++)
		{
			if (i % 4 == 0)
			{
				GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
			}
			RegionCard(list[i], dictionary[list[i]], string.Equals(localPlayerArchipelago, list[i], StringComparison.OrdinalIgnoreCase));
			if (i % 4 == 3 || i == list.Count - 1)
			{
				GUILayout.FlexibleSpace();
				GUILayout.EndHorizontal();
			}
		}
		if (!cfgHideArchCounts.Value && dictionary["Open Sea"] > 0)
		{
			GUILayout.Label("Open sea / crossing: " + dictionary["Open Sea"], sBold, Array.Empty<GUILayoutOption>());
		}
		GUILayout.Space(8f);
		bool flag2 = IsHost || (IsClient && IsAdmin);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		GUILayout.Space(22f);
		GUILayout.Label("Player", sSub, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(184f) });
		GUILayout.Label("Region", sSub, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Width(154f) });
		GUILayout.Label("Ping", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.EndHorizontal();
		Separator();
		regionScrollPos = GUILayout.BeginScrollView(regionScrollPos, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(190f) });
		for (int j = 0; j < list2.Count; j++)
		{
			(int, string, string, bool, int) tuple = list2[j];
			Rect rect = GUILayoutUtility.GetRect(10f, 34f, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.ExpandWidth(true) });
			GUI.DrawTexture(rect, (Texture)(object)(tuple.Item4 ? tRowSel : ((j % 2 == 0) ? tRowA : tRowB)));
			Color color = GUI.color;
			GUI.color = ColorForId(tuple.Item1);
			GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 10f, 14f, 14f), (Texture)(object)tDot);
			GUI.color = color;
			GUI.Label(new Rect(rect.x + 28f, rect.y, 176f, rect.height), tuple.Item2, sBold);
			GUI.Label(new Rect(rect.x + 206f, rect.y, 150f, rect.height), tuple.Item3, sLabel);
			if (tuple.Item5 >= 0)
			{
				SignalBars(new Rect(rect.x + 360f, rect.y + 9f, 24f, 20f), tuple.Item5, online: true);
				GUI.Label(new Rect(rect.x + 390f, rect.y, 100f, rect.height), tuple.Item5 + " ms", sLabel);
			}
			else
			{
				GUI.Label(new Rect(rect.x + 360f, rect.y, 100f, rect.height), "-", sSmall);
			}
			if (flag2 && !tuple.Item4 && tuple.Item1 > 0 && GUI.Button(new Rect(rect.xMax - 70f, rect.y + 4f, 62f, 26f), "Kick", sBtnDanger))
			{
				SendAdminCommand("/kick " + tuple.Item2);
			}
		}
		GUILayout.EndScrollView();
		if (IsClient && IsAdmin)
		{
			GUILayout.Space(6f);
			GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
			RowLabel("Admin command", 120f);
			adminCmdInput = GUILayout.TextField(adminCmdInput, 120, sInput, (GUILayoutOption[])(object)new GUILayoutOption[2]
			{
				GUILayout.Width(330f),
				GUILayout.Height(28f)
			});
			if (Btn("Send", 80f, 28f))
			{
				SendAdminCommand(adminCmdInput);
			}
			GUILayout.EndHorizontal();
		}
		if (!IsHost && !IsClient)
		{
			GUILayout.Label("Join or host a session to see other players in real time.", sChipBad, Array.Empty<GUILayoutOption>());
		}
		GUILayout.EndScrollView();
	}

	private void RegionCard(string title, int count, bool here)
	{
		GUILayout.BeginVertical(sCard, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Height(62f),
			GUILayout.Width(176f)
		});
		GUILayout.Label(title, sBold, Array.Empty<GUILayoutOption>());
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		if (cfgHideArchCounts.Value)
		{
			GUILayout.Label("hidden", sSmall, Array.Empty<GUILayoutOption>());
		}
		else
		{
			GUILayout.Label((count == 1) ? "1 player" : (count + " players"), (count > 0) ? sChip : sSmall, Array.Empty<GUILayoutOption>());
		}
		if (here)
		{
			GUILayout.FlexibleSpace();
			GUILayout.Label("you are here", sSmall, Array.Empty<GUILayoutOption>());
		}
		GUILayout.EndHorizontal();
		GUILayout.EndVertical();
	}

	private void DrawSettingsTab()
	{
		settingsScroll = GUILayout.BeginScrollView(settingsScroll, (GUILayoutOption[])(object)new GUILayoutOption[1] { GUILayout.Height(400f) });
		GUILayout.Label("Profile", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		GUILayout.Label("Your name: " + cfgName.Value + "  (taken from your Steam account)", sBold, Array.Empty<GUILayoutOption>());
		GUILayout.Label("The nickname is always your Steam name and cannot be changed here.", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.Space(10f);
		GUILayout.Label("Chat", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Open chat key", 120f);
		if (rebindChatKey && (int)Event.current.type == 4 && (int)Event.current.keyCode != 0)
		{
			if ((int)Event.current.keyCode != 27)
			{
				cfgChatKey.Value = Event.current.keyCode;
			}
			rebindChatKey = false;
			Event.current.Use();
		}
		if (Btn(rebindChatKey ? "Press a key..." : ((object)cfgChatKey.Value).ToString(), 150f, 28f))
		{
			rebindChatKey = !rebindChatKey;
		}
		GUILayout.EndHorizontal();
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Message fade (s)", 120f);
		cfgChatFadeSeconds.Value = Mathf.Round(CenteredSlider(cfgChatFadeSeconds.Value, 4f, 40f, 220f));
		GUILayout.Label(cfgChatFadeSeconds.Value.ToString("0") + " s", sSmall, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(50f),
			GUILayout.Height(34f)
		});
		GUILayout.EndHorizontal();
		GUILayout.Label("Commands: /mute <name>, /unmute <name>, /kick <name>, /help", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.Space(10f);
		GUILayout.Label("Gameplay", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		bool hideBtn = Switch("Hide the Multiplayer button on screen (F9 still opens the menu)", cfgHideButton.Value);
		if (hideBtn != cfgHideButton.Value)
		{
			cfgHideButton.Value = hideBtn;
		}
		bool flag = Switch("Show name tags above other boats", cfgNameTags.Value);
		if (flag != cfgNameTags.Value)
		{
			cfgNameTags.Value = flag;
		}
		flag = Switch("Show lantern light on other boats", cfgGhostLamps.Value);
		if (flag != cfgGhostLamps.Value)
		{
			cfgGhostLamps.Value = flag;
			GhostBoat.LampsEnabled = flag;
		}
		flag = Switch("Hide player counts per archipelago", cfgHideArchCounts.Value);
		if (flag != cfgHideArchCounts.Value)
		{
			cfgHideArchCounts.Value = flag;
		}
		flag = Switch("Auto-reconnect if the connection drops", cfgAutoReconnect.Value);
		if (flag != cfgAutoReconnect.Value)
		{
			cfgAutoReconnect.Value = flag;
		}
		GUILayout.Space(10f);
		GUILayout.Label("Rendering", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Render distance", 120f);
		float num = CenteredSlider(cfgRenderDistance.Value, 500f, 10000f, 220f);
		cfgRenderDistance.Value = Mathf.Round(num / 100f) * 100f;
		RenderDistance = Mathf.Max(500f, cfgRenderDistance.Value);
		GUILayout.Label(cfgRenderDistance.Value.ToString("0") + " m", sSmall, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(70f),
			GUILayout.Height(34f)
		});
		GUILayout.EndHorizontal();
		GUILayout.BeginHorizontal(Array.Empty<GUILayoutOption>());
		RowLabel("Max boats loaded", 120f);
		float num2 = CenteredSlider(cfgMaxLoadedBoats.Value, 0f, 64f, 220f);
		cfgMaxLoadedBoats.Value = Mathf.RoundToInt(num2);
		MaxLoadedBoats = Mathf.Max(0, cfgMaxLoadedBoats.Value);
		GUILayout.Label((cfgMaxLoadedBoats.Value == 0) ? "no limit" : cfgMaxLoadedBoats.Value.ToString("0"), sSmall, (GUILayoutOption[])(object)new GUILayoutOption[2]
		{
			GUILayout.Width(70f),
			GUILayout.Height(34f)
		});
		GUILayout.EndHorizontal();
		GUILayout.Label("Closest boats are loaded first. Lower = more FPS with many players.", sSmall, Array.Empty<GUILayoutOption>());
		GUILayout.Space(10f);
		GUILayout.Label("Diagnostics", sSub, Array.Empty<GUILayoutOption>());
		GUILayout.Space(3f);
		GUILayout.Label("Found a bug? Press F11 (or the button below) to save BepInEx/SailwindMP_dump.txt, then post it with BepInEx/LogOutput.log in the mod's post on the official Sailwind Discord server. F10 saves the weather details (BepInEx/SailwindMP_weather.txt). The mod is still in development and may be unstable.", sSmall, Array.Empty<GUILayoutOption>());
		if (Btn("Save log now (F11)", 200f, 30f))
		{
			DumpAll();
			PushToast("Log saved: BepInEx/SailwindMP_dump.txt", ToastKind.Success);
		}
		GUILayout.EndScrollView();
	}

	internal bool IsSaveLoaded()
	{
		return GameState.playing;
	}

	internal int TotalPlayers()
	{
		if (!IsHost && !IsClient)
		{
			return 1;
		}
		int num = 1;
		foreach (int key in playerNames.Keys)
		{
			if (key != myId)
			{
				num++;
			}
		}
		return num;
	}

	private void SetMenuOpen(bool open)
	{
		if (showMenu == open)
		{
			IsMenuOpen = open;
			return;
		}
		showMenu = open;
		IsMenuOpen = open;
		try
		{
			MouseLook.ToggleMouseLookAndCursor(!open);
		}
		catch
		{
			Cursor.visible = open;
			Cursor.lockState = (open ? CursorLockMode.None : CursorLockMode.Locked);
		}
		if (open)
		{
			nextPublicRefresh = 0f;
			QueryVisibleServers();
		}
	}

	private void InitMenuSystem()
	{
		LoadRegionAliases();
		LoadServersFromDisk();
		SetupPingNet();
		RefreshAllServers();
	}

	private void ShutdownMenuSystem()
	{
		IsMenuOpen = false;
		if (pingNet != null)
		{
			try
			{
				pingNet.Stop();
			}
			catch
			{
			}
			pingNet = null;
		}
	}

	private void LoadRegionAliases()
	{
		regionAliases.Clear();
		try
		{
			if (!File.Exists(RegionAliasPath))
			{
				File.WriteAllText(RegionAliasPath, "# Sailwind \"MMO\": archipelago names for the menu (Players tab).\r\n# Format: word|Display name   (the word is searched, case-insensitive, in the Region/Port object name)\r\n# Modded regions show up on their own by object name; use this file only to rename or group them.\r\n# Example:\r\n# coral reef|Coral Reef Islands\r\n", Encoding.UTF8);
				return;
			}
			string[] array = File.ReadAllLines(RegionAliasPath, Encoding.UTF8);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length != 0 && !text.StartsWith("#"))
				{
					int num = text.IndexOf('|');
					if (num > 0 && num < text.Length - 1)
					{
						regionAliases.Add(new KeyValuePair<string, string>(text.Substring(0, num).Trim().ToLowerInvariant(), text.Substring(num + 1).Trim()));
					}
				}
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Region aliases: " + ex.Message));
		}
	}

	private static string CleanRegionName(string raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return "";
		}
		string text = raw.Replace("(Clone)", "").Replace('_', ' ').Trim();
		int num = text.LastIndexOf('(');
		if (num > 0 && text.EndsWith(")"))
		{
			text = text.Substring(0, num).Trim();
		}
		while (text.Length > 0 && char.IsDigit(text[text.Length - 1]))
		{
			text = text.Substring(0, text.Length - 1).Trim();
		}
		string text2 = text.ToLowerInvariant();
		if (text2.StartsWith("region "))
		{
			text = text.Substring(7).Trim();
			text2 = text.ToLowerInvariant();
		}
		if (text2.Length >= 3)
		{
			switch (text2)
			{
			case "region":
			case "regions":
			case "ocean":
			case "sea":
			case "water":
			case "world":
				break;
			default:
			{
				string[] array = new string[12]
				{
					"blender", "test", "debug", "dummy", "temp", "default", "untitled", "new region", "cube", "plane",
					"sphere", "empty"
				};
				for (int i = 0; i < array.Length; i++)
				{
					if (text2.Contains(array[i]))
					{
						return "";
					}
				}
				string[] array2 = text.Split(new char[1] { ' ' });
				for (int j = 0; j < array2.Length; j++)
				{
					if (array2[j].Length > 0)
					{
						array2[j] = char.ToUpperInvariant(array2[j][0]) + array2[j].Substring(1);
					}
				}
				return string.Join(" ", array2);
			}
			}
		}
		return "";
	}

	private List<string> KnownArchipelagoLabels()
	{
		List<string> list = new List<string>();
		for (int i = 0; i < knownArchipelagos.Count; i++)
		{
			string label = knownArchipelagos[i].Label;
			bool flag = false;
			for (int j = 0; j < list.Count; j++)
			{
				if (string.Equals(list[j], label, StringComparison.OrdinalIgnoreCase))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				list.Add(label);
			}
		}
		if (list.Count == 0)
		{
			list.Add("Al'Ankh");
			list.Add("Emerald Archipelago");
			list.Add("Aestrin");
			list.Add("Fire Fish Lagoon");
		}
		list.Sort(StringComparer.OrdinalIgnoreCase);
		if (list.Count > 24)
		{
			list.RemoveRange(24, list.Count - 24);
		}
		return list;
	}

	private static string FormatArchipelagoName(string raw, bool allowRaw = false)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return "";
		}
		string text = raw.Trim().ToLowerInvariant();
		if ((Object)(object)Instance != (Object)null)
		{
			foreach (KeyValuePair<string, string> regionAlias in Instance.regionAliases)
			{
				if (text.Contains(regionAlias.Key))
				{
					return regionAlias.Value;
				}
			}
		}
		string text2 = FormatBuiltinArchipelago(text);
		if (text2.Length > 0 || !allowRaw)
		{
			return text2;
		}
		return CleanRegionName(raw);
	}

	private static string FormatBuiltinArchipelago(string low)
	{
		if (low.Contains("al'ankh") || low.Contains("alankh") || low.Contains("al ankh") || low.Contains("neverdin") || low.Contains("gold rock") || low.Contains("goldrock") || low.Contains("alchemist") || low.Contains("albion") || low.Contains("oasis") || low.Contains("lion") || low.Contains("eleann") || low.Contains("saffron") || low.Contains("mirage") || low.Contains("desert"))
		{
			return "Al'Ankh";
		}
		if (low.Contains("emerald") || low.Contains("dragon") || low.Contains("sanctuary") || low.Contains("sage") || low.Contains("serpent") || low.Contains("crab") || low.Contains("new port") || low.Contains("newport") || low.Contains("turtle"))
		{
			return "Emerald Archipelago";
		}
		if (low.Contains("aestrin") || low.Contains("medi") || low.Contains("fort") || low.Contains("sunspire") || low.Contains("eastwind") || low.Contains("siren") || low.Contains("oracle") || low.Contains("mount malefic") || low.Contains("malefic"))
		{
			return "Aestrin";
		}
		if (low.Contains("fire fish") || low.Contains("firefish") || low.Contains("lagoon") || low.Contains("chronos") || low.Contains("happy bay") || low.Contains("happybay") || low.Contains("kicia") || low.Contains("senna") || low.Contains("oni"))
		{
			return "Fire Fish Lagoon";
		}
		return "";
	}

	private void ScanWorldArchipelagos()
	{
		if (archipelagosScanned && knownArchipelagos.Count > 0)
		{
			return;
		}
		try
		{
			knownArchipelagos.Clear();
			Region[] array = Object.FindObjectsOfType<Region>();
			if (array != null)
			{
				foreach (Region val in array)
				{
					if (!((Object)(object)val == (Object)null))
					{
						string text = FormatArchipelagoName(((Object)((Component)val).gameObject).name, allowRaw: true);
						if (!string.IsNullOrEmpty(text))
						{
							knownArchipelagos.Add(new ArchipelagoZone
							{
								Label = text,
								CenterReal = ToReal(((Component)val).transform.position),
								Radius = 15000f
							});
						}
					}
				}
			}
			Port[] array2 = Object.FindObjectsOfType<Port>();
			if (array2 != null)
			{
				foreach (Port val2 in array2)
				{
					if (!((Object)(object)val2 == (Object)null))
					{
						string text2 = FormatArchipelagoName(((Object)((Component)val2).gameObject).name);
						if (string.IsNullOrEmpty(text2) && (Object)(object)((Component)val2).transform.parent != (Object)null)
						{
							text2 = FormatArchipelagoName(((Object)((Component)val2).transform.parent).name);
						}
						if (!string.IsNullOrEmpty(text2))
						{
							knownArchipelagos.Add(new ArchipelagoZone
							{
								Label = text2,
								CenterReal = ToReal(((Component)val2).transform.position),
								Radius = 9000f
							});
						}
					}
				}
			}
			if (knownArchipelagos.Count > 0)
			{
				archipelagosScanned = true;
			}
		}
		catch
		{
		}
	}

	private string GetWeatherRegionKey()
	{
		try
		{
			Component val = SF<Component>(typeof(RegionBlender), "instance");
			if ((Object)(object)val != (Object)null)
			{
				Component val2 = F<Component>(val, "currentTargetRegion");
				if ((Object)(object)val2 != (Object)null)
				{
					string text = FormatArchipelagoName(((Object)val2.gameObject).name, allowRaw: true);
					if (!string.IsNullOrEmpty(text))
					{
						return text;
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			Transform val3 = GetMyBoatTransform() ?? GetMyPlayerTransform();
			if ((Object)(object)val3 != (Object)null)
			{
				ScanWorldArchipelagos();
				if (knownArchipelagos.Count > 0)
				{
					Vector3 val4 = ToReal(val3.position);
					string text2 = null;
					float num = float.MaxValue;
					for (int i = 0; i < knownArchipelagos.Count; i++)
					{
						ArchipelagoZone archipelagoZone = knownArchipelagos[i];
						float num2 = Vector2.Distance(new Vector2(val4.x, val4.z), new Vector2(archipelagoZone.CenterReal.x, archipelagoZone.CenterReal.z)) / Mathf.Max(1f, archipelagoZone.Radius);
						if (num2 < num)
						{
							num = num2;
							text2 = archipelagoZone.Label;
						}
					}
					if (text2 != null)
					{
						return text2;
					}
				}
			}
		}
		catch
		{
		}
		return GetLocalPlayerArchipelago();
	}

	private string GetLocalPlayerArchipelago()
	{
		try
		{
			Component val = SF<Component>(typeof(GameState), "currentRegion");
			if ((Object)(object)val != (Object)null)
			{
				string text = FormatArchipelagoName(((Object)val.gameObject).name, allowRaw: true);
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		Transform val2 = GetMyBoatTransform() ?? GetMyPlayerTransform();
		if ((Object)(object)val2 != (Object)null)
		{
			return GetArchipelagoForRealPos(ToReal(val2.position));
		}
		return "Open Sea";
	}

	private string GetArchipelagoForRealPos(Vector3 realPos)
	{
		try
		{
			ScanWorldArchipelagos();
			if (knownArchipelagos.Count > 0)
			{
				string result = "Open Sea";
				float num = float.MaxValue;
				for (int i = 0; i < knownArchipelagos.Count; i++)
				{
					ArchipelagoZone archipelagoZone = knownArchipelagos[i];
					float num2 = Vector2.Distance(new Vector2(realPos.x, realPos.z), new Vector2(archipelagoZone.CenterReal.x, archipelagoZone.CenterReal.z)) / Mathf.Max(1f, archipelagoZone.Radius);
					if (num2 < num)
					{
						num = num2;
						result = archipelagoZone.Label;
					}
				}
				if (num <= 1f)
				{
					return result;
				}
			}
			if (knownArchipelagos.Count == 0)
			{
				if (realPos.x < -2000f && realPos.z < 6000f)
				{
					return "Al'Ankh";
				}
				if (realPos.x > 17000f && realPos.z > -9000f && realPos.z < 13000f)
				{
					return "Fire Fish Lagoon";
				}
				if (realPos.x > 1500f && realPos.z > 5500f)
				{
					return "Aestrin";
				}
				if (realPos.x > 1500f && realPos.z < -1500f)
				{
					return "Emerald Archipelago";
				}
			}
		}
		catch
		{
		}
		return "Open Sea";
	}

	private void SetupPingNet()
	{
		if (pingNet != null)
		{
			return;
		}
		try
		{
			pingListener = new EventBasedNetListener();
			pingListener.NetworkReceiveUnconnectedEvent += OnPingUnconnectedReceive;
			pingNet = new NetManager(pingListener)
			{
				UnconnectedMessagesEnabled = true,
				AutoRecycle = true
			};
			pingNet.Start();
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("PingNet aviso: " + ex.Message));
		}
	}

	private void PollPingNet()
	{
		if (pingNet != null)
		{
			try
			{
				pingNet.PollEvents();
			}
			catch
			{
			}
		}
		if (showMenu && activeTab == 0 && Time.unscaledTime >= nextPublicRefresh)
		{
			FetchPublicServersFromUrl(publicRegistryUrl);
		}
		if (showMenu && activeTab == 0 && Time.unscaledTime >= nextAutoRefresh)
		{
			nextAutoRefresh = Time.unscaledTime + 6f;
			QueryVisibleServers();
		}
	}

	private void OnPingUnconnectedReceive(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType)
	{
		try
		{
			if (reader.GetString() != "SWMP_INFO")
			{
				return;
			}
			string text = "";
			int num = 0;
			int num2 = 64;
			int num3 = ProtocolVersion;
			int num4 = reader.PeekInt();
			if (num4 == ProtocolVersion || (num4 > 0 && num4 < 100 && reader.AvailableBytes > 8))
			{
				num3 = reader.GetInt();
				text = reader.GetString();
				num = reader.GetInt();
				num2 = reader.GetInt();
			}
			else
			{
				text = reader.GetString();
				num = reader.GetInt();
				num2 = reader.GetInt();
				if (reader.AvailableBytes >= 4)
				{
					num3 = reader.GetInt();
				}
			}
			string remoteIp = remoteEndPoint.Address.ToString();
			int port = remoteEndPoint.Port;
			for (int i = 0; i < serverList.Count; i++)
			{
				ServerEntry serverEntry = serverList[i];
				if (serverEntry.Port == port && ServerMatches(serverEntry, remoteIp))
				{
					serverEntry.Online = true;
					serverEntry.LastReply = Time.unscaledTime;
					serverEntry.Players = num;
					serverEntry.MaxPlayers = num2;
					AddPingSample(serverEntry, Mathf.Max(1, Mathf.RoundToInt((Time.realtimeSinceStartup - serverEntry.LastQuerySent) * 1000f)));
					if (!string.IsNullOrEmpty(text) && serverEntry.IsPublic)
					{
						serverEntry.Name = text;
					}
					serverEntry.Protocol = num3;
					serverEntry.Status = "Online";
				}
			}
		}
		catch
		{
		}
	}

	private void RefreshAllServers()
	{
		QueryVisibleServers();
		if (!string.IsNullOrWhiteSpace(publicRegistryUrl))
		{
			FetchPublicServersFromUrl(publicRegistryUrl);
		}
	}

	private static bool ServerMatches(ServerEntry s, string remoteIp)
	{
		if (!(s.Ip == remoteIp) && !(s.ResolvedIp == remoteIp))
		{
			if (s.Ip == "localhost")
			{
				return remoteIp == "127.0.0.1";
			}
			return false;
		}
		return true;
	}

	private void EnsureResolved(ServerEntry s)
	{
		if (s.ResolvedIp != null || s.Resolving)
		{
			return;
		}
		if (IPAddress.TryParse(s.Ip, out IPAddress address))
		{
			s.ResolvedIp = address.ToString();
			return;
		}
		s.Resolving = true;
		string host = s.Ip;
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				IPAddress[] hostAddresses = Dns.GetHostAddresses(host);
				for (int i = 0; i < hostAddresses.Length; i++)
				{
					if (hostAddresses[i].AddressFamily == AddressFamily.InterNetwork)
					{
						s.ResolvedIp = hostAddresses[i].ToString();
						break;
					}
				}
				if (s.ResolvedIp == null)
				{
					s.ResolvedIp = "";
				}
			}
			catch
			{
				s.ResolvedIp = "";
			}
			s.Resolving = false;
		});
	}

	private void QueryVisibleServers()
	{
		SetupPingNet();
		if (pingNet == null)
		{
			return;
		}
		for (int i = 0; i < serverList.Count; i++)
		{
			ServerEntry serverEntry = serverList[i];
			if (serverEntry.Online && Time.unscaledTime - serverEntry.LastReply > 15f)
			{
				serverEntry.Online = false;
				serverEntry.Players = -1;
				serverEntry.PingMs = -1;
				serverEntry.PingSamples.Clear();
			}
			EnsureResolved(serverEntry);
			if (serverEntry.ResolvedIp == null)
			{
				serverEntry.Status = "Resolving DNS...";
				continue;
			}
			if (serverEntry.ResolvedIp.Length == 0)
			{
				serverEntry.Online = false;
				serverEntry.Status = "Invalid host";
				continue;
			}
			if (!serverEntry.Online)
			{
				serverEntry.Status = "Checking...";
			}
			serverEntry.LastQuerySent = Time.realtimeSinceStartup;
			try
			{
				pingWriter.Reset();
				pingWriter.Put("SWMP_QUERY");
				pingNet.SendUnconnectedMessage(pingWriter, serverEntry.ResolvedIp, serverEntry.Port);
			}
			catch
			{
				serverEntry.Online = false;
				serverEntry.Status = "Invalid IP";
			}
		}
	}

	private void FetchPublicServersFromUrl(string url)
	{
		if (!loadingPublic && !string.IsNullOrWhiteSpace(url))
		{
			loadingPublic = true;
			nextPublicRefresh = Time.unscaledTime + 30f;
			publicStatusMsg = "Fetching public servers...";
			((MonoBehaviour)this).StartCoroutine(CorFetchPublicServers(url.Trim()));
		}
	}

	private IEnumerator CorFetchPublicServers(string url)
	{
		WWW www = new WWW(url);
		try
		{
			yield return www;
			loadingPublic = false;
			if (!string.IsNullOrEmpty(www.error))
			{
				publicStatusMsg = "Public list failed: " + www.error;
				nextPublicRefresh = Time.unscaledTime + 8f;
				yield break;
			}
			string text = www.text ?? "";
			int num = 0;
			ServerEntry selected = ((selectedServerIndex >= 0 && selectedServerIndex < serverList.Count) ? serverList[selectedServerIndex] : null);
			List<ServerEntry> previous = serverList.FindAll((ServerEntry x) => x.IsPublic);
			serverList.RemoveAll((ServerEntry x) => x.IsPublic);
			char[] separator = new char[2] { '\r', '\n' };
			string[] array = text.Split(separator, StringSplitOptions.RemoveEmptyEntries);
			for (int num2 = 0; num2 < array.Length; num2++)
			{
				string text2 = array[num2].Trim();
				if (!string.IsNullOrEmpty(text2) && !text2.StartsWith("#"))
				{
					string name = "Public Server";
					string text3 = text2;
					int num3 = text2.IndexOf('|');
					if (num3 > 0)
					{
						name = text2.Substring(0, num3).Trim();
						int num5 = name.LastIndexOf(" (");
						if (num5 > 0 && name.EndsWith(")") && name.IndexOf('/', num5) > 0)
						{
							name = name.Substring(0, num5).Trim();
						}
						text3 = text2.Substring(num3 + 1).Trim();
					}
					string text4 = text3;
					int result = 7777;
					int num4 = text3.LastIndexOf(':');
					if (num4 > 0)
					{
						text4 = text3.Substring(0, num4).Trim();
						int.TryParse(text3.Substring(num4 + 1).Trim(), out result);
					}
					if (!string.IsNullOrEmpty(text4))
					{
						int port = ((result > 0) ? result : 7777);
						// Keep the entry already on screen so ping and player count do not reset on each refresh
						ServerEntry entry = previous.Find((ServerEntry x) => x.Ip == text4 && x.Port == port);
						if (entry == null)
						{
							entry = new ServerEntry
							{
								Name = name,
								Ip = text4,
								Port = port,
								IsPublic = true
							};
						}
						serverList.Add(entry);
						num++;
					}
				}
			}
			selectedServerIndex = ((selected != null) ? serverList.IndexOf(selected) : (-1));
			publicStatusMsg = ((num > 0) ? (num + " public server(s) loaded.") : "The public list is empty.");
			QueryVisibleServers();
		}
		finally
		{
			((IDisposable)www)?.Dispose();
		}
	}

	private void LoadServersFromDisk()
	{
		serverList.Clear();
		serverList.Add(new ServerEntry
		{
			Name = "Local Server (This PC)",
			Ip = "127.0.0.1",
			Port = 7777,
			IsPublic = false
		});
		try
		{
			if (!File.Exists(ServersFilePath))
			{
				SaveServersToDisk();
				return;
			}
			string[] array = File.ReadAllLines(ServersFilePath, Encoding.UTF8);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (string.IsNullOrEmpty(text) || text.StartsWith("#"))
				{
					continue;
				}
				if (text.StartsWith("REGISTRY="))
				{
					continue;
				}
				string[] array2 = text.Split(new char[1] { '|' });
				if (array2.Length >= 3 && int.TryParse(array2[2], out var result) && (!(array2[1] == "127.0.0.1") || result != 7777))
				{
					serverList.Add(new ServerEntry
					{
						Name = array2[0],
						Ip = array2[1],
						Port = result,
						IsPublic = false
					});
				}
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Could not read server list: " + ex.Message));
		}
	}

	private void SaveServersToDisk()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("# Sailwind \"MMO\" server list (Name|IP|Port)");
			for (int i = 0; i < serverList.Count; i++)
			{
				ServerEntry serverEntry = serverList[i];
				if (!serverEntry.IsPublic)
				{
					stringBuilder.AppendLine(serverEntry.Name.Replace("|", " ") + "|" + serverEntry.Ip.Trim() + "|" + serverEntry.Port);
				}
			}
			File.WriteAllText(ServersFilePath, stringBuilder.ToString(), Encoding.UTF8);
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Could not save server list: " + ex.Message));
		}
	}

	internal void CancelReconnect()
	{
		reconnectAt = 0f;
		reconnecting = false;
		reconnectTries = 0;
	}

	internal void StartNet(bool host)
	{
		if (host)
		{
			PushToast("Hosting from the menu is disabled. Use the dedicated server.", ToastKind.Error);
			return;
		}
		StopNet();
		try
		{
			myId = new System.Random().Next(1, int.MaxValue);
			lastSentBoatSig = "";
			lastDisconnectReason = "";
			connectedOnce = false;
			IsAdmin = false;
			pendingStop = false;
			stormFirst = true;
			nextNpcHide = 0f;
			nextMetaCheck = 0f;
			ulong steamId;
			string personaName;
			byte[] ticketBytes;
			bool flag = RefreshSteamIdentity(out steamId, out personaName, out ticketBytes);
			if (!flag)
			{
				lastDisconnectReason = "Steam not detected! Launch the game through Steam (a genuine copy is required).";
				PushToast(lastDisconnectReason, ToastKind.Error);
				Logger.LogError((object)lastDisconnectReason);
				return;
			}
			if (flag && !string.IsNullOrWhiteSpace(personaName))
			{
				cfgName.Value = personaName;
			}
			net = new NetManager(this)
			{
				AutoRecycle = true,
				UpdateTime = 15,
				DisconnectTimeout = 10000,
				PingInterval = 1000,
				MaxConnectAttempts = 20,
				UnconnectedMessagesEnabled = true
			};
			if (host)
			{
				if (!net.Start(cfgPort.Value))
				{
					Logger.LogError((object)("Could not open port " + cfgPort.Value));
					PushToast("Could not open port " + cfgPort.Value, ToastKind.Error);
					StopNet();
					return;
				}
				IsHost = true;
				IsWorldAuthority = true;
				IsRegionAuthority = true;
				IsAdmin = true;
				playerNames[myId] = cfgName.Value;
				playerSteamIds[myId] = steamId;
				Logger.LogInfo((object)("Hosting on port " + cfgPort.Value + " (SteamID: " + steamId + ")"));
				PushToast("Hosting on port " + cfgPort.Value, ToastKind.Success);
				SystemMessage("You are hosting. Press " + ((object)cfgChatKey.Value).ToString() + " to chat.");
				return;
			}
			if (!net.Start())
			{
				Logger.LogError((object)"LiteNetLib client failed to start");
				StopNet();
				return;
			}
			IsClient = true;
			IsWorldAuthority = false;
			NetDataWriter auth = new NetDataWriter();
			auth.Put(myId);
			auth.Put(cfgName.Value);
			auth.Put(BuildBoatSignature());
			auth.Put(steamId);
			auth.Put((ushort)ticketBytes.Length);
			if (ticketBytes.Length != 0)
			{
				auth.Put(ticketBytes);
			}
			BeginKeyRequest(auth);
			Logger.LogInfo((object)("Connecting to " + cfgHostIp.Value + ":" + cfgPort.Value + " (SteamID: " + steamId + ")"));
		}
		catch (Exception ex)
		{
			Logger.LogError((object)("StartNet error: " + ex));
			StopNet();
		}
	}

	internal void StopNet()
	{
		CancelLocalSteamTicket();
		if (net != null)
		{
			try
			{
				net.Stop();
			}
			catch
			{
			}
			net = null;
		}
		serverPeer = null;
		ResetSecurity();
		foreach (GhostBoat value in ghosts.Values)
		{
			value.Destroy();
		}
		ghosts.Clear();
		playerBoatPaths.Clear();
		playerNames.Clear();
		playerSteamIds.Clear();
		playerPings.Clear();
		RestoreNpcBoats();
		ResetWorldSync();
		IsHost = (IsClient = (IsWorldAuthority = (IsAdmin = (IsRegionAuthority = false))));
	}

	private void RejectWithReason(ConnectionRequest request, string reason)
	{
		writer.Reset();
		writer.Put(reason);
		request.Reject(writer);
	}

	public void OnConnectionRequest(ConnectionRequest request)
	{
		if (!IsHost || net == null || net.ConnectedPeersCount >= cfgMaxPlayers.Value)
		{
			RejectWithReason(request, "Server is full.");
			return;
		}
		try
		{
			NetDataReader data = request.Data;
			int num = data.GetInt();
			data.GetString();
			int num2 = data.GetInt();
			string text = data.GetString();
			string text2 = data.GetString();
			ulong num3 = ((data.AvailableBytes >= 8) ? data.GetULong() : 0);
			ushort num4 = (ushort)((data.AvailableBytes >= 2) ? data.GetUShort() : 0);
			byte[] array = new byte[0];
			if (num4 > 0 && data.AvailableBytes >= num4)
			{
				array = new byte[num4];
				data.GetBytes(array, num4);
			}
			if (num != ProtocolVersion)
			{
				RejectWithReason(request, "Incompatible version (protocol P" + ProtocolVersion + "). Update the mod.");
				return;
			}
			if (num2 <= 0 || num2 == myId || playerNames.ContainsKey(num2))
			{
				RejectWithReason(request, "Invalid or duplicate session ID. Try again.");
				return;
			}
			if (num3 < 76561197960265728L || num4 < 16)
			{
				RejectWithReason(request, "Steam authentication is required (genuine copy).");
				return;
			}
			if (!VerifyRemoteSteamTicket(array, num3, out var errorMsg))
			{
				RejectWithReason(request, string.IsNullOrEmpty(errorMsg) ? "Invalid Steam ticket." : errorMsg);
				return;
			}
			NetPeer netPeer = request.Accept();
			if (netPeer != null)
			{
				netPeer.Tag = num2;
				playerNames[num2] = text;
				playerBoatPaths[num2] = text2;
				playerSteamIds[num2] = num3;
				Logger.LogInfo((object)("Connected: " + text + " (SteamID: " + num3 + ")"));
				SystemMessage(text + " joined.");
				SendAllMetaTo(netPeer);
				BroadcastPlayerMeta(num2, text, text2, num3, netPeer);
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Authentication failure: " + ex.Message));
			RejectWithReason(request, "Authentication failed.");
		}
	}

	public void OnPeerConnected(NetPeer peer)
	{
		if (IsClient)
		{
			Logger.LogInfo((object)"Connected to server!");
			PushToast("Connected to server", ToastKind.Success);
			rosterReceived = false;
			SystemMessage("Connected. Press " + ((object)cfgChatKey.Value).ToString() + " to chat, /help for commands.");
			string text = BuildBoatSignature();
			if (!string.IsNullOrEmpty(text))
			{
				lastSentBoatSig = text;
				SendPlayerMeta(myId, cfgName.Value, text, LocalSteamId64);
			}
		}
	}

	public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
	{
		if (IsHost && peer.Tag is int num)
		{
			if (playerSteamIds.TryGetValue(num, out var value) && value != 0)
			{
				EndRemoteSteamSession(value);
			}
			if (playerNames.TryGetValue(num, out var value2))
			{
				SystemMessage(value2 + " left.");
			}
			playerNames.Remove(num);
			playerBoatPaths.Remove(num);
			playerSteamIds.Remove(num);
			chatTimes.Remove(num);
			if (ghosts.TryGetValue(num, out var value3))
			{
				value3.Destroy();
				ghosts.Remove(num);
			}
			writer.Reset();
			writer.Put((byte)5);
			writer.Put(num);
			net.SendToAll(writer, DeliveryMethod.ReliableOrdered, peer);
		}
		else
		{
			if (!IsClient)
			{
				return;
			}
			bool flag = false;
			if (info.AdditionalData != null && info.AdditionalData.AvailableBytes > 0)
			{
				try
				{
					lastDisconnectReason = info.AdditionalData.GetString();
					flag = !string.IsNullOrEmpty(lastDisconnectReason);
				}
				catch
				{
				}
			}
			// The server may still hold the old session for a few seconds: keep retrying
			if (flag && reconnecting && (lastDisconnectReason.Contains("already connected") || lastDisconnectReason.Contains("already in progress")))
			{
				flag = false;
			}
			if (string.IsNullOrEmpty(lastDisconnectReason))
			{
				lastDisconnectReason = "Disconnected: " + info.Reason;
			}
			Logger.LogWarning((object)lastDisconnectReason);
			if (cfgAutoReconnect != null && cfgAutoReconnect.Value && !flag && (connectedOnce || reconnecting) && reconnectTries < 5)
			{
				reconnecting = true;
				reconnectTries++;
				reconnectAt = Time.unscaledTime + 4f;
				PushToast("Connection lost. Reconnecting in 4 s (try " + reconnectTries + "/5)...", ToastKind.Error);
			}
			else
			{
				if (reconnecting)
				{
					lastDisconnectReason = "Could not reconnect to the server.";
				}
				CancelReconnect();
				PushToast(lastDisconnectReason, ToastKind.Error);
			}
			pendingStop = true;
		}
	}

	public void OnNetworkReceive(NetPeer peer, NetPacketReader r, byte ch, DeliveryMethod method)
	{
		try
		{
			if (IsClient)
			{
				byte[] plain = secure?.Open(r.GetRemainingBytes());
				if (plain == null)
				{
					return;
				}
				r.SetSource(plain);
			}
			byte b = r.GetByte();
			switch (b)
			{
			case 1:
			{
				int num = r.GetInt();
				if (IsHost && peer.Tag is int num2)
				{
					num = num2;
				}
				if (num != myId)
				{
					int position = r.Position;
					byte b2 = r.GetByte();
					bool flag = (b2 & 1) != 0;
					bool flag2 = (b2 & 2) != 0;
					bool flag3 = flag2 && (b2 & 4) != 0;
					float ts = r.GetFloat();
					Vector3 real = Vector3.zero;
					float rel = float.NaN;
					Quaternion rot = Quaternion.identity;
					if (flag)
					{
						real = ReadV3(r);
						rel = NetPack.GetRel(r);
						rot = NetPack.GetQ(r);
					}
					Vector3 pPos = Vector3.zero;
					float pyaw = 0f;
					if (flag2)
					{
						pPos = (flag3 ? NetPack.GetLocalPos(r) : ReadV3(r));
						pyaw = NetPack.GetYaw(r, flag3);
					}
					Quaternion q = NetPack.GetQ(r);
					Quaternion q2 = NetPack.GetQ(r);
					int num3 = r.GetByte();
					float[] array = new float[num3];
					Quaternion[] array2 = (Quaternion[])(object)new Quaternion[num3];
					for (int i = 0; i < num3; i++)
					{
						array[i] = NetPack.GetUnroll(r);
						array2[i] = NetPack.GetQ(r);
					}
					if (IsHost)
					{
						writer.Reset();
						writer.Put((byte)1);
						writer.Put(num);
						writer.Put(r.RawData, position, r.RawDataSize - position);
						net.SendToAll(writer, DeliveryMethod.Unreliable, peer);
					}
					ApplyState(num, ts, flag, real, rel, rot, flag2, flag3, pPos, pyaw, q, q2, array, array2);
				}
				return;
			}
			case 2:
				if (IsClient && !IsWorldAuthority)
				{
					ApplyWorld(r);
					return;
				}
				break;
			}
			switch (b)
			{
			case 4:
			{
				int num4 = r.GetInt();
				string text = r.GetString();
				string text2 = r.GetString();
				ulong num5 = ((r.AvailableBytes >= 8) ? r.GetULong() : 0);
				if (IsHost && peer.Tag is int num6)
				{
					num4 = num6;
					num5 = (playerSteamIds.TryGetValue(num6, out var value3) ? value3 : num5);
				}
				if (num4 != myId)
				{
					bool num7 = !playerNames.ContainsKey(num4);
					playerNames[num4] = text;
					playerBoatPaths[num4] = text2;
					if (num7 && (IsHost || rosterReceived))
					{
						SystemMessage(text + " joined.");
					}
					if (num5 != 0)
					{
						playerSteamIds[num4] = num5;
					}
					if (ghosts.TryGetValue(num4, out var value4))
					{
						value4.UpdateMeta(text, text2);
					}
					if (IsHost)
					{
						BroadcastPlayerMeta(num4, text, text2, num5, peer);
					}
				}
				break;
			}
			case 5:
				if (IsClient)
				{
					int key = r.GetInt();
					if (playerNames.TryGetValue(key, out var value))
					{
						SystemMessage(value + " left.");
					}
					playerNames.Remove(key);
					playerBoatPaths.Remove(key);
					playerSteamIds.Remove(key);
					if (ghosts.TryGetValue(key, out var value2))
					{
						value2.Destroy();
						ghosts.Remove(key);
					}
					break;
				}
				goto default;
			default:
				if (b == 17 && IsClient)
				{
					OnBoatExtras(r);
					break;
				}
				if (b == 16 && IsClient)
				{
					int num8 = r.GetByte();
					for (int j = 0; j < num8; j++)
					{
						if (r.AvailableBytes < 6)
						{
							break;
						}
						int key2 = r.GetInt();
						playerPings[key2] = r.GetUShort();
					}
					break;
				}
				if (b == 14 && IsClient && !IsRegionAuthority)
				{
					ApplyRegionWeather(r);
					break;
				}
				if (b == 15 && IsClient)
				{
					bool isRegionAuthority = IsRegionAuthority;
					IsRegionAuthority = r.GetBool();
					if (IsRegionAuthority != isRegionAuthority)
					{
						ResetRegionWeather();
						Logger.LogInfo((object)("Region weather authority: " + (IsRegionAuthority ? "YOU" : "another player")));
					}
					break;
				}
				if (b == 6 && IsClient)
				{
					IsWorldAuthority = r.GetBool();
					Logger.LogInfo((object)("World authority: " + (IsWorldAuthority ? "YOU" : "SERVER")));
					break;
				}
				if (b == 7 && IsClient)
				{
					rosterReceived = true;
					IsAdmin = r.GetBool();
					connectedOnce = true;
					reconnecting = false;
					reconnectTries = 0;
					Logger.LogInfo((object)("Server admin permission: " + (IsAdmin ? "ENABLED" : "normal")));
					break;
				}
				switch (b)
				{
				case 10:
					OnChatPacket(peer, r);
					break;
				case 8:
				{
					string text3 = r.GetString();
					SystemMessage("[Server] " + text3);
					PushToast(text3);
					Logger.LogInfo((object)("[SERVER] " + text3));
					break;
				}
				}
				break;
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Invalid packet: " + ex.Message));
		}
	}

	internal void SendAdminCommand(string cmd)
	{
		if (!string.IsNullOrWhiteSpace(cmd))
		{
			if (IsHost)
			{
				ExecuteLocalHostCommand(cmd.Trim());
			}
			else if (IsClient && IsAdmin && serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected)
			{
				writer.Reset();
				writer.Put((byte)9);
				writer.Put(cmd.Trim());
				SecureSend(writer, DeliveryMethod.ReliableOrdered);
			}
		}
	}

	private void ExecuteLocalHostCommand(string cmd)
	{
		if (!cmd.StartsWith("/kick ", StringComparison.OrdinalIgnoreCase) || net == null)
		{
			return;
		}
		string value = cmd.Substring(6).Trim();
		foreach (NetPeer connectedPeer in net.ConnectedPeerList)
		{
			if (connectedPeer.Tag is int key && playerNames.TryGetValue(key, out var value2) && value2.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				writer.Reset();
				writer.Put("Kicked by the host.");
				connectedPeer.Disconnect(writer);
				lastDisconnectReason = "Player kicked: " + value2;
				break;
			}
		}
	}

	public void OnNetworkError(IPEndPoint ep, SocketError err)
	{
		Logger.LogWarning((object)("Network error: " + err));
	}

	public void OnNetworkLatencyUpdate(NetPeer peer, int latency)
	{
	}

	public void OnNetworkReceiveUnconnected(IPEndPoint ep, NetPacketReader r, UnconnectedMessageType t)
	{
		try
		{
			if (r.AvailableBytes >= 6)
			{
				string text = r.GetString();
				if (text == "SWMP_QUERY" && IsHost)
				{
					writer.Reset();
					writer.Put("SWMP_INFO");
					writer.Put(ProtocolVersion);
					writer.Put(cfgName.Value + " (Host)");
					writer.Put(net.ConnectedPeersCount + 1);
					writer.Put(cfgMaxPlayers.Value);
					net.SendUnconnectedMessage(writer, ep);
				}
				else if (text == "SWMP_KEY" && IsClient)
				{
					OnServerKey(ep, r);
				}
				else if (text == "SWMP_INFO")
				{
					int proto = r.GetInt();
					string sname = r.GetString();
					int cur = r.GetInt();
					int max = r.GetInt();
					OnServerQueryResponse(ep, proto, sname, cur, max);
				}
			}
		}
		catch
		{
		}
	}

	// Only pose, look or lanterns changed: send just those sections instead of the whole boat
	private void SendBoatSig(string sig)
	{
		bool onlyExtras = lastSentBoatSig.Length > 0 && GhostBoat.StripAvatarSig(sig) == GhostBoat.StripAvatarSig(lastSentBoatSig);
		lastSentBoatSig = sig;
		playerBoatPaths[myId] = sig;
		if (!onlyExtras)
		{
			SendPlayerMeta(myId, cfgName.Value, sig, LocalSteamId64);
		}
		else if (serverPeer != null)
		{
			writer.Reset();
			writer.Put((byte)17);
			writer.Put(GhostBoat.ExtraSig(sig));
			SecureSend(writer, DeliveryMethod.ReliableOrdered);
		}
	}

	private void OnBoatExtras(NetPacketReader r)
	{
		int id = r.GetInt();
		string extras = r.GetString();
		if (id == myId || !playerBoatPaths.TryGetValue(id, out var old))
		{
			return;
		}
		string sig = GhostBoat.StripAvatarSig(old);
		if (extras.Length > 0)
		{
			sig = (sig.Length > 0) ? (sig + "|" + extras) : extras;
		}
		playerBoatPaths[id] = sig;
		if (ghosts.TryGetValue(id, out var ghost))
		{
			ghost.UpdateMeta(null, sig);
		}
	}

	private void SendPlayerMeta(int id, string name, string boatSig, ulong steamId)
	{
		if (net != null)
		{
			writer.Reset();
			writer.Put((byte)4);
			writer.Put(id);
			writer.Put(name);
			writer.Put(boatSig);
			writer.Put(steamId);
			if (IsHost)
			{
				net.SendToAll(writer, DeliveryMethod.ReliableOrdered);
			}
			else if (serverPeer != null)
			{
				SecureSend(writer, DeliveryMethod.ReliableOrdered);
			}
		}
	}

	private void BroadcastPlayerMeta(int id, string name, string boatSig, ulong steamId, NetPeer except)
	{
		if (IsHost && net != null)
		{
			writer.Reset();
			writer.Put((byte)4);
			writer.Put(id);
			writer.Put(name);
			writer.Put(boatSig);
			writer.Put(steamId);
			net.SendToAll(writer, DeliveryMethod.ReliableOrdered, except);
		}
	}

	private void SendAllMetaTo(NetPeer target)
	{
		string value = BuildBoatSignature();
		playerBoatPaths[myId] = value;
		writer.Reset();
		writer.Put((byte)4);
		writer.Put(myId);
		writer.Put(cfgName.Value);
		writer.Put(value);
		writer.Put(LocalSteamId64);
		target.Send(writer, DeliveryMethod.ReliableOrdered);
		foreach (KeyValuePair<int, string> playerName in playerNames)
		{
			if (playerName.Key != myId)
			{
				string value2 = (playerBoatPaths.ContainsKey(playerName.Key) ? playerBoatPaths[playerName.Key] : "");
				ulong value3 = (playerSteamIds.ContainsKey(playerName.Key) ? playerSteamIds[playerName.Key] : 0);
				writer.Reset();
				writer.Put((byte)4);
				writer.Put(playerName.Key);
				writer.Put(playerName.Value);
				writer.Put(value2);
				writer.Put(value3);
				target.Send(writer, DeliveryMethod.ReliableOrdered);
			}
		}
	}

	private void SendState()
	{
		if (net == null)
		{
			return;
		}
		Transform myBoatTransform = GetMyBoatTransform();
		Transform myPlayerTransform = GetMyPlayerTransform();
		if ((Object)(object)myBoatTransform == (Object)null && (Object)(object)myPlayerTransform == (Object)null)
		{
			return;
		}
		bool flag = (Object)(object)myBoatTransform != (Object)null;
		Vector3 v = Vector3.zero;
		float rel = float.NaN;
		Quaternion q = Quaternion.identity;
		Quaternion q2 = Quaternion.identity;
		Quaternion q3 = Quaternion.identity;
		bool flag2 = true;
		if (flag)
		{
			float unscaledTime = Time.unscaledTime;
			if ((Object)(object)myBoatTransform != (Object)(object)cachedBoatT || unscaledTime >= nextMetaCheck)
			{
				nextMetaCheck = unscaledTime + 1.5f;
				string text = BuildBoatSignature();
				if (!string.IsNullOrEmpty(text) && text != lastSentBoatSig)
				{
					SendBoatSig(text);
				}
			}
			float num = myWater.Height(myBoatTransform.position);
			rel = (float.IsNaN(num) ? float.NaN : (myBoatTransform.position.y - num));
			v = ToReal(myBoatTransform.position);
			q = myBoatTransform.rotation;
			if ((Object)(object)cachedRudder != (Object)null)
			{
				q2 = ((Component)cachedRudder).transform.localRotation;
			}
			if ((Object)(object)cachedWheel != (Object)null)
			{
				q3 = ((Component)cachedWheel).transform.localRotation;
			}
			for (int i = 0; i < cachedSails.Count; i++)
			{
				Sail val = cachedSails[i];
				if ((Object)(object)val == (Object)null || !((Component)val).gameObject.activeInHierarchy)
				{
					flag2 = false;
					break;
				}
			}
			if (!flag2)
			{
				nextMetaCheck = 0f;
			}
		}
		bool flag3 = (Object)(object)myPlayerTransform != (Object)null;
		bool flag4 = false;
		Vector3 val2 = Vector3.zero;
		float deg = 0f;
		if (flag3)
		{
			bool flag5 = (Object)(object)embarker != (Object)null && F<bool>(embarker, "embarked");
			Vector3 val3 = (flag ? (myPlayerTransform.position - myBoatTransform.position) : Vector3.zero);
			if (flag && flag5 && val3.sqrMagnitude < 3600f)
			{
				flag4 = true;
				val2 = Quaternion.Inverse(myBoatTransform.rotation) * val3;
				val2.x = Mathf.Clamp(val2.x, -8f, 8f);
				val2.y = Mathf.Clamp(val2.y, -2f, 6f);
				val2.z = Mathf.Clamp(val2.z, -30f, 30f);
				Vector3 val4 = Quaternion.Inverse(myBoatTransform.rotation) * myPlayerTransform.forward;
				deg = Mathf.Atan2(val4.x, val4.z) * 57.29578f;
			}
			else
			{
				val2 = ToReal(myPlayerTransform.position);
				deg = myPlayerTransform.eulerAngles.y;
			}
		}
		writer.Reset();
		writer.Put((byte)1);
		writer.Put(myId);
		writer.Put((byte)((flag ? 1u : 0u) | (uint)(flag3 ? 2 : 0) | (uint)((flag3 && flag4) ? 4 : 0)));
		writer.Put(Time.realtimeSinceStartup);
		if (flag)
		{
			Write(writer, v);
			NetPack.PutRel(writer, rel);
			NetPack.PutQ(writer, q);
		}
		if (flag3)
		{
			if (flag4)
			{
				NetPack.PutLocalPos(writer, val2);
			}
			else
			{
				Write(writer, val2);
			}
			NetPack.PutYaw(writer, deg);
		}
		NetPack.PutQ(writer, q2);
		NetPack.PutQ(writer, q3);
		int num2 = ((flag && flag2) ? Mathf.Min(cachedSails.Count, 16) : 0);
		writer.Put((byte)num2);
		for (int j = 0; j < num2; j++)
		{
			NetPack.PutUnroll(writer, F<float>(cachedSails[j], "currentUnroll"));
			NetPack.PutQ(writer, ((Component)cachedSails[j]).transform.localRotation);
		}
		int length = writer.Length;
		float unscaledTime2 = Time.unscaledTime;
		if (length != prevPktLen || !(unscaledTime2 - prevPktTime < 0.25f) || !SameTail(writer.Data, prevPkt, length))
		{
			if (length <= prevPkt.Length)
			{
				Buffer.BlockCopy(writer.Data, 0, prevPkt, 0, length);
				prevPktLen = length;
			}
			else
			{
				prevPktLen = -1;
			}
			prevPktTime = unscaledTime2;
			if (IsHost)
			{
				net.SendToAll(writer, DeliveryMethod.Unreliable);
			}
			else if (serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected)
			{
				SecureSend(writer, DeliveryMethod.Unreliable);
			}
		}
	}

	private static bool SameTail(byte[] a, byte[] b, int len)
	{
		for (int i = 0; i < 6; i++)
		{
			if (a[i] != b[i])
			{
				return false;
			}
		}
		for (int j = 10; j < len; j++)
		{
			if (a[j] != b[j])
			{
				return false;
			}
		}
		return true;
	}

	private static void Write(NetDataWriter w, Vector3 v)
	{
		w.Put(v.x);
		w.Put(v.y);
		w.Put(v.z);
	}

	private static void Write(NetDataWriter w, Quaternion q)
	{
		w.Put(q.x);
		w.Put(q.y);
		w.Put(q.z);
		w.Put(q.w);
	}

	private static Vector3 ReadV3(NetPacketReader r)
	{
		return new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
	}

	private static Quaternion ReadQ(NetPacketReader r)
	{
		return new Quaternion(r.GetFloat(), r.GetFloat(), r.GetFloat(), r.GetFloat());
	}

	private void DumpNpcs()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("=== Sailwind \"MMO\" NPC dump " + DateTime.Now.ToString("s") + " ===");
			Transform myPlayerTransform = GetMyPlayerTransform();
			Vector3 mePos = (((Object)(object)myPlayerTransform != (Object)null) ? myPlayerTransform.position : Vector3.zero);
			Vector3 val = mePos;
			stringBuilder.AppendLine("Player pos: " + val.ToString());
			CharacterCustomizer[] array = Resources.FindObjectsOfTypeAll<CharacterCustomizer>();
			stringBuilder.AppendLine("CharacterCustomizer (incl. inactive/assets): " + array.Length);
			CharacterRandomizer[] array2 = Resources.FindObjectsOfTypeAll<CharacterRandomizer>();
			stringBuilder.AppendLine("CharacterRandomizer: " + array2.Length);
			NPCAnimations[] array3 = Resources.FindObjectsOfTypeAll<NPCAnimations>();
			stringBuilder.AppendLine("NPCAnimations: " + array3.Length);
			List<CharacterCustomizer> list = new List<CharacterCustomizer>(array);
			list.Sort(delegate(CharacterCustomizer a, CharacterCustomizer b)
			{
				float num11;
				Vector3 val9;
				if (!((Object)(object)a != (Object)null))
				{
					num11 = float.MaxValue;
				}
				else
				{
					val9 = ((Component)a).transform.position - mePos;
					num11 = val9.sqrMagnitude;
				}
				float num12 = num11;
				float num13;
				if (!((Object)(object)b != (Object)null))
				{
					num13 = float.MaxValue;
				}
				else
				{
					val9 = ((Component)b).transform.position - mePos;
					num13 = val9.sqrMagnitude;
				}
				float value2 = num13;
				return num12.CompareTo(value2);
			});
			stringBuilder.AppendLine("\n--- Summary (nearest first) ---");
			Scene scene;
			for (int num = 0; num < list.Count; num++)
			{
				CharacterCustomizer val2 = list[num];
				if (!((Object)(object)val2 == (Object)null))
				{
					scene = ((Component)val2).gameObject.scene;
					bool flag = scene.IsValid();
					float num2 = Vector3.Distance(((Component)val2).transform.position, mePos);
					stringBuilder.AppendLine("[" + num + "] " + PathOf(((Component)val2).transform) + " scene=" + flag + " active=" + ((Component)val2).gameObject.activeInHierarchy + " dist=" + num2.ToString("F0") + " female=" + F<bool>(val2, "isFemale") + " hasRandomizer=" + ((Object)(object)((Component)val2).GetComponentInParent<CharacterRandomizer>() != (Object)null || (Object)(object)((Component)val2).GetComponent<CharacterRandomizer>() != (Object)null));
				}
			}
			int num3 = 0;
			for (int num4 = 0; num4 < list.Count; num4++)
			{
				if (num3 >= 2)
				{
					break;
				}
				CharacterCustomizer val3 = list[num4];
				if ((Object)(object)val3 == (Object)null)
				{
					continue;
				}
				scene = ((Component)val3).gameObject.scene;
				if (!scene.IsValid())
				{
					continue;
				}
				num3++;
				stringBuilder.AppendLine("\n=================== DETAIL [" + num4 + "] " + PathOf(((Component)val3).transform) + " ===================");
				Component[] components = ((Component)val3).GetComponents<Component>();
				stringBuilder.Append("Components on customizer object: ");
				Component[] array4 = components;
				foreach (Component val4 in array4)
				{
					if ((Object)(object)val4 != (Object)null)
					{
						stringBuilder.Append(((object)val4).GetType().Name).Append(", ");
					}
				}
				stringBuilder.AppendLine();
				Transform parent = ((Component)val3).transform.parent;
				if ((Object)(object)parent != (Object)null)
				{
					stringBuilder.Append("Components on parent (" + ((Object)parent).name + "): ");
					array4 = ((Component)parent).GetComponents<Component>();
					foreach (Component val5 in array4)
					{
						if ((Object)(object)val5 != (Object)null)
						{
							stringBuilder.Append(((object)val5).GetType().Name).Append(", ");
						}
					}
					stringBuilder.AppendLine();
				}
				stringBuilder.AppendLine("\n-- Customizer fields --");
				DescribeObject(val3, stringBuilder, 0);
				stringBuilder.AppendLine("\n-- Renderers --");
				Renderer[] componentsInChildren = ((Component)val3).GetComponentsInChildren<Renderer>(true);
				Dictionary<string, int> dictionary = new Dictionary<string, int>();
				int num6 = 0;
				int num7 = 0;
				Renderer[] array5 = componentsInChildren;
				foreach (Renderer val6 in array5)
				{
					if (val6 is SkinnedMeshRenderer)
					{
						num6++;
					}
					else if (val6 is MeshRenderer)
					{
						num7++;
					}
					Material[] sharedMaterials = val6.sharedMaterials;
					foreach (Material val7 in sharedMaterials)
					{
						string key = (((Object)(object)val7 == (Object)null) ? "<null>" : (((Object)val7).name + " | shader=" + (((Object)(object)val7.shader != (Object)null) ? ((Object)val7.shader).name : "?")));
						dictionary.TryGetValue(key, out var value);
						dictionary[key] = value + 1;
					}
				}
				stringBuilder.AppendLine("SkinnedMeshRenderer=" + num6 + " MeshRenderer=" + num7 + " total=" + componentsInChildren.Length);
				foreach (KeyValuePair<string, int> item in dictionary)
				{
					stringBuilder.AppendLine("  mat: " + item.Key + " x" + item.Value);
				}
				stringBuilder.AppendLine("\n-- Hierarchy (from customizer, depth 5) --");
				DumpTree(((Component)val3).transform, 0, 5, stringBuilder);
				if ((Object)(object)parent != (Object)null)
				{
					stringBuilder.AppendLine("\n-- Siblings of customizer under parent --");
					for (int num9 = 0; num9 < parent.childCount; num9++)
					{
						Transform child = parent.GetChild(num9);
						stringBuilder.AppendLine("  " + ((Object)child).name + (((Component)child).gameObject.activeSelf ? "" : " [inactive]"));
					}
				}
			}
			stringBuilder.AppendLine("\n--- NPCAnimations owners ---");
			int num10 = 0;
			NPCAnimations[] array6 = array3;
			foreach (NPCAnimations val8 in array6)
			{
				if ((Object)(object)val8 == (Object)null)
				{
					continue;
				}
				scene = ((Component)val8).gameObject.scene;
				if (scene.IsValid())
				{
					stringBuilder.AppendLine("  " + PathOf(((Component)val8).transform) + " active=" + ((Component)val8).gameObject.activeInHierarchy);
					if (++num10 >= 20)
					{
						break;
					}
				}
			}
			string text = Path.Combine(Paths.BepInExRootPath, "SailwindMP_npcdump.txt");
			File.WriteAllText(text, stringBuilder.ToString());
			Logger.LogInfo((object)("NPC dump saved to " + text));
			PushToast("NPC dump saved (BepInEx/SailwindMP_npcdump.txt)", ToastKind.Success);
		}
		catch (Exception ex)
		{
			Logger.LogError((object)("DumpNpcs: " + ex));
			PushToast("NPC dump failed: " + ex.Message, ToastKind.Error);
		}
	}

	private static void DescribeObject(object o, StringBuilder sb, int depth)
	{
		if (o == null || depth > 2)
		{
			return;
		}
		string text = new string(' ', depth * 2 + 2);
		BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		FieldInfo[] fields = o.GetType().GetFields(bindingAttr);
		foreach (FieldInfo fieldInfo in fields)
		{
			object value;
			try
			{
				value = fieldInfo.GetValue(o);
			}
			catch
			{
				continue;
			}
			Type fieldType = fieldInfo.FieldType;
			if (value == null)
			{
				sb.AppendLine(text + fieldInfo.Name + " = null");
				continue;
			}
			Object val = (Object)((value is Object) ? value : null);
			if (val != null)
			{
				if (val == (Object)null)
				{
					sb.AppendLine(text + fieldInfo.Name + " = null");
					continue;
				}
				sb.AppendLine(text + fieldInfo.Name + " = (" + fieldType.Name + ") " + val.name);
			}
			else if (fieldType.IsPrimitive || fieldType.IsEnum || fieldType == typeof(string))
			{
				sb.AppendLine(text + fieldInfo.Name + " = " + value);
			}
			else if (value is IList list)
			{
				sb.Append(text + fieldInfo.Name + " [" + list.Count + "]: ");
				int num = 0;
				foreach (object item in list)
				{
					if (num++ >= 80)
					{
						sb.Append("...");
						break;
					}
					Object val2 = (Object)((item is Object) ? item : null);
					sb.Append((item == null) ? "null" : ((val2 != (Object)null) ? val2.name : item.ToString())).Append(", ");
				}
				sb.AppendLine();
			}
			else if ((fieldType.IsClass && fieldType.Namespace == null) || fieldType.Name.StartsWith("CharacterObject"))
			{
				sb.AppendLine(text + fieldInfo.Name + " : " + fieldType.Name);
				DescribeObject(value, sb, depth + 1);
			}
			else
			{
				sb.AppendLine(text + fieldInfo.Name + " : " + fieldType.Name);
			}
		}
	}

	private void InitOptimizer()
	{
		cfgOptEnabled = ((BaseUnityPlugin)this).Config.Bind<bool>("Optimizer", "Enabled", true, "Master switch for the game optimizations below (they also work in single player)");
		cfgOptItems = ((BaseUnityPlugin)this).Config.Bind<bool>("Optimizer", "ThrottleDistantItems", true, "Items that are far away and not held/looked at run their per-frame script only a few times per second (they wake up fully when you come near or touch them)");
		cfgOptItemDist = ((BaseUnityPlugin)this).Config.Bind<float>("Optimizer", "ItemThrottleDistance", 150f, "Distance (meters) beyond which idle items are throttled");
		cfgOptOutline = ((BaseUnityPlugin)this).Config.Bind<bool>("Optimizer", "SkipUnusedOutlineCamera", true, "Skip the item outline camera while nothing is outlined");
		cfgOptShadowCap = ((BaseUnityPlugin)this).Config.Bind<float>("Optimizer", "ShadowDistanceCap", 0f, "Cap the shadow distance (meters). 0 = leave the game setting alone");
		cfgOptLodCap = ((BaseUnityPlugin)this).Config.Bind<float>("Optimizer", "LodBiasCap", 0f, "Cap the LOD bias (lower = distant objects simplify sooner). 0 = leave the game setting alone");
		cfgOptFloat = ((BaseUnityPlugin)this).Config.Bind<bool>("Optimizer", "SkipBuoyancyOnRestingItems", true, "Items that are resting (kinematic) do not need the ocean buoyancy script: it is switched off until the item moves again");
		cfgOptMeter = ((BaseUnityPlugin)this).Config.Bind<bool>("Optimizer", "ShowFrameMeter", false, "Show FPS, 1% low and optimizer counters under the multiplayer button");
	}

	private void OptimizerFrame()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		if (unscaledDeltaTime > 0f && unscaledDeltaTime < 2f)
		{
			ftRing[ftPos] = unscaledDeltaTime;
			ftPos = (ftPos + 1) % ftRing.Length;
			if (ftCount < ftRing.Length)
			{
				ftCount++;
			}
		}
		if (Time.unscaledTime >= ftNextCalc && ftCount > 10)
		{
			ftNextCalc = Time.unscaledTime + 0.5f;
			CalcFrameStats();
		}
		if (cfgOptEnabled == null)
		{
			return;
		}
		bool value = cfgOptEnabled.Value;
		try
		{
			OptQuality(value);
			OptOutline(value && cfgOptOutline.Value);
			OptItemsUpdate(value && cfgOptItems.Value);
			OptFloatUpdate(value && cfgOptFloat.Value);
		}
		catch (Exception ex)
		{
			cfgOptEnabled.Value = false;
			Logger.LogWarning((object)("Optimizer disabled after error: " + ex));
			OptRestoreAll();
		}
	}

	private void CalcFrameStats()
	{
		float num = 0f;
		float[] array = new float[ftCount];
		for (int i = 0; i < ftCount; i++)
		{
			array[i] = ftRing[i];
			num += ftRing[i];
		}
		ftAvgFps = (float)ftCount / Mathf.Max(0.0001f, num);
		Array.Sort(array);
		int num2 = Mathf.Max(1, ftCount / 100);
		float num3 = 0f;
		for (int j = 0; j < num2; j++)
		{
			num3 += array[ftCount - 1 - j];
		}
		ftLowFps = (float)num2 / Mathf.Max(0.0001f, num3);
	}

	private void OptimizerLateFrame()
	{
		if (optPulsed.Count > 0)
		{
			for (int i = 0; i < optPulsed.Count; i++)
			{
				OptItem optItem = optPulsed[i];
				if (optItem.Far && (Object)(object)optItem.Comp != (Object)null)
				{
					optItem.Comp.enabled = false;
				}
			}
			optPulsed.Clear();
		}
		if (optFarCount == 0)
		{
			return;
		}
		int num = Time.frameCount % 15;
		for (int j = 0; j < optItems.Count; j++)
		{
			OptItem optItem2 = optItems[j];
			if (optItem2.Far && optItem2.Bucket == num && !((Object)(object)optItem2.Comp == (Object)null))
			{
				optItem2.Comp.enabled = true;
				optPulsed.Add(optItem2);
			}
		}
	}

	private bool EnsureItemReflection()
	{
		if (itemReflectionTried)
		{
			return itemReflectionOk;
		}
		itemReflectionTried = true;
		try
		{
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (Assembly assembly in assemblies)
			{
				if (assembly.GetName().Name.StartsWith("Assembly-CSharp"))
				{
					tShipItem = assembly.GetType("ShipItem");
					if (tShipItem != null)
					{
						break;
					}
				}
			}
			if (tShipItem != null)
			{
				Type baseType = tShipItem;
				while (baseType != null && (fiHeld == null || fiLooked == null))
				{
					if (fiHeld == null)
					{
						fiHeld = baseType.GetField("held", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
					}
					if (fiLooked == null)
					{
						fiLooked = baseType.GetField("isLookedAt", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
					}
					baseType = baseType.BaseType;
				}
			}
			itemReflectionOk = tShipItem != null && fiHeld != null && fiLooked != null && typeof(Behaviour).IsAssignableFrom(tShipItem);
			if (!itemReflectionOk)
			{
				Logger.LogWarning((object)"Optimizer: item throttling unavailable (ShipItem/held/isLookedAt not found)");
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Optimizer item reflection failed: " + ex.Message));
			itemReflectionOk = false;
		}
		return itemReflectionOk;
	}

	private bool TypeThrottleSafe(Type t)
	{
		if (optTypeOk.TryGetValue(t, out var value))
		{
			return value;
		}
		value = true;
		Type type = t;
		while (type != null && type != tShipItem.BaseType)
		{
			if (!(type == tShipItem) && (type.GetMethod("Update", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null || type.GetMethod("FixedUpdate", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null || type.GetMethod("LateUpdate", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null || type.GetMethod("OnEnable", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null || type.GetMethod("OnDisable", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null))
			{
				value = false;
				break;
			}
			type = type.BaseType;
		}
		if (!t.Assembly.GetName().Name.StartsWith("Assembly-CSharp"))
		{
			value = false;
		}
		optTypeOk[t] = value;
		return value;
	}

	private static bool IsSet(object o)
	{
		return (Object)((o is Object) ? o : null) != (Object)null;
	}

	private void OptItemsUpdate(bool on)
	{
		if (!on || !EnsureItemReflection())
		{
			if (optItems.Count > 0)
			{
				OptRestoreItems();
			}
			return;
		}
		Camera main = Camera.main;
		if ((Object)(object)main == (Object)null)
		{
			return;
		}
		if (Time.unscaledTime >= optNextCamPos)
		{
			optNextCamPos = Time.unscaledTime + 0.1f;
			optCamPos = ((Component)main).transform.position;
		}
		if (Time.unscaledTime >= optNextScan)
		{
			optNextScan = Time.unscaledTime + 4f;
			HashSet<Behaviour> hashSet = new HashSet<Behaviour>();
			for (int num = optItems.Count - 1; num >= 0; num--)
			{
				OptItem optItem = optItems[num];
				if ((Object)(object)optItem.Comp == (Object)null)
				{
					optItems.RemoveAt(num);
				}
				else
				{
					hashSet.Add(optItem.Comp);
				}
			}
			Object[] array = Resources.FindObjectsOfTypeAll(tShipItem);
			foreach (Object obj in array)
			{
				Behaviour val = (Behaviour)(object)((obj is Behaviour) ? obj : null);
				if (!((Object)(object)val == (Object)null) && !hashSet.Contains(val))
				{
					Scene scene = ((Component)val).gameObject.scene;
					if (scene.IsValid() && TypeThrottleSafe(((object)val).GetType()))
					{
						optItems.Add(new OptItem
						{
							Comp = val,
							Tr = ((Component)val).transform,
							Bucket = (((Object)val).GetInstanceID() & 0x7FFFFFFF) % 15
						});
					}
				}
			}
		}
		int count = optItems.Count;
		if (count == 0)
		{
			optFarCount = 0;
			return;
		}
		int num2 = Mathf.Max(8, count / 15 + 1);
		float num3 = Mathf.Max(30f, cfgOptItemDist.Value);
		num3 *= num3;
		int num4 = 0;
		for (int j = 0; j < num2; j++)
		{
			if (optClassifyIndex >= optItems.Count)
			{
				optClassifyIndex = 0;
			}
			OptItem optItem2 = optItems[optClassifyIndex];
			if ((Object)(object)optItem2.Comp == (Object)null || (Object)(object)optItem2.Tr == (Object)null)
			{
				optItems.RemoveAt(optClassifyIndex);
				if (optItems.Count == 0)
				{
					break;
				}
				continue;
			}
			optClassifyIndex++;
			bool flag = false;
			if (((Component)optItem2.Comp).gameObject.activeInHierarchy)
			{
				Vector3 val2 = optItem2.Tr.position - optCamPos;
				if (val2.sqrMagnitude > num3)
				{
					object value = fiHeld.GetValue(optItem2.Comp);
					bool flag2 = (bool)fiLooked.GetValue(optItem2.Comp);
					flag = !IsSet(value) && !flag2;
				}
			}
			if (flag != optItem2.Far)
			{
				optItem2.Far = flag;
				if (flag)
				{
					optItem2.Comp.enabled = false;
				}
				else
				{
					optItem2.Comp.enabled = true;
				}
			}
		}
		for (int k = 0; k < optItems.Count; k++)
		{
			if (optItems[k].Far)
			{
				num4++;
			}
		}
		optFarCount = num4;
	}

	private void OptRestoreItems()
	{
		for (int i = 0; i < optItems.Count; i++)
		{
			OptItem optItem = optItems[i];
			if (optItem.Far && (Object)(object)optItem.Comp != (Object)null)
			{
				optItem.Comp.enabled = true;
			}
			optItem.Far = false;
		}
		optItems.Clear();
		optPulsed.Clear();
		optFarCount = 0;
		optNextScan = 0f;
	}

	private void OptFloatUpdate(bool on)
	{
		if (!on)
		{
			if (optFloats.Count > 0)
			{
				OptRestoreFloat();
			}
			return;
		}
		if (!floatTried)
		{
			floatTried = true;
			try
			{
				Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
				for (int i = 0; i < assemblies.Length; i++)
				{
					Type type = assemblies[i].GetType("Crest.SimpleFloatingObject");
					if (type != null)
					{
						tFloating = type;
						break;
					}
				}
				if (tFloating == null || !typeof(Behaviour).IsAssignableFrom(tFloating))
				{
					tFloating = null;
					Logger.LogWarning((object)"Optimizer: floating object script not found, buoyancy skip unavailable");
				}
			}
			catch (Exception ex)
			{
				tFloating = null;
				Logger.LogWarning((object)("Optimizer floating reflection failed: " + ex.Message));
			}
		}
		if (tFloating == null || !EnsureItemReflection())
		{
			return;
		}
		if (Time.unscaledTime >= optFloatNextScan)
		{
			optFloatNextScan = Time.unscaledTime + 5f;
			HashSet<Behaviour> hashSet = new HashSet<Behaviour>();
			for (int num = optFloats.Count - 1; num >= 0; num--)
			{
				if ((Object)(object)optFloats[num].Comp == (Object)null)
				{
					optFloats.RemoveAt(num);
				}
				else
				{
					hashSet.Add(optFloats[num].Comp);
				}
			}
			Object[] array = Resources.FindObjectsOfTypeAll(tFloating);
			foreach (Object obj in array)
			{
				Behaviour val = (Behaviour)(object)((obj is Behaviour) ? obj : null);
				if ((Object)(object)val == (Object)null || hashSet.Contains(val))
				{
					continue;
				}
				Scene scene = ((Component)val).gameObject.scene;
				if (scene.IsValid() && !((Object)(object)((Component)val).GetComponent(tShipItem) == (Object)null))
				{
					Rigidbody component = ((Component)val).GetComponent<Rigidbody>();
					if (!((Object)(object)component == (Object)null))
					{
						optFloats.Add(new OptFloat
						{
							Comp = val,
							Rb = component
						});
					}
				}
			}
		}
		int count = optFloats.Count;
		if (count == 0)
		{
			optFloatOff = 0;
			return;
		}
		int num2 = Mathf.Max(8, count / 10 + 1);
		int num3 = 0;
		for (int k = 0; k < num2; k++)
		{
			if (optFloatIdx >= optFloats.Count)
			{
				optFloatIdx = 0;
			}
			OptFloat optFloat = optFloats[optFloatIdx];
			if ((Object)(object)optFloat.Comp == (Object)null || (Object)(object)optFloat.Rb == (Object)null)
			{
				optFloats.RemoveAt(optFloatIdx);
				if (optFloats.Count == 0)
				{
					break;
				}
				continue;
			}
			optFloatIdx++;
			bool flag = optFloat.Rb.isKinematic && ((Component)optFloat.Comp).gameObject.activeInHierarchy;
			if (flag != optFloat.Off)
			{
				optFloat.Off = flag;
				optFloat.Comp.enabled = !flag;
			}
		}
		for (int l = 0; l < optFloats.Count; l++)
		{
			if (optFloats[l].Off)
			{
				num3++;
			}
		}
		optFloatOff = num3;
	}

	private void OptRestoreFloat()
	{
		for (int i = 0; i < optFloats.Count; i++)
		{
			OptFloat optFloat = optFloats[i];
			if (optFloat.Off && (Object)(object)optFloat.Comp != (Object)null)
			{
				optFloat.Comp.enabled = true;
			}
			optFloat.Off = false;
		}
		optFloats.Clear();
		optFloatOff = 0;
		optFloatNextScan = 0f;
	}

	private void OptOutline(bool on)
	{
		if (!on)
		{
			OptRestoreOutline();
		}
		else
		{
			if (Time.unscaledTime < outlineNextCheck)
			{
				return;
			}
			outlineNextCheck = Time.unscaledTime + 0.05f;
			if (!outlineTried)
			{
				outlineTried = true;
				try
				{
					Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
					foreach (Assembly assembly in assemblies)
					{
						if (assembly.GetName().Name.StartsWith("Assembly-CSharp"))
						{
							tOutlineEffect = assembly.GetType("cakeslice.OutlineEffect");
							if (tOutlineEffect != null)
							{
								break;
							}
						}
					}
					if (tOutlineEffect != null)
					{
						fiOutlines = tOutlineEffect.GetField("outlines", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
						fiOutlineInstance = tOutlineEffect.GetField("m_instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
					}
					outlineOk = tOutlineEffect != null && fiOutlines != null && fiOutlineInstance != null && typeof(Behaviour).IsAssignableFrom(tOutlineEffect);
					if (!outlineOk)
					{
						Logger.LogWarning((object)"Optimizer: outline camera skip unavailable");
					}
				}
				catch (Exception ex)
				{
					outlineOk = false;
					Logger.LogWarning((object)("Optimizer outline reflection failed: " + ex.Message));
				}
			}
			if (!outlineOk)
			{
				return;
			}
			if ((Object)(object)outlineBeh == (Object)null)
			{
				ref Behaviour reference = ref outlineBeh;
				object value = fiOutlineInstance.GetValue(null);
				reference = (Behaviour)((value is Behaviour) ? value : null);
			}
			if ((Object)(object)outlineBeh == (Object)null || !(fiOutlines.GetValue(outlineBeh) is ICollection collection))
			{
				return;
			}
			if (collection.Count > 0)
			{
				outlineEmptySince = -1f;
				if (outlineWeDisabled)
				{
					outlineBeh.enabled = true;
					outlineWeDisabled = false;
				}
				return;
			}
			if (outlineEmptySince < 0f)
			{
				outlineEmptySince = Time.unscaledTime;
			}
			if (!outlineWeDisabled && outlineBeh.enabled && Time.unscaledTime - outlineEmptySince > 0.75f)
			{
				outlineBeh.enabled = false;
				outlineWeDisabled = true;
			}
		}
	}

	private void OptRestoreOutline()
	{
		if (outlineWeDisabled && (Object)(object)outlineBeh != (Object)null)
		{
			outlineBeh.enabled = true;
		}
		outlineWeDisabled = false;
		outlineEmptySince = -1f;
	}

	private void OptQuality(bool on)
	{
		if (Time.unscaledTime < qualityNext)
		{
			return;
		}
		qualityNext = Time.unscaledTime + 2f;
		float num = (on ? cfgOptShadowCap.Value : 0f);
		float num2 = (on ? cfgOptLodCap.Value : 0f);
		if (!qualityCaptured)
		{
			if (num <= 0f && num2 <= 0f)
			{
				return;
			}
			origShadow = QualitySettings.shadowDistance;
			origLod = QualitySettings.lodBias;
			qualityCaptured = true;
		}
		if (num > 0f)
		{
			if (QualitySettings.shadowDistance > num)
			{
				origShadow = Mathf.Max(origShadow, QualitySettings.shadowDistance);
				QualitySettings.shadowDistance = num;
			}
		}
		else if (QualitySettings.shadowDistance < origShadow && qualityCaptured && origShadow > 0f)
		{
			QualitySettings.shadowDistance = origShadow;
		}
		if (num2 > 0f)
		{
			if (QualitySettings.lodBias > num2)
			{
				origLod = Mathf.Max(origLod, QualitySettings.lodBias);
				QualitySettings.lodBias = num2;
			}
		}
		else if (QualitySettings.lodBias < origLod && qualityCaptured && origLod > 0f)
		{
			QualitySettings.lodBias = origLod;
		}
	}

	private void OptRestoreAll()
	{
		OptRestoreItems();
		OptRestoreOutline();
		OptRestoreFloat();
		if (qualityCaptured)
		{
			QualitySettings.shadowDistance = origShadow;
			QualitySettings.lodBias = origLod;
			qualityCaptured = false;
		}
	}

	private void DrawFrameMeter(Rect btn)
	{
		if (cfgOptMeter != null && cfgOptMeter.Value && ftCount >= 10)
		{
			string text = ftAvgFps.ToString("0") + " FPS  |  1% low " + ftLowFps.ToString("0") + "  |  " + (1000f / Mathf.Max(1f, ftAvgFps)).ToString("0.0") + " ms";
			string text2 = "idle items throttled: " + optFarCount + "  |  buoyancy off: " + optFloatOff + (outlineWeDisabled ? "  |  outline cam off" : "");
			if (IsClient || IsHost)
			{
				text2 = text2 + "  |  weather: " + (IsRegionAuthority ? "owner" : (windOverridden ? ("synced " + (Time.unscaledTime - lastRegionWeatherAt).ToString("0.0") + "s") : "local"));
			}
			if (sMeter == null)
			{
				sMeter = new GUIStyle(sSmall);
				sMeter.normal.textColor = Color.white;
				sMeter.alignment = (TextAnchor)4;
			}
			Rect val = default(Rect);
			val = new Rect(btn.x - 60f, btn.yMax + 4f, btn.width + 60f, 20f);
			Color color = GUI.color;
			GUI.color = new Color(0f, 0f, 0f, 0.55f);
			GUI.DrawTexture(new Rect(val.x, val.y, val.width, 40f), (Texture)(object)Texture2D.whiteTexture);
			GUI.color = Color.white;
			GUI.Label(val, text, sMeter);
			GUI.Label(new Rect(val.x, val.y + 18f, val.width, 20f), text2, sMeter);
			GUI.color = color;
		}
	}

	private static void DumpObjectFields(StringBuilder sb, object o, string indent)
	{
		if (o == null)
		{
			return;
		}
		FieldInfo[] fields = o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (FieldInfo fieldInfo in fields)
		{
			object obj;
			try
			{
				obj = fieldInfo.GetValue(o);
			}
			catch
			{
				continue;
			}
			string text = "null";
			if (obj != null)
			{
				Object val = (Object)((obj is Object) ? obj : null);
				if (val != null)
				{
					text = val.name + " (" + obj.GetType().Name + ")";
				}
				else if (obj is Array array)
				{
					text = "array[" + array.Length + "]";
				}
				else
				{
					text = obj.ToString();
				}
			}
			sb.AppendLine(indent + fieldInfo.Name + " = " + text);
		}
	}

	private void WeatherDump()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("Sailwind \"MMO\" weather dump  " + DateTime.Now);
			Sun sun = Sun.sun;
			if ((Object)(object)sun != (Object)null)
			{
				stringBuilder.AppendLine("\n[Sun]  real day length (s) = " + (24f / Mathf.Max(0.0001f, F<float>(sun, "timescale"))).ToString("0.0"));
				DumpObjectFields(stringBuilder, sun, "  ");
			}
			stringBuilder.AppendLine("\n[Wind]");
			DumpObjectFields(stringBuilder, Wind.instance, "  ");
			stringBuilder.AppendLine("\n[WeatherStorms]");
			DumpObjectFields(stringBuilder, WeatherStorms.instance, "  ");
			WanderingStorm[] array = (((Object)(object)WeatherStorms.instance != (Object)null) ? F<WanderingStorm[]>(WeatherStorms.instance, "storms") : null);
			if (array != null)
			{
				for (int i = 0; i < array.Length; i++)
				{
					stringBuilder.AppendLine("  storm " + i + ":");
					DumpObjectFields(stringBuilder, array[i], "      ");
				}
			}
			Region[] array2 = Resources.FindObjectsOfTypeAll<Region>();
			foreach (Region val in array2)
			{
				if (!((Object)(object)val == (Object)null) && ((Component)val).gameObject.scene.IsValid())
				{
					stringBuilder.AppendLine("\n[Region] " + ((Object)val).name);
					DumpObjectFields(stringBuilder, val, "  ");
				}
			}
			Port[] array3 = Object.FindObjectsOfType<Port>();
			stringBuilder.AppendLine("\n[Ports]  (globe x = longitude: local time = global time + x / 15 hours)");
			foreach (Port val2 in array3)
			{
				if ((Object)(object)val2 == (Object)null)
				{
					continue;
				}
				string text = "?";
				try
				{
					MethodInfo method = typeof(FloatingOriginManager).GetMethod("GetGlobeCoords", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					text = method.Invoke(FloatingOriginManager.instance, new object[1] { ((Component)val2).transform }).ToString();
				}
				catch
				{
				}
				stringBuilder.AppendLine("  " + ((Object)val2).name + " | region=" + F<object>(val2, "region") + " | globe=" + text);
			}
			string path = Path.Combine(Paths.BepInExRootPath, "SailwindMP_weather.txt");
			File.WriteAllText(path, stringBuilder.ToString());
			PushToast("Weather dump saved (BepInEx/SailwindMP_weather.txt)");
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("WeatherDump failed: " + ex.Message));
		}
	}

	private void PerfReport()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("Sailwind \"MMO\" performance report  " + DateTime.Now);
			stringBuilder.AppendLine("FPS avg " + ftAvgFps.ToString("0.0") + " | 1% low " + ftLowFps.ToString("0.0") + " | quality level " + QualitySettings.GetQualityLevel() + " | shadowDistance " + QualitySettings.shadowDistance + " | lodBias " + QualitySettings.lodBias + " | vSync " + QualitySettings.vSyncCount);
			stringBuilder.AppendLine("Players: " + ((IsHost || IsClient) ? TotalPlayers().ToString() : "offline") + " | ghosts " + ghosts.Count + " | items throttled " + optFarCount + "/" + optItems.Count);
			MonoBehaviour[] array = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
			Dictionary<string, int> dictionary = new Dictionary<string, int>();
			int num = 0;
			MonoBehaviour[] array2 = array;
			foreach (MonoBehaviour val in array2)
			{
				if (!((Object)(object)val == (Object)null) && ((Behaviour)val).enabled)
				{
					Scene scene = ((Component)val).gameObject.scene;
					if (scene.IsValid() && ((Component)val).gameObject.activeInHierarchy)
					{
						num++;
						Type type = ((object)val).GetType();
						string key = type.FullName + (HasFrameCallback(type) ? "  [per-frame]" : "");
						dictionary.TryGetValue(key, out var value);
						dictionary[key] = value + 1;
					}
				}
			}
			stringBuilder.AppendLine("\nActive scripts: " + num + "  (top 45 by count; [per-frame] = has Update/FixedUpdate/LateUpdate)");
			List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>(dictionary);
			list.Sort((KeyValuePair<string, int> x, KeyValuePair<string, int> y) => y.Value.CompareTo(x.Value));
			for (int num2 = 0; num2 < list.Count && num2 < 45; num2++)
			{
				stringBuilder.AppendLine("  " + list[num2].Value.ToString().PadLeft(6) + "  " + list[num2].Key);
			}
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			Rigidbody[] array3 = Object.FindObjectsOfType<Rigidbody>();
			foreach (Rigidbody val2 in array3)
			{
				num3++;
				if (val2.isKinematic)
				{
					num5++;
				}
				else if (!val2.IsSleeping())
				{
					num4++;
				}
			}
			int num6 = 0;
			int num7 = 0;
			int num8 = 0;
			int num9 = 0;
			int num10 = 0;
			int num11 = 0;
			int num12 = 0;
			int num13 = 0;
			Renderer[] array4 = Object.FindObjectsOfType<Renderer>();
			foreach (Renderer val3 in array4)
			{
				if (val3.enabled && ((Component)val3).gameObject.activeInHierarchy)
				{
					num6++;
					if ((int)val3.shadowCastingMode != 0)
					{
						num7++;
					}
					if (val3 is SkinnedMeshRenderer)
					{
						num8++;
					}
				}
			}
			num9 = Object.FindObjectsOfType<Cloth>().Length;
			ParticleSystem[] array5 = Object.FindObjectsOfType<ParticleSystem>();
			for (int i = 0; i < array5.Length; i++)
			{
				if (array5[i].isPlaying)
				{
					num10++;
				}
			}
			Light[] array6 = Object.FindObjectsOfType<Light>();
			for (int i = 0; i < array6.Length; i++)
			{
				if (((Behaviour)array6[i]).enabled)
				{
					num11++;
				}
			}
			AudioSource[] array7 = Object.FindObjectsOfType<AudioSource>();
			for (int i = 0; i < array7.Length; i++)
			{
				if (array7[i].isPlaying)
				{
					num12++;
				}
			}
			Camera[] array8 = Object.FindObjectsOfType<Camera>();
			for (int i = 0; i < array8.Length; i++)
			{
				if (((Behaviour)array8[i]).enabled)
				{
					num13++;
				}
			}
			stringBuilder.AppendLine("\nRigidbodies " + num3 + " (awake " + num4 + ", kinematic " + num5 + ") | Renderers " + num6 + " (cast shadows " + num7 + ", skinned " + num8 + ") | Cloth " + num9 + " | Particle systems playing " + num10 + " | Lights " + num11 + " | Audio playing " + num12 + " | Cameras enabled " + num13);
			stringBuilder.AppendLine("Physics fixedDeltaTime " + Time.fixedDeltaTime + " | targetFrameRate " + Application.targetFrameRate + " | screen " + Screen.width + "x" + Screen.height);
			string text = Path.Combine(Paths.BepInExRootPath, "SailwindMP_perf.txt");
			File.WriteAllText(text, stringBuilder.ToString());
			Logger.LogInfo((object)("Performance report written to " + text));
			PushToast("Performance report saved (BepInEx/SailwindMP_perf.txt)");
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("PerfReport failed: " + ex.Message));
		}
	}

	private static bool HasFrameCallback(Type t)
	{
		while (t != null && t != typeof(MonoBehaviour))
		{
			if (t.GetMethod("Update", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null || t.GetMethod("FixedUpdate", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null || t.GetMethod("LateUpdate", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null)
			{
				return true;
			}
			t = t.BaseType;
		}
		return false;
	}

	private void ForceWindChangeNow()
	{
		Wind instance = Wind.instance;
		if (!((Object)(object)instance == (Object)null))
		{
			SetF(instance, "timer", 0f);
			SetF(instance, "gustTimer", 0f);
		}
	}

	[DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr LoadLibrary(string lpFileName);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool SteamAPI_IsSteamRunning();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool SteamAPI_Init();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern int SteamAPI_InitFlat(IntPtr pOutErrMsg);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamUtils_v010();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamUtils_v009();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern uint SteamAPI_ISteamUtils_GetAppID(IntPtr instancePtr);

	private static bool NativeSteamInit()
	{
		try
		{
			IntPtr intPtr = Marshal.AllocHGlobal(1024);
			try
			{
				Marshal.WriteByte(intPtr, 0);
				int num = SteamAPI_InitFlat(intPtr);
				if (num == 0)
				{
					return true;
				}
				Debug.Log((object)("[Sailwind \"MMO\"] SteamAPI_InitFlat failed (" + num + "): " + Marshal.PtrToStringAnsi(intPtr)));
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
		}
		catch (EntryPointNotFoundException)
		{
		}
		catch
		{
		}
		try
		{
			return SteamAPI_Init();
		}
		catch
		{
			return false;
		}
	}

	private static uint NativeSteamAppId()
	{
		try
		{
			IntPtr intPtr = SteamAPI_SteamUtils_v010();
			if (intPtr != IntPtr.Zero)
			{
				return SteamAPI_ISteamUtils_GetAppID(intPtr);
			}
		}
		catch
		{
		}
		try
		{
			IntPtr intPtr2 = SteamAPI_SteamUtils_v009();
			if (intPtr2 != IntPtr.Zero)
			{
				return SteamAPI_ISteamUtils_GetAppID(intPtr2);
			}
		}
		catch
		{
		}
		return 0u;
	}

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamUser_v023();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamUser_v021();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamUser_v020();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamUser_v019();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr instancePtr);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern uint SteamAPI_ISteamUser_GetAuthSessionTicket(IntPtr instancePtr, byte[] pTicket, int cbMaxTicket, out uint pcbTicket, IntPtr pSteamNetworkingIdentity);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern void SteamAPI_ISteamUser_CancelAuthTicket(IntPtr instancePtr, uint hAuthTicket);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern int SteamAPI_ISteamUser_BeginAuthSession(IntPtr instancePtr, byte[] pAuthTicket, int cbAuthTicket, ulong steamID);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern void SteamAPI_ISteamUser_EndAuthSession(IntPtr instancePtr, ulong steamID);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamFriends_v017();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_ISteamFriends_v015();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_ISteamFriends_GetPersonaName(IntPtr instancePtr);

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr SteamAPI_SteamApps_v008();

	[DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool SteamAPI_ISteamApps_BIsSubscribedApp(IntPtr instancePtr, uint appID);

	private void Awake()
	{
		Instance = this;
		ConfigFile val = new ConfigFile(Path.GetTempFileName(), false)
		{
			SaveOnConfigSet = false
		};
		cfgName = val.Bind<string>("MP", "Name", "Sailor", "Display name (always your Steam name)");
		cfgHostIp = ((BaseUnityPlugin)this).Config.Bind<string>("MP", "HostIP", "127.0.0.1", "Host / dedicated server IP (LAN, VPN such as Radmin, or public)");
		cfgPort = ((BaseUnityPlugin)this).Config.Bind<int>("MP", "Port", 7777, "UDP port");
		cfgMaxPlayers = ((BaseUnityPlugin)this).Config.Bind<int>("MP", "MaxPlayers", 64, "Maximum players when hosting");
		cfgRenderDistance = ((BaseUnityPlugin)this).Config.Bind<float>("MP", "RenderDistance", 6000f, "Maximum distance (meters) at which other players' boats are rendered");
		cfgMaxLoadedBoats = ((BaseUnityPlugin)this).Config.Bind<int>("Performance", "MaxLoadedBoats", 24, "Maximum number of other players' boats loaded at the same time. The closest ones are loaded first; the rest are not built or drawn (0 = no limit)");
		cfgNameTags = ((BaseUnityPlugin)this).Config.Bind<bool>("QoL", "ShowNameTags", false, "Show the player name and distance above other players' boats (off by default; can also be turned on in Settings)");
		cfgGhostLamps = ((BaseUnityPlugin)this).Config.Bind<bool>("QoL", "GhostLanterns", true, "Show the light of lanterns on other players' boats (no shadows).");
		GhostBoat.LampsEnabled = cfgGhostLamps.Value;
		cfgNameTagDistance = ((BaseUnityPlugin)this).Config.Bind<float>("QoL", "NameTagDistance", 4000f, "Maximum distance (meters) at which name tags are shown");
		cfgHideArchCounts = ((BaseUnityPlugin)this).Config.Bind<bool>("QoL", "HideArchipelagoCounts", false, "Hide how many players are in each archipelago (Players tab)");
		cfgServerKeys = ((BaseUnityPlugin)this).Config.Bind<string>("Security", "ServerKeys", "", "Pinned server keys. Clear to trust a reinstalled server again.");
		cfgAutoReconnect = ((BaseUnityPlugin)this).Config.Bind<bool>("QoL", "AutoReconnect", true, "Try to reconnect (up to 5 times) when the connection to the server drops");
		cfgBlockSkip = ((BaseUnityPlugin)this).Config.Bind<bool>("MP", "ProtectWorldOnSleep", true, "While you sleep, sleep and your boat speed up only for you; the shared clock, wind and storms are restored afterwards and nothing of the shared world is sent");
		cfgGhostRopes = ((BaseUnityPlugin)this).Config.Bind<bool>("MP", "GhostRopes", false, "Show ropes on other players' boats");
		cfgFixLowFpsDrain = ((BaseUnityPlugin)this).Config.Bind<bool>("Gameplay", "FixLowFpsRunningDrain", true, "The game drains water/food per frame while running, so low FPS drains faster. This keeps the drain at most what it would be at the reference FPS");
		cfgDrainRefFps = ((BaseUnityPlugin)this).Config.Bind<float>("Gameplay", "DrainReferenceFps", 60f, "Reference FPS used by FixLowFpsRunningDrain (players above it are not affected)");
		cfgChatKey = ((BaseUnityPlugin)this).Config.Bind<KeyCode>("Chat", "ChatKey", (KeyCode)13, "Key that opens the chat box");
		cfgChatFadeSeconds = ((BaseUnityPlugin)this).Config.Bind<float>("Chat", "FadeSeconds", 12f, "Seconds a chat line stays visible after it arrives");
		cfgVerbose = ((BaseUnityPlugin)this).Config.Bind<bool>("Misc", "VerboseLog", false, "Extra debug lines in LogOutput.log (avatar poses etc.)");
		BepInEx.Logging.Logger.Listeners.Add((BepInEx.Logging.ILogListener)(object)new MpLogRing());
		Application.logMessageReceived += MpLogRing.OnUnityLog;
		cfgOceanSync = ((BaseUnityPlugin)this).Config.Bind<bool>("Misc", "OceanTimeSync", true, "Use the server clock for the ocean waves (turn off if the boat physics feel wrong)");
		cfgHideButton = ((BaseUnityPlugin)this).Config.Bind<bool>("Misc", "HideMenuButton", false, "Hide the Multiplayer button on screen (F9 still opens the menu)");
		cfgDisclaimerSeen = ((BaseUnityPlugin)this).Config.Bind<bool>("Misc", "DisclaimerSeen", false, "Set automatically after you accept the early-development notice");
		GhostRopes = cfgGhostRopes.Value;
		ProtectWorld = cfgBlockSkip.Value;
		HideNpcActive = true;
		RenderDistance = Mathf.Max(500f, cfgRenderDistance.Value);
		MaxLoadedBoats = Mathf.Max(0, cfgMaxLoadedBoats.Value);
		RefreshSteamIdentity(out var steamId, out var personaName, out var _);
		if (steamId != 0 && !string.IsNullOrWhiteSpace(personaName))
		{
			cfgName.Value = personaName;
		}
		try
		{
			Harmony harmonyInst = new Harmony("com.sailwindmmo.mod");
			harmonyInst.PatchAll(typeof(NeedsDrainPatch));
			harmonyInst.PatchAll(typeof(NoPausePatch));
			harmonyInst.PatchAll(typeof(MenuClosePatch));
			harmonyInst.PatchAll(typeof(MenuCursorPatch));
			harmonyInst.PatchAll(typeof(MenuNeedsPatch));
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Needs patch failed: " + ex.Message));
		}
		((BaseUnityPlugin)this).Config.Save();
		InitMenuSystem();
		AvatarInit();
		Logger.LogInfo((object)("Sailwind \"MMO\" " + ModVersion + " loaded. Steam backend: " + steamBackendMode + " | SteamID64: " + LocalSteamId64));
	}

	private static bool EnsureNativeSteamLoaded()
	{
		if (loadedSteamDll != IntPtr.Zero)
		{
			return true;
		}
		try
		{
			string directoryName = Path.GetDirectoryName(Application.dataPath);
			// Mod managers install the mod outside the game folder, so also look next to the mod itself
			string modFolder = "";
			try
			{
				modFolder = Path.GetDirectoryName(typeof(MPPlugin).Assembly.Location);
			}
			catch
			{
			}
			string[] array = new string[5]
			{
				Path.Combine(directoryName, "steam_api64.dll"),
				Path.Combine(Application.dataPath, "Plugins", "x86_64", "steam_api64.dll"),
				Path.Combine(Application.dataPath, "Plugins", "steam_api64.dll"),
				Path.Combine(Application.dataPath, "Managed", "steam_api64.dll"),
				string.IsNullOrEmpty(modFolder) ? "" : Path.Combine(modFolder, "steam_api64.dll")
			};
			for (int i = 0; i < array.Length; i++)
			{
				if (File.Exists(array[i]))
				{
					loadedSteamDll = LoadLibrary(array[i]);
					if (loadedSteamDll != IntPtr.Zero)
					{
						return true;
					}
				}
			}
			string text = Path.Combine(Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? "C:\\Program Files (x86)", "Steam", "steamclient64.dll");
			if (File.Exists(text))
			{
				LoadLibrary(text);
			}
			loadedSteamDll = LoadLibrary("steam_api64.dll");
			return loadedSteamDll != IntPtr.Zero;
		}
		catch
		{
			return false;
		}
	}

	private static IntPtr GetNativeSteamUser()
	{
		IntPtr intPtr = IntPtr.Zero;
		try
		{
			intPtr = SteamAPI_SteamUser_v023();
		}
		catch
		{
		}
		if (intPtr != IntPtr.Zero)
		{
			return intPtr;
		}
		try
		{
			intPtr = SteamAPI_SteamUser_v021();
		}
		catch
		{
		}
		if (intPtr != IntPtr.Zero)
		{
			return intPtr;
		}
		try
		{
			intPtr = SteamAPI_SteamUser_v020();
		}
		catch
		{
		}
		if (intPtr != IntPtr.Zero)
		{
			return intPtr;
		}
		try
		{
			intPtr = SteamAPI_SteamUser_v019();
		}
		catch
		{
		}
		return intPtr;
	}

	private static void CancelLocalSteamTicket()
	{
		if (currentTicketHandle == 0)
		{
			return;
		}
		try
		{
			IntPtr nativeSteamUser = GetNativeSteamUser();
			if (nativeSteamUser != IntPtr.Zero)
			{
				SteamAPI_ISteamUser_CancelAuthTicket(nativeSteamUser, currentTicketHandle);
			}
		}
		catch
		{
		}
		finally
		{
			currentTicketHandle = 0u;
		}
	}

	internal static bool RefreshSteamIdentity(out ulong steamId64, out string personaName, out byte[] ticketBytes)
	{
		steamId64 = 0uL;
		personaName = "";
		ticketBytes = Array.Empty<byte>();
		try
		{
			if (EnsureNativeSteamLoaded())
			{
				bool flag = false;
				try
				{
					flag = SteamAPI_IsSteamRunning();
				}
				catch
				{
				}
				if (flag)
				{
					IntPtr nativeSteamUser = GetNativeSteamUser();
					if (nativeSteamUser == IntPtr.Zero)
					{
						Environment.SetEnvironmentVariable("SteamAppId", 1764530u.ToString());
						Environment.SetEnvironmentVariable("SteamGameId", 1764530u.ToString());
						NativeSteamInit();
						nativeSteamUser = GetNativeSteamUser();
					}
					if (nativeSteamUser != IntPtr.Zero)
					{
						bool flag2 = true;
						try
						{
							IntPtr intPtr = SteamAPI_SteamApps_v008();
							if (intPtr != IntPtr.Zero)
							{
								flag2 = SteamAPI_ISteamApps_BIsSubscribedApp(intPtr, 1764530u);
							}
						}
						catch
						{
						}
						if (flag2)
						{
							steamId64 = SteamAPI_ISteamUser_GetSteamID(nativeSteamUser);
							if (!appIdLogged)
							{
								appIdLogged = true;
								Debug.Log((object)("[Sailwind \"MMO\"] Steam AppID in this process: " + NativeSteamAppId() + " (expected " + 1764530u + ")"));
							}
							if (steamId64 >= 76561197960265728L)
							{
								LocalSteamId64 = steamId64;
								steamBackendMode = "NATIVE_DLL";
								try
								{
									IntPtr intPtr2 = IntPtr.Zero;
									try
									{
										intPtr2 = SteamAPI_SteamFriends_v017();
									}
									catch
									{
									}
									if (intPtr2 == IntPtr.Zero)
									{
										try
										{
											intPtr2 = SteamAPI_ISteamFriends_v015();
										}
										catch
										{
										}
									}
									if (intPtr2 != IntPtr.Zero)
									{
										IntPtr intPtr3 = SteamAPI_ISteamFriends_GetPersonaName(intPtr2);
										if (intPtr3 != IntPtr.Zero)
										{
											personaName = Marshal.PtrToStringAnsi(intPtr3) ?? "";
										}
									}
								}
								catch
								{
								}
								CancelLocalSteamTicket();
								try
								{
									byte[] array = new byte[1024];
									currentTicketHandle = SteamAPI_ISteamUser_GetAuthSessionTicket(nativeSteamUser, array, array.Length, out var pcbTicket, IntPtr.Zero);
									if (pcbTicket != 0 && pcbTicket <= array.Length)
									{
										ticketBytes = new byte[pcbTicket];
										Array.Copy(array, ticketBytes, (int)pcbTicket);
									}
								}
								catch
								{
								}
								if (ticketBytes.Length <= 32)
								{
									steamId64 = 0uL;
									return false;
								}
								return true;
							}
						}
					}
				}
			}
			return false;
		}
		catch
		{
			return false;
		}
	}

	internal static bool VerifyRemoteSteamTicket(byte[] ticket, ulong remoteSteamId, out string errorMsg)
	{
		errorMsg = "";
		if (steamBackendMode != "NATIVE_DLL")
		{
			errorMsg = "The host could not verify Steam tickets.";
			return false;
		}
		try
		{
			IntPtr nativeSteamUser = GetNativeSteamUser();
			if (nativeSteamUser == IntPtr.Zero || ticket == null || ticket.Length <= 32)
			{
				errorMsg = "Missing or invalid Steam ticket.";
				return false;
			}
			int num = SteamAPI_ISteamUser_BeginAuthSession(nativeSteamUser, ticket, ticket.Length, remoteSteamId);
			if (num != 0)
			{
				errorMsg = "Invalid Steam ticket (code " + num + ").";
				return false;
			}
			return true;
		}
		catch
		{
			errorMsg = "Steam ticket validation failed.";
			return false;
		}
	}

	internal static void EndRemoteSteamSession(ulong remoteSteamId)
	{
		try
		{
			if (steamBackendMode == "NATIVE_DLL")
			{
				IntPtr nativeSteamUser = GetNativeSteamUser();
				if (nativeSteamUser != IntPtr.Zero)
				{
					SteamAPI_ISteamUser_EndAuthSession(nativeSteamUser, remoteSteamId);
				}
			}
		}
		catch
		{
		}
	}

	private void OnDestroy()
	{
		StopNet();
		try
		{
			OptRestoreAll();
		}
		catch
		{
		}
		ShutdownMenuSystem();
		AvatarShutdown();
	}

	private bool sleepEffectsPending;

	private float sleepEffectsRestoreAt;

	// The game only brings back item outlines and normal sound if its sleep screen is visible at the
	// moment of waking up. Online the game menu does not pause, so it can be hidden right then.
	private void SleepEffectsGuard()
	{
		if (GameState.sleeping || GameState.recovering)
		{
			sleepEffectsPending = true;
			sleepEffectsRestoreAt = 0f;
			return;
		}
		if (!sleepEffectsPending)
		{
			return;
		}
		if (sleepEffectsRestoreAt <= 0f)
		{
			sleepEffectsRestoreAt = Time.unscaledTime + 0.5f;
			return;
		}
		if (Time.unscaledTime < sleepEffectsRestoreAt)
		{
			return;
		}
		sleepEffectsPending = false;
		try
		{
			SleepUI sleepUI = Object.FindObjectOfType<SleepUI>();
			if ((Object)(object)sleepUI != (Object)null)
			{
				AccessTools.Method(typeof(SleepUI), "SetOutlineAndSounds").Invoke(sleepUI, new object[1] { true });
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Restore after sleep: " + ex.Message));
		}
	}

	private void Update()
	{
		PollPingNet();
		SleepEffectsGuard();
		OceanTimeSync();
		StatusLog();
		if (!IsSaveLoaded())
		{
			if (showMenu)
			{
				SetMenuOpen(open: false);
			}
			if (IsHost || IsClient || net != null)
			{
				StopNet();
			}
			CancelReconnect();
			return;
		}
		if (Input.GetKeyDown((KeyCode)290))
		{
			SetMenuOpen(!showMenu);
		}
		if (showMenu && Input.GetKeyDown((KeyCode)27))
		{
			SetMenuOpen(open: false);
		}
		if (Input.GetKeyDown((KeyCode)292))
		{
			DumpAll();
			PushToast("Log saved: BepInEx/SailwindMP_dump.txt", ToastKind.Success);
		}
		if (Input.GetKeyDown((KeyCode)291))
		{
			WeatherDump();
		}
		if (Input.GetKeyDown((KeyCode)289))
		{
			DumpNpcs();
		}
		AvatarPreviewTick();
		if (reconnectAt > 0f && !IsHost && !IsClient && Time.unscaledTime >= reconnectAt)
		{
			reconnectAt = 0f;
			PushToast("Reconnecting (" + reconnectTries + "/5)...");
			StartNet(host: false);
		}
		if (net == null)
		{
			return;
		}
		net.PollEvents();
		KeyRequestTick();
		if (pendingStop)
		{
			pendingStop = false;
			StopNet();
			return;
		}
		TrackPlayerAndBoat();
		HandleChatKeys();
		HideNpcBoats();
		UpdateMyBoatBox();
		AvatarNetTick(Time.unscaledDeltaTime);
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		sendTimer += unscaledDeltaTime;
		if (sendTimer >= 0.05f)
		{
			sendTimer = Mathf.Min(sendTimer - 0.05f, 0.05f);
			SendState();
		}
		if (IsHost || IsWorldAuthority || IsRegionAuthority)
		{
			worldTimer += unscaledDeltaTime;
			if (worldTimer >= 0.2f)
			{
				worldTimer = 0f;
				if (IsHost || IsWorldAuthority)
				{
					SendWorld();
				}
				if (IsHost || IsRegionAuthority)
				{
					SendRegionWeather();
				}
			}
		}
		ReportRegion();
		Transform val = GetMyBoatTransform() ?? GetMyPlayerTransform();
		Vector3 val2 = (((Object)(object)val != (Object)null) ? val.position : Vector3.zero);
		bool flag = (Object)(object)val != (Object)null;
		RankGhosts(val2, flag);
		GhostBoat.BuildBudget = 2;
		foreach (GhostBoat value in ghosts.Values)
		{
			value.Tick(unscaledDeltaTime, val2, flag, RenderDistance);
		}
		SmoothWorld(unscaledDeltaTime);
	}

	private void RankGhosts(Vector3 me, bool hasRef)
	{
		if (Time.unscaledTime < nextRank)
		{
			return;
		}
		nextRank = Time.unscaledTime + 0.25f;
		rankList.Clear();
		foreach (GhostBoat value in ghosts.Values)
		{
			if (!value.HasBoat)
			{
				value.Allowed = true;
				continue;
			}
			float num = 0f;
			if (hasRef && value.TryGetLocalPos(out var p))
			{
				Vector3 val = p - me;
				num = val.magnitude;
			}
			else if (hasRef)
			{
				value.Allowed = false;
				continue;
			}
			if (hasRef && RenderDistance > 0f && num > RenderDistance + 200f)
			{
				value.Allowed = false;
				continue;
			}
			rankList.Add(new RankItem
			{
				G = value,
				D = num - (value.Allowed ? 40f : 0f)
			});
		}
		int maxLoadedBoats = MaxLoadedBoats;
		if (maxLoadedBoats <= 0 || rankList.Count <= maxLoadedBoats)
		{
			for (int i = 0; i < rankList.Count; i++)
			{
				rankList[i].G.Allowed = true;
			}
			return;
		}
		rankList.Sort(rankCmp);
		for (int j = 0; j < rankList.Count; j++)
		{
			rankList[j].G.Allowed = j < maxLoadedBoats;
		}
	}

	private void ReportRegion()
	{
		if (!IsClient || serverPeer == null || serverPeer.ConnectionState != ConnectionState.Connected || Time.unscaledTime < nextRegionCheck)
		{
			return;
		}
		nextRegionCheck = Time.unscaledTime + 1f;
		string text = "";
		try
		{
			text = GetWeatherRegionKey() ?? "";
		}
		catch
		{
		}
		if (text.Length > 40)
		{
			text = text.Substring(0, 40);
		}
		if (text == reportedRegion)
		{
			pendingRegion = "";
			return;
		}
		if (reportedRegion.Length > 0)
		{
			if (text != pendingRegion)
			{
				pendingRegion = text;
				pendingRegionSince = Time.unscaledTime;
				return;
			}
			if (Time.unscaledTime - pendingRegionSince < 3f)
			{
				return;
			}
		}
		pendingRegion = "";
		reportedRegion = text;
		ResetRegionWeather();
		writer.Reset();
		writer.Put((byte)13);
		writer.Put(text);
		SecureSend(writer, DeliveryMethod.ReliableOrdered);
		Logger.LogInfo((object)("Region -> " + text));
	}

	private void LateUpdate()
	{
		WarpGuard();
	}

	private void ApplyState(int id, float ts, bool hasBoat, Vector3 real, float rel, Quaternion rot, bool hasPlayer, bool isPlayerLocal, Vector3 pPos, float pyaw, Quaternion rudderRot, Quaternion wheelRot, float[] sailUnrolls, Quaternion[] sailRots)
	{
		if (!ghosts.TryGetValue(id, out var value))
		{
			string value2;
			string name = (playerNames.TryGetValue(id, out value2) ? value2 : ("Player " + id));
			string value3;
			string boatSig = (playerBoatPaths.TryGetValue(id, out value3) ? value3 : "");
			value = new GhostBoat(id, name, boatSig);
			ghosts[id] = value;
		}
		value.PushState(ts, hasBoat, real, rel, rot, hasPlayer, isPlayerLocal, pPos, pyaw, rudderRot, wheelRot, sailUnrolls, sailRots);
	}

	private static void AddPingSample(ServerEntry e, int ms)
	{
		e.PingSamples.Enqueue(ms);
		while (e.PingSamples.Count > 5)
		{
			e.PingSamples.Dequeue();
		}
		int num = int.MaxValue;
		foreach (int pingSample in e.PingSamples)
		{
			if (pingSample < num)
			{
				num = pingSample;
			}
		}
		e.PingMs = num;
	}

	private void OnServerQueryResponse(IPEndPoint ep, int proto, string sname, int cur, int max)
	{
		string remoteIp = ep.Address.ToString();
		int port = ep.Port;
		for (int i = 0; i < serverList.Count; i++)
		{
			ServerEntry serverEntry = serverList[i];
			if (serverEntry.Port == port && ServerMatches(serverEntry, remoteIp))
			{
				serverEntry.Online = true;
				serverEntry.LastReply = Time.unscaledTime;
				serverEntry.Players = cur;
				serverEntry.MaxPlayers = max;
				AddPingSample(serverEntry, Mathf.Max(1, Mathf.RoundToInt((Time.realtimeSinceStartup - serverEntry.LastQuerySent) * 1000f)));
				if (!string.IsNullOrEmpty(sname) && serverEntry.IsPublic)
				{
					serverEntry.Name = sname;
				}
				serverEntry.Protocol = proto;
				serverEntry.Status = "Online";
			}
		}
	}

	internal static string CleanBoatTitle(string rawName)
	{
		if (string.IsNullOrEmpty(rawName))
		{
			return "";
		}
		return StripLeadingId(rawName.Replace("(Clone)", "").Trim());
	}

	private void UpdateMyBoatBox()
	{
		Transform myBoatTransform = GetMyBoatTransform();
		if ((Object)(object)myBoatTransform == (Object)null)
		{
			GhostBoat.ClearMyBox();
			boundsBoat = null;
			return;
		}
		if ((Object)(object)myBoatTransform != (Object)(object)boundsBoat)
		{
			boundsBoat = myBoatTransform;
			hasMyHullBounds = GhostBoat.HullBounds(myBoatTransform, out myHullBounds);
		}
		if (hasMyHullBounds)
		{
			GhostBoat.SetMyBox(myBoatTransform.TransformPoint(myHullBounds.center), myBoatTransform.rotation, myHullBounds.extents);
		}
		else
		{
			GhostBoat.ClearMyBox();
		}
	}

	private void TrackPlayerAndBoat()
	{
		if (((Object)(object)embarker == (Object)null || (Object)(object)cachedPlayerBody == (Object)null) && Time.unscaledTime >= nextFindTime)
		{
			nextFindTime = Time.unscaledTime + 1f;
			if ((Object)(object)embarker == (Object)null)
			{
				embarker = Object.FindObjectOfType<PlayerEmbarkerNew>();
			}
			if ((Object)(object)cachedPlayerBody == (Object)null)
			{
				PlayerControllerMirror val = Object.FindObjectOfType<PlayerControllerMirror>();
				if ((Object)(object)val != (Object)null)
				{
					cachedPlayerBody = ((Component)val).transform;
				}
			}
		}
		if ((Object)(object)embarker != (Object)null)
		{
			object obj = F<object>(embarker, "currentBoat");
			if (obj != null && (Object)(object)F<Transform>(obj, "worldBoat") != (Object)null && (lastBoat == null || F<bool>(embarker, "embarked")))
			{
				lastBoat = obj;
			}
		}
	}

	internal Transform GetMyPlayerTransform()
	{
		TrackPlayerAndBoat();
		return cachedPlayerBody;
	}

	private Transform FindNearestOwnedBoat()
	{
		Transform val = cachedPlayerBody;
		if ((Object)(object)val == (Object)null)
		{
			return null;
		}
		BoatRefs val2 = null;
		float num = float.MaxValue;
		BoatRefs[] array = Object.FindObjectsOfType<BoatRefs>();
		foreach (BoatRefs val3 in array)
		{
			if ((Object)(object)val3 == (Object)null || ((Object)val3).name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				continue;
			}
			SaveableObject val4 = ((Component)val3).GetComponent<SaveableObject>();
			if ((Object)(object)val4 == (Object)null)
			{
				val4 = ((Component)val3).GetComponentInParent<SaveableObject>();
			}
			if (!((Object)(object)val4 == (Object)null) && val4.extraSetting)
			{
				Vector3 val5 = ((Component)val3).transform.position - val.position;
				float sqrMagnitude = val5.sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					val2 = val3;
				}
			}
		}
		if (!((Object)(object)val2 != (Object)null))
		{
			return null;
		}
		return ((Component)val2).transform;
	}

	internal Transform GetMyBoatTransform()
	{
		if (lastBoat == null)
		{
			if ((Object)(object)fallbackBoat == (Object)null && Time.unscaledTime >= nextFallbackSearch && (Object)(object)cachedPlayerBody != (Object)null)
			{
				nextFallbackSearch = Time.unscaledTime + 2f;
				fallbackBoat = FindNearestOwnedBoat();
			}
			return fallbackBoat;
		}
		Transform val = F<Transform>(lastBoat, "worldBoat");
		if ((Object)(object)val == (Object)null)
		{
			return null;
		}
		BoatRefs val2 = ((Component)val).GetComponentInChildren<BoatRefs>(true);
		if ((Object)(object)val2 == (Object)null)
		{
			val2 = ((Component)val).GetComponentInParent<BoatRefs>();
		}
		if (!((Object)(object)val2 != (Object)null))
		{
			return val;
		}
		return ((Component)val2).transform;
	}

	internal static string Sanitize(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		return s.Replace('|', '_').Replace('~', '_').Replace(';', '_')
			.Replace(',', '_')
			.Replace('/', '_')
			.Trim();
	}

	internal static string RelPath(Transform t, Transform root)
	{
		if ((Object)(object)t == (Object)null || (Object)(object)t == (Object)(object)root)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(Sanitize(((Object)t).name));
		Transform parent = t.parent;
		while ((Object)(object)parent != (Object)null && (Object)(object)parent != (Object)(object)root)
		{
			stringBuilder.Insert(0, Sanitize(((Object)parent).name) + "/");
			parent = parent.parent;
		}
		return stringBuilder.ToString();
	}

	internal static string SignatureOf(Transform bt, bool inactiveOk = false)
	{
		if ((Object)(object)bt == (Object)null)
		{
			return "";
		}
		int num = 0;
		StringBuilder stringBuilder = new StringBuilder();
		SaveableObject val = ((Component)bt).GetComponent<SaveableObject>();
		if ((Object)(object)val == (Object)null)
		{
			val = ((Component)bt).GetComponentInParent<SaveableObject>();
		}
		int value = (((Object)(object)val != (Object)null) ? F<int>(val, "sceneIndex") : (-1));
		string rawName = ((Object)bt).name.Replace("(Clone)", "").Trim();
		stringBuilder.Append("IDX:").Append(value).Append("|NAME:")
			.Append(Sanitize(CleanBoatTitle(rawName)));
		stringBuilder.Append("|PARTS:");
		bool flag = true;
		BoatPartOption[] componentsInChildren = ((Component)bt).GetComponentsInChildren<BoatPartOption>(true);
		foreach (BoatPartOption val2 in componentsInChildren)
		{
			if ((Object)(object)val2 != (Object)null && ((Component)val2).gameObject.activeSelf)
			{
				if (!flag)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append(Sanitize(((Object)val2).name));
				flag = false;
			}
		}
		stringBuilder.Append("|SAILS:");
		Sail[] componentsInChildren2 = ((Component)bt).GetComponentsInChildren<Sail>(true);
		foreach (Sail val3 in componentsInChildren2)
		{
			if ((Object)(object)val3 == (Object)null || (!inactiveOk && !((Component)val3).gameObject.activeInHierarchy))
			{
				continue;
			}
			Transform parent = ((Component)val3).transform.parent;
			if (!((Object)(object)parent == (Object)null) && !((Object)(object)((Component)parent).GetComponent<Mast>() == (Object)null))
			{
				if (num >= 16)
				{
					break;
				}
				Mast component = ((Component)parent).GetComponent<Mast>();
				float num2 = val3.GetCurrentInstallHeight() - component.mastHeight;
				int value2 = F<int>(val3, "activeColor");
				Vector3 val4 = Vector3.one;
				Cloth val5 = F<Cloth>(val3, "cloth");
				if ((Object)(object)val5 != (Object)null && (Object)(object)((Component)val5).transform.parent != (Object)null)
				{
					val4 = ((Component)val5).transform.parent.localScale;
				}
				string value3 = Sanitize(StripLeadingId(((Object)val3).name.Replace("(Clone)", "").Trim()));
				CultureInfo invariantCulture = CultureInfo.InvariantCulture;
				stringBuilder.Append(RelPath(parent, bt)).Append('~').Append(value3)
					.Append('~')
					.Append(value2)
					.Append('~')
					.Append(num2.ToString("R", invariantCulture))
					.Append('~')
					.Append(val3.prefabIndex)
					.Append('~')
					.Append(val4.x.ToString("R", invariantCulture))
					.Append('~')
					.Append(val4.y.ToString("R", invariantCulture))
					.Append('~')
					.Append(val4.z.ToString("R", invariantCulture))
					.Append(';');
				num++;
			}
		}
		BoatCustomColors componentInChildren = ((Component)bt).GetComponentInChildren<BoatCustomColors>(true);
		stringBuilder.Append("|PAINT:");
		int[] array = (((Object)(object)componentInChildren != (Object)null) ? F<int[]>(componentInChildren, "currentColors") : null);
		if (array != null)
		{
			for (int j = 0; j < array.Length; j++)
			{
				if (j > 0)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append(array[j]);
			}
		}
		return stringBuilder.ToString();
	}

	internal string BuildBoatSignature()
	{
		Transform myBoatTransform = GetMyBoatTransform();
		cachedSails.Clear();
		cachedBoatT = myBoatTransform;
		cachedRudder = null;
		cachedWheel = null;
		if ((Object)(object)myBoatTransform == (Object)null)
		{
			return "";
		}
		cachedRudder = ((Component)myBoatTransform).GetComponentInChildren<Rudder>(true);
		cachedWheel = ((Component)myBoatTransform).GetComponentInChildren<GPButtonSteeringWheel>(true);
		StringBuilder stringBuilder = new StringBuilder();
		SaveableObject val = ((Component)myBoatTransform).GetComponent<SaveableObject>();
		if ((Object)(object)val == (Object)null)
		{
			val = ((Component)myBoatTransform).GetComponentInParent<SaveableObject>();
		}
		int value = (((Object)(object)val != (Object)null) ? F<int>(val, "sceneIndex") : (-1));
		string rawName = ((Object)myBoatTransform).name.Replace("(Clone)", "").Trim();
		stringBuilder.Append("IDX:").Append(value).Append("|NAME:")
			.Append(Sanitize(CleanBoatTitle(rawName)));
		stringBuilder.Append("|PARTS:");
		bool flag = true;
		BoatPartOption[] componentsInChildren = ((Component)myBoatTransform).GetComponentsInChildren<BoatPartOption>(true);
		foreach (BoatPartOption val2 in componentsInChildren)
		{
			if ((Object)(object)val2 != (Object)null && ((Component)val2).gameObject.activeSelf)
			{
				if (!flag)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append(Sanitize(((Object)val2).name));
				flag = false;
			}
		}
		stringBuilder.Append("|SAILS:");
		Sail[] componentsInChildren2 = ((Component)myBoatTransform).GetComponentsInChildren<Sail>(true);
		foreach (Sail val3 in componentsInChildren2)
		{
			if ((Object)(object)val3 == (Object)null || !((Component)val3).gameObject.activeInHierarchy)
			{
				continue;
			}
			Transform parent = ((Component)val3).transform.parent;
			if (!((Object)(object)parent == (Object)null) && !((Object)(object)((Component)parent).GetComponent<Mast>() == (Object)null))
			{
				if (cachedSails.Count >= 16)
				{
					break;
				}
				Mast component = ((Component)parent).GetComponent<Mast>();
				float num = val3.GetCurrentInstallHeight() - component.mastHeight;
				int value2 = F<int>(val3, "activeColor");
				Vector3 val4 = Vector3.one;
				Cloth val5 = F<Cloth>(val3, "cloth");
				if ((Object)(object)val5 != (Object)null && (Object)(object)((Component)val5).transform.parent != (Object)null)
				{
					val4 = ((Component)val5).transform.parent.localScale;
				}
				string value3 = Sanitize(StripLeadingId(((Object)val3).name.Replace("(Clone)", "").Trim()));
				CultureInfo invariantCulture = CultureInfo.InvariantCulture;
				stringBuilder.Append(RelPath(parent, myBoatTransform)).Append('~').Append(value3)
					.Append('~')
					.Append(value2)
					.Append('~')
					.Append(num.ToString("R", invariantCulture))
					.Append('~')
					.Append(val3.prefabIndex)
					.Append('~')
					.Append(val4.x.ToString("R", invariantCulture))
					.Append('~')
					.Append(val4.y.ToString("R", invariantCulture))
					.Append('~')
					.Append(val4.z.ToString("R", invariantCulture))
					.Append(';');
				cachedSails.Add(val3);
			}
		}
		BoatCustomColors componentInChildren = ((Component)myBoatTransform).GetComponentInChildren<BoatCustomColors>(true);
		stringBuilder.Append("|PAINT:");
		int[] array = (((Object)(object)componentInChildren != (Object)null) ? F<int[]>(componentInChildren, "currentColors") : null);
		if (array != null)
		{
			for (int j = 0; j < array.Length; j++)
			{
				if (j > 0)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append(array[j]);
			}
		}
		string suffix = AvatarSigSuffix();
		string lamps = LampSigSection(myBoatTransform);
		// The server drops a signature longer than 4096 characters, so lanterns are the first to be left out
		if (stringBuilder.Length + lamps.Length + suffix.Length <= 4096)
		{
			stringBuilder.Append(lamps);
		}
		stringBuilder.Append(suffix);
		return stringBuilder.ToString();
	}

	// Last position sent for each lantern, so a swinging lantern does not resend the boat all the time
	private readonly Dictionary<int, Vector3> lampSentPos = new Dictionary<int, Vector3>();

	private const int MaxSentLamps = 6;

	private string LampSigSection(Transform boat)
	{
		try
		{
			List<ShipItemLight> lit = new List<ShipItemLight>();
			foreach (ShipItemLight item in Object.FindObjectsOfType<ShipItemLight>())
			{
				if ((Object)(object)item == (Object)null || !F<bool>(item, "on"))
				{
					continue;
				}
				Transform itemBoat = F<Transform>(item, "currentActualBoat");
				if ((Object)(object)itemBoat != (Object)null && (itemBoat.IsChildOf(boat) || boat.IsChildOf(itemBoat)))
				{
					lit.Add(item);
				}
			}
			if (lit.Count == 0)
			{
				return "";
			}
			lit.Sort((ShipItemLight a, ShipItemLight b) => ((Object)a).GetInstanceID().CompareTo(((Object)b).GetInstanceID()));
			CultureInfo inv = CultureInfo.InvariantCulture;
			StringBuilder sb = new StringBuilder("|LAMPS:");
			int count = 0;
			foreach (ShipItemLight item in lit)
			{
				Light light = F<Light>(item, "light");
				if ((Object)(object)light == (Object)null)
				{
					continue;
				}
				int key = ((Object)item).GetInstanceID();
				Vector3 local = boat.InverseTransformPoint(((Component)light).transform.position);
				if (!lampSentPos.TryGetValue(key, out var sent) || (local - sent).sqrMagnitude > 0.36f)
				{
					sent = local;
					lampSentPos[key] = sent;
				}
				sb.Append(sent.x.ToString("0.0", inv)).Append(',')
					.Append(sent.y.ToString("0.0", inv)).Append(',')
					.Append(sent.z.ToString("0.0", inv)).Append(',')
					.Append(light.range.ToString("0", inv)).Append(',')
					.Append((Mathf.Round(light.intensity * 2f) / 2f).ToString("0.0", inv)).Append(',')
					.Append(ColorUtility.ToHtmlStringRGB(light.color)).Append(';');
				if (++count >= MaxSentLamps)
				{
					break;
				}
			}
			return (count > 0) ? sb.ToString() : "";
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Lantern sync failed: " + ex.Message));
			return "";
		}
	}

	internal static string StripLeadingId(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "";
		}
		int i;
		for (i = 0; i < name.Length && char.IsDigit(name[i]); i++)
		{
		}
		if (i > 0 && i < name.Length && name[i] == ' ')
		{
			return name.Substring(i + 1).Trim();
		}
		return name;
	}

	private void AppendColorField(StringBuilder sb, object target, string fieldName)
	{
		Material val = F<Material>(target, fieldName);
		if ((Object)(object)val != (Object)null && val.HasProperty("_Color"))
		{
			sb.Append(ColorUtility.ToHtmlStringRGB(val.color)).Append(',');
		}
		else
		{
			sb.Append("NONE,");
		}
	}

	private static FieldInfo GetField(Type t, string n)
	{
		if (!fcache.TryGetValue(t, out var value))
		{
			value = new Dictionary<string, FieldInfo>();
			fcache[t] = value;
		}
		if (!value.TryGetValue(n, out var value2))
		{
			value2 = (value[n] = AccessTools.Field(t, n));
		}
		return value2;
	}

	internal static T F<T>(object o, string n)
	{
		if (o == null)
		{
			return default(T);
		}
		FieldInfo field = GetField(o.GetType(), n);
		if (!(field == null))
		{
			return (T)field.GetValue(o);
		}
		return default(T);
	}

	internal static T SF<T>(Type t, string n)
	{
		FieldInfo field = GetField(t, n);
		if (!(field == null))
		{
			return (T)field.GetValue(null);
		}
		return default(T);
	}

	internal static void SetF(object o, string n, object v)
	{
		FieldInfo field = GetField(o.GetType(), n);
		if (field != null)
		{
			field.SetValue(o, v);
		}
	}

	private static void InitMethods()
	{
		if (methodsInit)
		{
			return;
		}
		methodsInit = true;
		try
		{
			MethodInfo methodInfo = AccessTools.Method(typeof(FloatingOriginManager), "ShiftingPosToRealPos", new Type[1] { typeof(Vector3) }, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(typeof(FloatingOriginManager), "RealPosToShiftingPos", new Type[1] { typeof(Vector3) }, (Type[])null);
			if (methodInfo != null)
			{
				fReal = (Func<FloatingOriginManager, Vector3, Vector3>)Delegate.CreateDelegate(typeof(Func<FloatingOriginManager, Vector3, Vector3>), methodInfo);
			}
			if (methodInfo2 != null)
			{
				fLocal = (Func<FloatingOriginManager, Vector3, Vector3>)Delegate.CreateDelegate(typeof(Func<FloatingOriginManager, Vector3, Vector3>), methodInfo2);
			}
		}
		catch
		{
		}
		mSetEmission = AccessTools.Method(typeof(WanderingStorm), "SetEmission", new Type[1] { typeof(bool) }, (Type[])null);
	}

	internal static Vector3 ToReal(Vector3 p)
	{
		InitMethods();
		FloatingOriginManager instance = FloatingOriginManager.instance;
		if (!((Object)(object)instance == (Object)null) && fReal != null)
		{
			return fReal(instance, p);
		}
		return p;
	}

	internal static Vector3 ToLocal(Vector3 p)
	{
		InitMethods();
		FloatingOriginManager instance = FloatingOriginManager.instance;
		if (!((Object)(object)instance == (Object)null) && fLocal != null)
		{
			return fLocal(instance, p);
		}
		return p;
	}

	internal static string PathOf(Transform t)
	{
		string text = ((Object)t).name;
		while ((Object)(object)t.parent != (Object)null)
		{
			t = t.parent;
			text = ((Object)t).name + "/" + text;
		}
		return text;
	}

	private void RefreshPortData()
	{
		if (Time.unscaledTime < nextPortScan && mapPorts.Count > 0)
		{
			return;
		}
		nextPortScan = Time.unscaledTime + 30f;
		mapPorts.Clear();
		try
		{
			Port[] array = Resources.FindObjectsOfTypeAll<Port>();
			foreach (Port val in array)
			{
				if ((Object)(object)val == (Object)null)
				{
					continue;
				}
				Scene scene = ((Component)val).gameObject.scene;
				if (scene.IsValid())
				{
					string text = F<string>(val, "portName");
					if (string.IsNullOrEmpty(text))
					{
						text = CleanRegionName(((Object)((Component)val).gameObject).name);
					}
					mapPorts.Add(new MapPort
					{
						Name = text,
						Real = ToReal(((Component)val).transform.position)
					});
				}
			}
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("Port scan: " + ex.Message));
		}
	}

	private string PlayerStatus(GhostBoat g)
	{
		RefreshPortData();
		Vector3 lastRealPosition = g.LastRealPosition;
		string text = "";
		float num = float.MaxValue;
		for (int i = 0; i < mapPorts.Count; i++)
		{
			float num2 = Vector2.Distance(new Vector2(lastRealPosition.x, lastRealPosition.z), new Vector2(mapPorts[i].Real.x, mapPorts[i].Real.z));
			if (num2 < num)
			{
				num = num2;
				text = mapPorts[i].Name;
			}
		}
		if (g.PlayerOffBoat || !g.HasBoat)
		{
			if (g.IsSwimming)
			{
				if (!(num < 400f))
				{
					return "Swimming";
				}
				return "Swimming near " + text;
			}
			if (!(num < 300f))
			{
				return "On foot";
			}
			return "On land at " + text;
		}
		float num3 = g.EstimatedSpeed() * 1.944f;
		if (num3 < 0.7f)
		{
			if (num < 150f)
			{
				return "Docked at " + text;
			}
			if (num < 800f)
			{
				return "Stopped near " + text;
			}
			return "Anchored at sea";
		}
		return "Sailing " + num3.ToString("0.0") + " kn" + ((num < 800f) ? (" near " + text) : "");
	}

	private void AddNpcObj(HashSet<GameObject> set, Component c)
	{
		if ((Object)(object)c != (Object)null)
		{
			set.Add(c.gameObject);
		}
	}

	private void AddNpcHorizon(HashSet<GameObject> set, object ctrl)
	{
		if (ctrl == null)
		{
			return;
		}
		try
		{
			Object val = F<Object>(ctrl, "horizon");
			GameObject val2 = (GameObject)(object)((val is GameObject) ? val : null);
			if ((Object)(object)val2 == (Object)null)
			{
				Component val3 = (Component)(object)((val is Component) ? val : null);
				if ((Object)(object)val3 != (Object)null)
				{
					val2 = val3.gameObject;
				}
			}
			if ((Object)(object)val2 != (Object)null)
			{
				set.Add(val2);
			}
		}
		catch
		{
		}
	}

	private void ScanNpcBoats()
	{
		HashSet<GameObject> hashSet = new HashSet<GameObject>();
		SaveLoadManager instance = SaveLoadManager.instance;
		if ((Object)(object)instance != (Object)null)
		{
			NPCBoatController[] array = F<NPCBoatController[]>(instance, "npcBoats");
			if (array != null)
			{
				for (int i = 0; i < array.Length; i++)
				{
					AddNpcObj(hashSet, (Component)(object)array[i]);
					AddNpcHorizon(hashSet, array[i]);
				}
			}
			TraderBoat[] array2 = F<TraderBoat[]>(instance, "traderBoats");
			if (array2 != null)
			{
				for (int j = 0; j < array2.Length; j++)
				{
					AddNpcObj(hashSet, (Component)(object)array2[j]);
				}
			}
		}
		NPCBoatController[] array3 = Resources.FindObjectsOfTypeAll<NPCBoatController>();
		foreach (NPCBoatController val in array3)
		{
			if (!((Object)(object)val == (Object)null))
			{
				Scene scene = ((Component)val).gameObject.scene;
				if (scene.IsValid())
				{
					AddNpcObj(hashSet, (Component)(object)val);
					AddNpcHorizon(hashSet, val);
				}
			}
		}
		NPCFishingBoat[] array4 = Object.FindObjectsOfType<NPCFishingBoat>();
		foreach (NPCFishingBoat c in array4)
		{
			AddNpcObj(hashSet, (Component)(object)c);
		}
		BoatRefs[] array5 = Object.FindObjectsOfType<BoatRefs>();
		foreach (BoatRefs val2 in array5)
		{
			if ((Object)(object)val2 != (Object)null && ((Object)val2).name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				hashSet.Add(((Component)val2).gameObject);
			}
		}
		GameObject[] array6 = (GameObject[])(object)new GameObject[hashSet.Count];
		hashSet.CopyTo(array6);
		npcBoatObjs = array6;
		List<GameObject> list = new List<GameObject>();
		foreach (GameObject key in npcCache.Keys)
		{
			if ((Object)(object)key == (Object)null)
			{
				list.Add(key);
			}
		}
		for (int l = 0; l < list.Count; l++)
		{
			npcCache.Remove(list[l]);
		}
	}

	private void DisableNpcParts(NpcCache c)
	{
		Renderer[] r = c.R;
		if (r != null)
		{
			foreach (Renderer val in r)
			{
				if ((Object)(object)val != (Object)null && val.enabled)
				{
					val.enabled = false;
					npcTouched.Add((Object)(object)val);
				}
			}
		}
		Collider[] c2 = c.C;
		if (c2 != null)
		{
			foreach (Collider val2 in c2)
			{
				if ((Object)(object)val2 != (Object)null && val2.enabled)
				{
					val2.enabled = false;
					npcTouched.Add((Object)(object)val2);
				}
			}
		}
		AudioSource[] a = c.A;
		if (a != null)
		{
			foreach (AudioSource val3 in a)
			{
				if ((Object)(object)val3 != (Object)null && ((Behaviour)val3).enabled)
				{
					((Behaviour)val3).enabled = false;
					npcTouched.Add((Object)(object)val3);
				}
			}
		}
		Behaviour[] m = c.M;
		if (m == null)
		{
			return;
		}
		foreach (Behaviour val4 in m)
		{
			if ((Object)(object)val4 != (Object)null && val4.enabled)
			{
				val4.enabled = false;
				npcTouched.Add((Object)(object)val4);
			}
		}
	}

	private void NpcPreCull(Camera cam)
	{
		if (!HideNpcActive || npcCache.Count == 0)
		{
			return;
		}
		foreach (KeyValuePair<GameObject, NpcCache> item in npcCache)
		{
			if ((Object)(object)item.Key != (Object)null && item.Key.activeInHierarchy)
			{
				DisableNpcParts(item.Value);
			}
		}
	}

	private void HideNpcBoats()
	{
		if (!HideNpcActive || (!IsHost && !IsClient))
		{
			return;
		}
		float unscaledTime = Time.unscaledTime;
		if (!npcCullHooked)
		{
			Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine((Delegate)(object)Camera.onPreCull, (Delegate)new Camera.CameraCallback(NpcPreCull));
			npcCullHooked = true;
		}
		if (unscaledTime >= nextNpcHide)
		{
			nextNpcHide = unscaledTime + 5f;
			try
			{
				ScanNpcBoats();
			}
			catch (Exception ex)
			{
				Logger.LogWarning((object)("HideNpcBoats: " + ex.Message));
			}
		}
		for (int i = 0; i < npcBoatObjs.Length; i++)
		{
			GameObject val = npcBoatObjs[i];
			if (!((Object)(object)val == (Object)null) && val.activeInHierarchy)
			{
				if (!npcCache.TryGetValue(val, out var value))
				{
					value = new NpcCache();
					npcCache[val] = value;
				}
				if (unscaledTime >= value.Refresh)
				{
					value.Refresh = unscaledTime + 3f;
					value.R = val.GetComponentsInChildren<Renderer>(true);
					value.C = val.GetComponentsInChildren<Collider>(true);
					value.A = val.GetComponentsInChildren<AudioSource>(true);
					List<Behaviour> npcCrest = new List<Behaviour>();
					MonoBehaviour[] npcMonos = val.GetComponentsInChildren<MonoBehaviour>(true);
					foreach (MonoBehaviour npcMono in npcMonos)
					{
						if ((Object)(object)npcMono != (Object)null && ((object)npcMono).GetType().Namespace == "Crest")
						{
							npcCrest.Add((Behaviour)(object)npcMono);
						}
					}
					value.M = npcCrest.ToArray();
				}
				DisableNpcParts(value);
			}
		}
	}

	private void RestoreNpcBoats()
	{
		if (npcCullHooked)
		{
			Camera.onPreCull = (Camera.CameraCallback)Delegate.Remove((Delegate)(object)Camera.onPreCull, (Delegate)new Camera.CameraCallback(NpcPreCull));
			npcCullHooked = false;
		}
		foreach (Object item in npcTouched)
		{
			if (item == (Object)null)
			{
				continue;
			}
			Renderer val = (Renderer)(object)((item is Renderer) ? item : null);
			if ((Object)(object)val != (Object)null)
			{
				val.enabled = true;
				continue;
			}
			Collider val2 = (Collider)(object)((item is Collider) ? item : null);
			if ((Object)(object)val2 != (Object)null)
			{
				val2.enabled = true;
				continue;
			}
			Behaviour val3 = (Behaviour)(object)((item is Behaviour) ? item : null);
			if ((Object)(object)val3 != (Object)null)
			{
				val3.enabled = true;
			}
		}
		npcTouched.Clear();
		npcCache.Clear();
		npcBoatObjs = (GameObject[])(object)new GameObject[0];
	}

	private void WarpGuard()
	{
		bool warping = Warping;
		if (warping && !sleepWarpActive)
		{
			BeginSleepProtect();
		}
		else if (!warping && sleepWarpActive)
		{
			EndSleepProtect();
		}
		sleepWarpActive = warping;
		wasWarping = warping;
	}

	private void BeginSleepProtect()
	{
		sleepSnap = null;
		if (!IsHost && !IsWorldAuthority && !IsRegionAuthority)
		{
			return;
		}
		try
		{
			Sun sun = Sun.sun;
			if ((Object)(object)sun == (Object)null)
			{
				return;
			}
			SleepSnapshot sleepSnapshot = new SleepSnapshot
			{
				AbsTime = (double)GameState.day * 24.0 + (double)sun.globalTime,
				Timescale = sun.timescale,
				RealStart = Time.realtimeSinceStartup,
				Wind = Wind.currentWind,
				BaseWind = Wind.currentBaseWind
			};
			Wind instance = Wind.instance;
			if ((Object)(object)instance != (Object)null)
			{
				sleepSnapshot.WindTarget = F<Vector3>(instance, "currentWindTarget");
				sleepSnapshot.GustTarget = F<Vector3>(instance, "currentGustTarget");
			}
			WanderingStorm[] array = (((Object)(object)WeatherStorms.instance != (Object)null) ? F<WanderingStorm[]>(WeatherStorms.instance, "storms") : null);
			if (array != null)
			{
				sleepSnapshot.StormsReal = (Vector3[])(object)new Vector3[array.Length];
				for (int i = 0; i < array.Length; i++)
				{
					if ((Object)(object)array[i] != (Object)null)
					{
						sleepSnapshot.StormsReal[i] = ToReal(((Component)array[i]).transform.position);
					}
				}
			}
			sleepSnap = sleepSnapshot;
			Logger.LogInfo((object)"Sleep: shared world protected.");
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("BeginSleepProtect: " + ex.Message));
		}
	}

	private void EndSleepProtect()
	{
		SleepSnapshot sleepSnapshot = sleepSnap;
		sleepSnap = null;
		if (sleepSnapshot == null)
		{
			return;
		}
		try
		{
			Sun sun = Sun.sun;
			if ((Object)(object)sun != (Object)null)
			{
				double num = sleepSnapshot.AbsTime + (double)((Time.realtimeSinceStartup - sleepSnapshot.RealStart) * sleepSnapshot.Timescale);
				sun.globalTime = (float)(num - (double)(GameState.day = (int)Math.Floor(num / 24.0)) * 24.0);
			}
			Wind.currentWind = sleepSnapshot.Wind;
			Wind.currentBaseWind = sleepSnapshot.BaseWind;
			Wind instance = Wind.instance;
			if ((Object)(object)instance != (Object)null)
			{
				SetF(instance, "currentWindTarget", sleepSnapshot.WindTarget);
				SetF(instance, "currentGustTarget", sleepSnapshot.GustTarget);
			}
			WanderingStorm[] array = (((Object)(object)WeatherStorms.instance != (Object)null) ? F<WanderingStorm[]>(WeatherStorms.instance, "storms") : null);
			if (array != null && sleepSnapshot.StormsReal != null)
			{
				for (int i = 0; i < array.Length && i < sleepSnapshot.StormsReal.Length; i++)
				{
					if ((Object)(object)array[i] != (Object)null)
					{
						((Component)array[i]).transform.position = ToLocal(sleepSnapshot.StormsReal[i]);
					}
				}
			}
			Logger.LogInfo((object)"Sleep: clock, wind and storms restored.");
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("EndSleepProtect: " + ex.Message));
		}
	}

	private void SendWorld()
	{
		if (net == null || sleepWarpActive)
		{
			return;
		}
		Sun sun = Sun.sun;
		if (!((Object)(object)sun == (Object)null))
		{
			writer.Reset();
			writer.Put((byte)2);
			writer.Put(sun.globalTime);
			writer.Put(GameState.day);
			writer.Put(sun.timescale);
			if (IsHost)
			{
				net.SendToAll(writer, DeliveryMethod.Unreliable);
			}
			else if (serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected)
			{
				SecureSend(writer, DeliveryMethod.Unreliable);
			}
		}
	}

	private void SendRegionWeather()
	{
		if (net == null || sleepWarpActive)
		{
			return;
		}
		writer.Reset();
		writer.Put((byte)14);
		Wind instance = Wind.instance;
		Write(writer, Wind.currentBaseWind);
		Write(writer, ((Object)(object)instance != (Object)null) ? F<Vector3>(instance, "currentWindTarget") : Wind.currentWind);
		Write(writer, ((Object)(object)instance != (Object)null) ? F<Vector3>(instance, "currentGustTarget") : Wind.currentWind);
		WanderingStorm[] array = (((Object)(object)WeatherStorms.instance != (Object)null) ? F<WanderingStorm[]>(WeatherStorms.instance, "storms") : null);
		int num = ((array != null) ? Mathf.Min(array.Length, 64) : 0);
		writer.Put((byte)num);
		for (int i = 0; i < num; i++)
		{
			bool flag = (Object)(object)array[i] != (Object)null;
			writer.Put(flag);
			if (flag)
			{
				Write(writer, ToReal(((Component)array[i]).transform.position));
			}
		}
		if (IsHost)
		{
			net.SendToAll(writer, DeliveryMethod.Unreliable);
		}
		else if (serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected)
		{
			SecureSend(writer, DeliveryMethod.Unreliable);
		}
	}

	private void ApplyWorld(NetPacketReader r)
	{
		float num = r.GetFloat();
		int num2 = r.GetInt();
		float num3 = r.GetFloat();
		hasTimeTarget = true;
		tgtGlobalTime = num;
		tgtDay = num2;
		tgtTimescale = num3;
		tgtRecvAt = Time.unscaledTime;
		if (r.AvailableBytes >= 8)
		{
			double srvT = r.GetDouble();
			double cand = srvT - (double)Time.realtimeSinceStartup;
			if (!hasOceanT || Math.Abs(cand - oceanOffset) > 2.0)
			{
				oceanOffset = cand;
			}
			else
			{
				oceanOffset += (cand - oceanOffset) * 0.05;
			}
			hasOceanT = true;
			oceanRecvAt = Time.unscaledTime;
		}
	}

	private float nextStatusLog;

	private void StatusLog()
	{
		if ((!IsClient && !IsHost) || Time.unscaledTime < nextStatusLog)
		{
			return;
		}
		nextStatusLog = Time.unscaledTime + 60f;
		try
		{
			Logger.LogInfo((object)("[status] rtt=" + ((serverPeer != null) ? (serverPeer.Ping * 2).ToString() : "-") + "ms fps=" + Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)) + " ghosts=" + ghosts.Count + " region=" + GetLocalPlayerArchipelago() + " wind=" + Wind.currentWind.magnitude.ToString("0.0") + " oceanSync=" + oceanInstalled));
		}
		catch (Exception ex)
		{
			Logger.LogWarning((object)("status log failed: " + ex.Message));
		}
	}

	private bool hasOceanT;

	private double oceanOffset;

	private float oceanRecvAt;

	private Component oceanProvider;

	private bool oceanInstalled;

	private Object oceanOriginalProvider;

	private void OceanTimeSync()
	{
		try
		{
			Crest.OceanRenderer ocean = Crest.OceanRenderer.Instance;
			bool want = cfgOceanSync.Value && IsClient && hasOceanT && Time.unscaledTime - oceanRecvAt < 3f && (Object)(object)ocean != (Object)null;
			if (want)
			{
				if (!oceanInstalled)
				{
					oceanOriginalProvider = F<Object>(ocean, "_timeProvider");
					if ((Object)(object)oceanProvider == (Object)null)
					{
						oceanProvider = (Component)(object)((Component)ocean).gameObject.AddComponent<SyncedOceanTime>();
					}
					SetF(ocean, "_timeProvider", oceanProvider);
					oceanInstalled = true;
				}
				SyncedOceanTime.Offset = oceanOffset;
			}
			else if (oceanInstalled)
			{
				if ((Object)(object)ocean != (Object)null)
				{
					SetF(ocean, "_timeProvider", oceanOriginalProvider);
				}
				oceanInstalled = false;
				if (!IsClient)
				{
					hasOceanT = false;
				}
			}
		}
		catch (Exception ex)
		{
			oceanInstalled = false;
			hasOceanT = false;
			Logger.LogWarning((object)("Ocean time sync disabled: " + ex.Message));
		}
	}

	private static float NearestActiveStormDistance()
	{
		float best = 999999f;
		WanderingStorm[] storms = (((Object)(object)WeatherStorms.instance != (Object)null) ? F<WanderingStorm[]>(WeatherStorms.instance, "storms") : null);
		Camera cam = Camera.main;
		if (storms == null || (Object)(object)cam == (Object)null)
		{
			return best;
		}
		foreach (WanderingStorm st in storms)
		{
			if ((Object)(object)st == (Object)null || !F<bool>(st, "active"))
			{
				continue;
			}
			Vector3 d = ((Component)st).transform.position - ((Component)cam).transform.position;
			d.y = 0f;
			best = Mathf.Min(best, d.magnitude);
		}
		return best;
	}

	private void ApplyRegionWeather(NetPacketReader r)
	{
		Vector3 currentBaseWind = ReadV3(r);
		Vector3 val = ReadV3(r);
		Vector3 val2 = ReadV3(r);
		int num = r.GetByte();
		Vector3[] array = (Vector3[])(object)new Vector3[num];
		bool[] array2 = new bool[num];
		for (int i = 0; i < num; i++)
		{
			array2[i] = r.GetBool();
			if (array2[i])
			{
				array[i] = ReadV3(r);
			}
		}
		lastRegionWeatherAt = Time.unscaledTime;
		float num5 = currentBaseWind.magnitude;
		if (num5 > 0.001f)
		{
			float num6 = 26f * Mathf.InverseLerp(13000f, 500f, NearestActiveStormDistance());
			num6 += num5 * Mathf.InverseLerp(1500f, 4000f, SF<float>(typeof(GameState), "distanceToLand")) * 0.66f;
			if (num6 > 20f)
			{
				num6 = 20f;
			}
			float num7 = ((val.sqrMagnitude > 0.0001f) ? (val2.magnitude / val.magnitude) : 1f);
			val = currentBaseWind.normalized * (num5 + num6);
			val2 = val * num7;
		}
		Wind instance = Wind.instance;
		if ((Object)(object)instance != (Object)null)
		{
			windOverridden = true;
			Wind.currentBaseWind = currentBaseWind;
			SetF(instance, "currentWindTarget", val);
			SetF(instance, "currentGustTarget", val2);
			SetF(instance, "timer", 1000f);
			SetF(instance, "gustTimer", 1000f);
		}
		WanderingStorm[] array3 = (((Object)(object)WeatherStorms.instance != (Object)null) ? F<WanderingStorm[]>(WeatherStorms.instance, "storms") : null);
		if (array3 == null)
		{
			return;
		}
		for (int pd = 0; pd < array3.Length; pd++)
		{
			if ((Object)(object)array3[pd] != (Object)null && Mathf.Abs(F<float>(array3[pd], "particlesDistance") - 7000f) > 1f)
			{
				SetF(array3[pd], "particlesDistance", 7000f);
			}
		}
		if (stormTargets == null || stormTargets.Length != array3.Length)
		{
			stormTargets = (Vector3[])(object)new Vector3[array3.Length];
			stormFirst = true;
		}
		for (int j = 0; j < array3.Length && j < num; j++)
		{
			if (array2[j] && !((Object)(object)array3[j] == (Object)null))
			{
				Vector3 val3 = ToLocal(array[j]);
				val3.y = ((Component)array3[j]).transform.position.y;
				stormTargets[j] = val3;
				if (stormFirst)
				{
					((Component)array3[j]).transform.position = stormTargets[j];
				}
			}
		}
		stormFirst = false;
	}

	private void ResetRegionWeather()
	{
		ReleaseWindTimers();
		windOverridden = false;
		stormTargets = null;
		stormFirst = true;
	}

	private static void ReleaseWindTimers()
	{
		Wind instance = Wind.instance;
		if (!((Object)(object)instance == (Object)null))
		{
			float num = F<float>(instance, "changeTimer");
			float num2 = F<float>(instance, "gustChangeTimer");
			SetF(instance, "timer", Random.Range(Mathf.Max(5f, num * 0.5f), Mathf.Max(10f, num * 2f)));
			SetF(instance, "gustTimer", Random.Range(Mathf.Max(3f, num2 * 0.5f), Mathf.Max(6f, num2 * 2f)));
		}
	}

	private void SmoothWorld(float dt)
	{
		if (!IsClient)
		{
			return;
		}
		if (!IsWorldAuthority && hasTimeTarget && (Object)(object)Sun.sun != (Object)null && !sleepWarpActive && !GameState.sleeping)
		{
			Sun sun = Sun.sun;
			float num = (Time.unscaledTime - tgtRecvAt) * Mathf.Max(0f, tgtTimescale);
			double num2 = (double)tgtDay * 24.0 + (double)tgtGlobalTime + (double)num;
			double num3 = (double)GameState.day * 24.0 + (double)sun.globalTime;
			double num4 = num2 - num3;
			if (Math.Abs(num4) > 1.0)
			{
				sun.globalTime = (float)(num2 - (double)(GameState.day = (int)Math.Floor(num2 / 24.0)) * 24.0);
			}
			else if (Math.Abs(num4) > 0.002)
			{
				float num5 = sun.globalTime + (float)num4 * Mathf.Clamp01(dt * 1.5f);
				if (num5 >= 24f)
				{
					num5 -= 24f;
				}
				else if (num5 < 0f)
				{
					num5 += 24f;
				}
				sun.globalTime = num5;
			}
		}
		if (!IsRegionAuthority && windOverridden && Time.unscaledTime - lastRegionWeatherAt > 3f)
		{
			ResetRegionWeather();
		}
		if (!IsRegionAuthority && windOverridden && (Object)(object)Wind.instance != (Object)null)
		{
			SetF(Wind.instance, "timer", 1000f);
			SetF(Wind.instance, "gustTimer", 1000f);
		}
		if (IsRegionAuthority || stormTargets == null || !((Object)(object)WeatherStorms.instance != (Object)null))
		{
			return;
		}
		WanderingStorm[] array = F<WanderingStorm[]>(WeatherStorms.instance, "storms");
		if (array == null)
		{
			return;
		}
		float num6 = (sleepWarpActive ? 1f : Mathf.Clamp01(dt * 0.8f));
		for (int i = 0; i < array.Length && i < stormTargets.Length; i++)
		{
			if (!((Object)(object)array[i] == (Object)null))
			{
				Transform transform = ((Component)array[i]).transform;
				Vector3 gap = stormTargets[i] - transform.position;
				gap.y = 0f;
				transform.position = ((gap.sqrMagnitude > 9000000f) ? stormTargets[i] : Vector3.Lerp(transform.position, stormTargets[i], num6));
			}
		}
	}

	private void ResetWorldSync()
	{
		if (windOverridden)
		{
			ReleaseWindTimers();
		}
		windOverridden = false;
		hasTimeTarget = false;
		stormTargets = null;
		stormFirst = true;
		IsRegionAuthority = false;
		reportedRegion = "";
		wasWarping = false;
		sleepWarpActive = false;
		sleepSnap = null;
	}

	private void DumpAll()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("=== Sailwind \"MMO\" dump " + DateTime.Now.ToString("s") + " (v" + ModVersion + ", P" + ProtocolVersion + ") ===");
			stringBuilder.AppendLine("Host=" + IsHost + " Client=" + IsClient + " WorldAuthority=" + IsWorldAuthority + " Admin=" + IsAdmin);
			stringBuilder.AppendLine("Steam: " + steamBackendMode + " id=" + LocalSteamId64);
			stringBuilder.AppendLine("Server: " + ((IsClient && serverPeer != null) ? (serverPeer.EndPoint.ToString() + " rtt=" + serverPeer.Ping * 2 + "ms") : "none") + " Region=" + GetLocalPlayerArchipelago() + " Ghosts=" + ghosts.Count);
			stringBuilder.AppendLine("--- Last Sailwind \"MMO\" log lines ---");
			stringBuilder.AppendLine(MpLogRing.Dump());
			stringBuilder.AppendLine("--- end log ---");
			stringBuilder.AppendLine("timeScale=" + Time.timeScale + " fixedDelta=" + Time.fixedDeltaTime);
			stringBuilder.AppendLine("Sun: " + (((Object)(object)Sun.sun != (Object)null) ? (Sun.sun.globalTime.ToString("F2") + " dia " + GameState.day) : "null"));
			Vector3 currentWind = Wind.currentWind;
			string text = currentWind.ToString();
			currentWind = Wind.currentBaseWind;
			stringBuilder.AppendLine("Wind: " + text + " base " + currentWind.ToString());
			stringBuilder.AppendLine("FPS(now): " + (1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)).ToString("F0") + "  water=" + PlayerNeeds.water.ToString("F1") + " food=" + PlayerNeeds.food.ToString("F1") + "  drainScale=" + NeedsDrainPatch.LastScale.ToString("F2"));
			stringBuilder.AppendLine("Chat lines: " + chatLines.Count + "  muted: " + mutedIds.Count);
			try
			{
				Font[] array = Resources.FindObjectsOfTypeAll<Font>();
				List<string> list = new List<string>();
				Font[] array2 = array;
				foreach (Font val in array2)
				{
					if ((Object)(object)val != (Object)null)
					{
						list.Add(((Object)val).name);
					}
				}
				stringBuilder.AppendLine("Fonts in game: " + string.Join(", ", list.ToArray()));
			}
			catch
			{
			}
			Transform myBoatTransform = GetMyBoatTransform();
			stringBuilder.AppendLine("\n--- My boat: " + (((Object)(object)myBoatTransform != (Object)null) ? PathOf(myBoatTransform) : "NONE") + " ---");
			string text2 = BuildBoatSignature();
			stringBuilder.AppendLine("Signature: " + text2);
			stringBuilder.AppendLine("Cached sails: " + cachedSails.Count);
			for (int j = 0; j < cachedSails.Count; j++)
			{
				Sail val2 = cachedSails[j];
				if ((Object)(object)val2 == (Object)null)
				{
					stringBuilder.AppendLine("  sail " + j + ": <destruida>");
					continue;
				}
				stringBuilder.AppendLine("  sail " + j + ": " + ((Object)val2).name + " mast=" + (((Object)(object)((Component)val2).transform.parent != (Object)null) ? ((Object)((Component)val2).transform.parent).name : "?") + " prefab=" + val2.prefabIndex + " unroll=" + F<float>(val2, "currentUnroll").ToString("F2") + " color=" + F<int>(val2, "activeColor"));
			}
			stringBuilder.AppendLine("\n--- Ghosts (" + ghosts.Count + ") ---");
			foreach (GhostBoat value in ghosts.Values)
			{
				stringBuilder.AppendLine(value.DebugInfo());
				stringBuilder.AppendLine("    sig: " + value.BoatSig);
			}
			DumpCameras(stringBuilder);
			if ((Object)(object)myBoatTransform != (Object)null)
			{
				stringBuilder.AppendLine("\n--- My boat hierarchy ---");
				DumpTree(myBoatTransform, 0, 6, stringBuilder);
			}
			string text3 = Path.Combine(Paths.BepInExRootPath, "SailwindMP_dump.txt");
			File.WriteAllText(text3, stringBuilder.ToString());
			Logger.LogInfo((object)("Dump saved to " + text3));
		}
		catch (Exception ex)
		{
			Logger.LogError((object)("DumpAll: " + ex));
		}
	}

	// Used to diagnose the game menu (press F11 with the menu open)
	private static void DumpCameras(StringBuilder sb)
	{
		sb.AppendLine("\n--- Cameras ---");
		Camera main = Camera.main;
		sb.AppendLine("thirdPerson=" + BoatCamera.on + " vr=" + Settings.VRLookEnabled + " menuFollow=" + MenuFollow.IsOpen + " timeScale=" + Time.timeScale);
		foreach (Camera cam in Camera.allCameras)
		{
			Transform t = ((Component)cam).transform;
			string path = ((Object)t).name;
			for (Transform p = t.parent; (Object)(object)p != (Object)null; p = p.parent)
			{
				path = ((Object)p).name + "/" + path;
			}
			Vector3 fromMain = ((Object)(object)main != (Object)null) ? ((Component)main).transform.InverseTransformPoint(t.position) : Vector3.zero;
			sb.AppendLine((((Object)(object)cam == (Object)(object)main) ? "* " : "  ") + path + " fromMain=" + fromMain.ToString("F3") + " euler=" + t.eulerAngles.ToString("F1") + " fov=" + cam.fieldOfView.ToString("0.#") + " depth=" + cam.depth + " mask=0x" + cam.cullingMask.ToString("X"));
		}
		StartMenu menu = Object.FindObjectOfType<StartMenu>();
		if ((Object)(object)menu != (Object)null && (Object)(object)main != (Object)null)
		{
			Transform m = ((Component)menu).transform;
			sb.AppendLine("menu layer=" + ((Component)menu).gameObject.layer + " fromMain=" + ((Component)main).transform.InverseTransformPoint(m.position).ToString("F3") + " parent=" + (((Object)(object)m.parent != (Object)null) ? ((Object)m.parent).name : "-"));
		}
	}

	private static void DumpTree(Transform t, int depth, int maxDepth, StringBuilder sb)
	{
		Component[] components = ((Component)t).GetComponents<Component>();
		List<string> list = new List<string>();
		for (int i = 0; i < components.Length; i++)
		{
			if ((Object)(object)components[i] != (Object)null && !(components[i] is Transform))
			{
				list.Add(((object)components[i]).GetType().Name);
			}
		}
		sb.Append(new string(' ', depth * 2)).Append(((Object)t).name).Append(((Component)t).gameObject.activeSelf ? "" : " [inactive]");
		if (list.Count > 0)
		{
			sb.Append("  {").Append(string.Join(",", list.ToArray())).Append("}");
		}
		sb.AppendLine();
		if (depth < maxDepth)
		{
			for (int j = 0; j < t.childCount; j++)
			{
				DumpTree(t.GetChild(j), depth + 1, maxDepth, sb);
			}
		}
	}
}

public class SyncedOceanTime : Crest.TimeProviderBase
{
	public static double Offset;

	public override float CurrentTime => (float)((double)Time.realtimeSinceStartup + Offset);

	public override float DeltaTime => Time.deltaTime;

	public override float DeltaTimeDynamics => Time.deltaTime;
}

// Keeps the last Sailwind MP log lines in memory so the F11 dump can include them.
public class MpLogRing : BepInEx.Logging.ILogListener, IDisposable
{
	private static readonly Queue<string> Lines = new Queue<string>();

	public void LogEvent(object sender, BepInEx.Logging.LogEventArgs eventArgs)
	{
		if (eventArgs.Source == null || eventArgs.Source.SourceName != "Sailwind \"MMO\"")
		{
			return;
		}
		lock (Lines)
		{
			Lines.Enqueue(DateTime.Now.ToString("HH:mm:ss") + " [" + eventArgs.Level + "] " + eventArgs.Data);
			while (Lines.Count > 200)
			{
				Lines.Dequeue();
			}
		}
	}

	private static string lastUnity = "";

	private static int unityCount;

	public static void OnUnityLog(string condition, string stackTrace, LogType type)
	{
		if (type != LogType.Error && type != LogType.Exception)
		{
			return;
		}
		string text = condition.Length > 300 ? condition.Substring(0, 300) : condition;
		if (text == lastUnity)
		{
			return;
		}
		lastUnity = text;
		if (++unityCount > 400)
		{
			return;
		}
		string top = "";
		if (type == LogType.Exception && !string.IsNullOrEmpty(stackTrace))
		{
			int nl = stackTrace.IndexOf('\n');
			top = " @ " + (nl > 0 ? stackTrace.Substring(0, nl) : stackTrace);
		}
		lock (Lines)
		{
			Lines.Enqueue(DateTime.Now.ToString("HH:mm:ss") + " [Unity " + type + "] " + text + top);
			while (Lines.Count > 200)
			{
				Lines.Dequeue();
			}
		}
	}

	public static string Dump()
	{
		lock (Lines)
		{
			return string.Join("\n", Lines.ToArray());
		}
	}

	public void Dispose()
	{
	}
}

// Online, the game never stops: opening the game menu must not freeze the boat and the waves.
[HarmonyPatch(typeof(StartMenu), "GameToSettings")]
internal static class NoPausePatch
{
	private static void Postfix(StartMenu __instance)
	{
		MPPlugin instance = MPPlugin.Instance;
		if ((Object)(object)instance == (Object)null || !(MPPlugin.IsClient || MPPlugin.IsHost))
		{
			return;
		}
		float stored = (float)AccessTools.Field(typeof(StartMenu), "unpausedTimescale").GetValue(__instance);
		Time.timeScale = ((stored > 0f) ? stored : 1f);
		Physics.autoSyncTransforms = true;
		MenuFollow.Begin(__instance);
	}
}

// Online, time keeps running while the menu is open, so the player may fall asleep or wake up
// behind it. Closing it must keep the current state, not the one from when it was opened.
[HarmonyPatch(typeof(StartMenu), "SettingsToGame")]
internal static class MenuClosePatch
{
	private static void Prefix(StartMenu __instance)
	{
		if (!(MPPlugin.IsClient || MPPlugin.IsHost))
		{
			return;
		}
		AccessTools.Field(typeof(StartMenu), "unpausedTimescale").SetValue(__instance, Time.timeScale);
		if (!GameState.sleeping && !GameState.inBed)
		{
			AccessTools.Field(typeof(StartMenu), "unpausedLookEnabled").SetValue(__instance, true);
		}
	}
}

// The mouse cursor tests the menu buttons during LateUpdate. Put the menu where it will be drawn
// before that test, otherwise on a moving boat the click lands beside the button.
[HarmonyPatch(typeof(MouseButtonPointer), "DoRaycast")]
internal static class MenuCursorPatch
{
	private static void Prefix()
	{
		if (MenuFollow.IsOpen)
		{
			MenuFollow.ApplyForCursor();
			Physics.SyncTransforms();
		}
	}
}

// 7: the game menu used to pause food, water and sleep. Online time keeps running, but they still stop.
[HarmonyPatch(typeof(PlayerNeeds), "LateUpdate")]
internal static class MenuNeedsPatch
{
	private static bool Prefix()
	{
		return !((MPPlugin.IsClient || MPPlugin.IsHost) && MenuFollow.IsOpen && !GameState.sleeping);
	}
}

// The game places its menu in the world once, when it opens. Without the pause the boat sails away
// from it, so while online the menu keeps the same position relative to the player.
internal static class MenuFollow
{
	private static StartMenu menu;

	private static Transform anchor;

	private static Vector3 localPos;

	private static Quaternion localRot;

	private static GameObject[] panels;

	private static bool hooked;

	public static void Begin(StartMenu startMenu)
	{
		Camera main = Camera.main;
		if ((Object)(object)main == (Object)null)
		{
			return;
		}
		Transform transform = ((Component)main).transform;
		// Flat screen: the menu is drawn only by the UI camera, a separate object that can trail the main one in
		// third person, so follow the UI camera. VR: follow the body, so turning the head still works
		MouseButtonPointer pointer = MouseButtonPointer.instance;
		Camera ui = (Object)(object)pointer == (Object)null ? null : (AccessTools.Field(typeof(MouseButtonPointer), "uiCam").GetValue(pointer) as Camera);
		Transform val = (Object)(object)ui != (Object)null ? ((Component)ui).transform : transform;
		if (Settings.VRLookEnabled)
		{
			val = (Object)(object)transform.parent != (Object)null ? transform.parent : transform;
		}
		Transform transform2 = ((Component)startMenu).transform;
		if (val.IsChildOf(transform2))
		{
			return;
		}
		menu = startMenu;
		anchor = val;
		localPos = val.InverseTransformPoint(transform2.position);
		localRot = Quaternion.Inverse(val.rotation) * transform2.rotation;
		panels = (GameObject[])(object)new GameObject[3]
		{
			(GameObject)AccessTools.Field(typeof(StartMenu), "settingsUI").GetValue(startMenu),
			(GameObject)AccessTools.Field(typeof(StartMenu), "recoveryUI").GetValue(startMenu),
			(GameObject)AccessTools.Field(typeof(StartMenu), "confirmQuitUI").GetValue(startMenu)
		};
		if (!hooked)
		{
			hooked = true;
			// Just before drawing, after the boat and the camera have moved, so the menu does not shake
			Camera.onPreCull = (Camera.CameraCallback)Delegate.Combine(Camera.onPreCull, new Camera.CameraCallback(Follow));
		}
	}

	public static bool IsOpen => (Object)(object)menu != (Object)null;

	// The menu has a single position for every camera, so the mouse test and the drawing see it in the same place
	private static void Follow(Camera cam)
	{
		Apply();
		BlockWalking();
	}

	// Without the pause WASD would still walk the player around behind the menu
	private static bool walkingBlocked;

	private static void BlockWalking()
	{
		Behaviour walker = AccessTools.Field(typeof(Refs), "ovrController").GetValue(null) as Behaviour;
		if ((Object)(object)walker == (Object)null)
		{
			return;
		}
		if ((Object)(object)menu != (Object)null && (MPPlugin.IsClient || MPPlugin.IsHost))
		{
			if (walker.enabled)
			{
				walker.enabled = false;
				walkingBlocked = true;
			}
		}
		else if (walkingBlocked)
		{
			walkingBlocked = false;
			// Sleeping and beds manage this themselves
			if (!GameState.sleeping && !GameState.inBed)
			{
				walker.enabled = true;
			}
		}
	}

	public static void ApplyForCursor()
	{
		Apply();
	}

	private static void Apply()
	{
		if ((Object)(object)menu == (Object)null)
		{
			return;
		}
		bool open = false;
		for (int i = 0; i < panels.Length; i++)
		{
			open |= (Object)(object)panels[i] != (Object)null && panels[i].activeInHierarchy;
		}
		if (!open || (Object)(object)anchor == (Object)null)
		{
			menu = null;
			return;
		}
		Transform transform = ((Component)menu).transform;
		transform.position = anchor.TransformPoint(localPos);
		transform.rotation = anchor.rotation * localRot;
	}
}
