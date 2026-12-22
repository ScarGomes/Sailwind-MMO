using System;
using UnityEngine;

namespace SailwindMP;

public class AvatarLook
{
	private const byte Version = 1;

	private const int NS = 19;

	private const int NC = 10;

	public const int ByteSize = 50;

	public readonly sbyte[] P = new sbyte[19];

	public readonly Color32[] C = (Color32[])(object)new Color32[10];

	private static readonly int[] HatCounts = new int[4] { 0, 11, 4, 13 };

	public static readonly Color32[] SkinTones = (Color32[])(object)new Color32[8]
	{
		K(255, 214, 176),
		K(240, 190, 150),
		K(222, 164, 118),
		K(190, 130, 88),
		K(150, 98, 62),
		K(110, 70, 44),
		K(80, 50, 32),
		K(196, 214, 200)
	};

	public static readonly Color32[] HairTones = (Color32[])(object)new Color32[10]
	{
		K(28, 24, 22),
		K(58, 38, 26),
		K(98, 62, 36),
		K(128, 58, 32),
		K(214, 178, 108),
		K(236, 226, 200),
		K(150, 150, 152),
		K(238, 238, 238),
		K(172, 48, 30),
		K(62, 92, 162)
	};

	public static readonly Color32[] ClothTones = (Color32[])(object)new Color32[16]
	{
		K(232, 226, 210),
		K(212, 192, 152),
		K(172, 132, 92),
		K(112, 76, 46),
		K(62, 42, 30),
		K(36, 36, 40),
		K(122, 122, 128),
		K(162, 42, 36),
		K(204, 112, 42),
		K(216, 182, 62),
		K(72, 122, 62),
		K(42, 122, 116),
		K(52, 86, 152),
		K(32, 46, 92),
		K(102, 62, 132),
		K(192, 102, 132)
	};

	public static readonly Color32[] MetalTones = (Color32[])(object)new Color32[8]
	{
		K(152, 156, 166),
		K(92, 96, 106),
		K(162, 112, 62),
		K(212, 172, 72),
		K(202, 206, 212),
		K(172, 92, 62),
		K(52, 52, 58),
		K(186, 152, 72)
	};

	public bool Female => P[0] == 1;

	public int Get(LookSlot s)
	{
		return P[(int)s];
	}

	public void Set(LookSlot s, int v)
	{
		P[(int)s] = (sbyte)v;
		Clamp();
	}

	public int Min(LookSlot s)
	{
		if ((uint)(s - 3) <= 2u || (uint)(s - 13) <= 5u)
		{
			return -1;
		}
		return 0;
	}

	public int Max(LookSlot s)
	{
		bool female = Female;
		switch (s)
		{
		case LookSlot.Gender:
			return 1;
		case LookSlot.HeadNoElem:
			return 1;
		case LookSlot.Head:
			return ((P[1] == 1) ? 13 : 23) - 1;
		case LookSlot.Eyebrow:
			return (female ? 7 : 10) - 1;
		case LookSlot.FacialHair:
			if (!female)
			{
				return 17;
			}
			return -1;
		case LookSlot.Hair:
			return 37;
		case LookSlot.Torso:
			return 28;
		case LookSlot.Arms:
			return 18;
		case LookSlot.Hands:
			return 17;
		case LookSlot.Hips:
			return 28;
		case LookSlot.Legs:
			return 19;
		case LookSlot.HatType:
			return 3;
		case LookSlot.Hat:
		{
			int num = Mathf.Clamp((int)P[11], 0, 3);
			if (num != 0)
			{
				return HatCounts[num] - 1;
			}
			return 0;
		}
		case LookSlot.Back:
			return 14;
		case LookSlot.Shoulders:
			return 20;
		case LookSlot.Elbows:
			return 5;
		case LookSlot.HipsAtt:
			return 11;
		case LookSlot.Knees:
			return 10;
		case LookSlot.Ear:
			return 2;
		default:
			return 0;
		}
	}

	public void Clamp()
	{
		LookSlot[] array = new LookSlot[3]
		{
			LookSlot.Gender,
			LookSlot.HeadNoElem,
			LookSlot.HatType
		};
		foreach (LookSlot lookSlot in array)
		{
			P[(int)lookSlot] = (sbyte)Mathf.Clamp((int)P[(int)lookSlot], Min(lookSlot), Max(lookSlot));
		}
		for (int j = 0; j < 19; j++)
		{
			LookSlot s = (LookSlot)j;
			int num = Min(s);
			int num2 = Max(s);
			if (num2 < num)
			{
				num2 = num;
			}
			P[j] = (sbyte)Mathf.Clamp((int)P[j], num, num2);
		}
	}

	private static Color32 K(int r, int g, int b)
	{
		return new Color32((byte)r, (byte)g, (byte)b, byte.MaxValue);
	}

	public static Color32[] Palette(LookColor c)
	{
		switch (c)
		{
		case LookColor.Skin:
		case LookColor.Scar:
			return SkinTones;
		case LookColor.Hair:
		case LookColor.Stubble:
			return HairTones;
		case LookColor.MetalPrimary:
		case LookColor.MetalSecondary:
			return MetalTones;
		default:
			return ClothTones;
		}
	}

	public static AvatarLook Random(int seed)
	{
		System.Random random = new System.Random(seed);
		AvatarLook avatarLook = new AvatarLook();
		avatarLook.P[0] = (sbyte)random.Next(2);
		avatarLook.P[1] = 0;
		avatarLook.P[11] = (sbyte)((random.Next(5) == 0) ? random.Next(1, 4) : 0);
		LookSlot[] array = new LookSlot[7]
		{
			LookSlot.Head,
			LookSlot.Torso,
			LookSlot.Arms,
			LookSlot.Hands,
			LookSlot.Hips,
			LookSlot.Legs,
			LookSlot.Hat
		};
		foreach (LookSlot lookSlot in array)
		{
			avatarLook.P[(int)lookSlot] = (sbyte)random.Next(0, avatarLook.Max(lookSlot) + 1);
		}
		array = new LookSlot[2]
		{
			LookSlot.Eyebrow,
			LookSlot.Hair
		};
		foreach (LookSlot lookSlot2 in array)
		{
			avatarLook.P[(int)lookSlot2] = (sbyte)random.Next(0, avatarLook.Max(lookSlot2) + 1);
		}
		avatarLook.P[4] = (sbyte)((avatarLook.Female || random.Next(2) == 0) ? (-1) : random.Next(0, avatarLook.Max(LookSlot.FacialHair) + 1));
		array = new LookSlot[6]
		{
			LookSlot.Back,
			LookSlot.Shoulders,
			LookSlot.Elbows,
			LookSlot.HipsAtt,
			LookSlot.Knees,
			LookSlot.Ear
		};
		foreach (LookSlot lookSlot3 in array)
		{
			avatarLook.P[(int)lookSlot3] = (sbyte)((random.Next(4) == 0 && lookSlot3 != LookSlot.Ear) ? random.Next(0, avatarLook.Max(lookSlot3) + 1) : (-1));
		}
		Color32 val = SkinTones[random.Next(SkinTones.Length - 1)];
		Color32 val2 = HairTones[random.Next(HairTones.Length)];
		avatarLook.C[0] = val;
		avatarLook.C[1] = val2;
		avatarLook.C[2] = val2;
		avatarLook.C[3] = val;
		avatarLook.C[4] = ClothTones[random.Next(ClothTones.Length)];
		avatarLook.C[5] = ClothTones[random.Next(ClothTones.Length)];
		avatarLook.C[6] = ClothTones[3 + random.Next(3)];
		avatarLook.C[7] = ClothTones[2 + random.Next(3)];
		avatarLook.C[8] = MetalTones[random.Next(MetalTones.Length)];
		avatarLook.C[9] = MetalTones[random.Next(MetalTones.Length)];
		avatarLook.Clamp();
		return avatarLook;
	}

	public AvatarLook Clone()
	{
		AvatarLook avatarLook = new AvatarLook();
		Array.Copy(P, avatarLook.P, P.Length);
		Array.Copy(C, avatarLook.C, C.Length);
		return avatarLook;
	}

	public byte[] ToBytes()
	{
		byte[] array = new byte[50];
		array[0] = 1;
		for (int i = 0; i < 19; i++)
		{
			array[1 + i] = (byte)P[i];
		}
		for (int j = 0; j < 10; j++)
		{
			array[20 + j * 3] = C[j].r;
			array[21 + j * 3] = C[j].g;
			array[22 + j * 3] = C[j].b;
		}
		return array;
	}

	public static AvatarLook FromBytes(byte[] b)
	{
		if (b == null || b.Length < 50 || b[0] != 1)
		{
			return null;
		}
		AvatarLook avatarLook = new AvatarLook();
		for (int i = 0; i < 19; i++)
		{
			avatarLook.P[i] = (sbyte)b[1 + i];
		}
		for (int j = 0; j < 10; j++)
		{
			avatarLook.C[j] = new Color32(b[20 + j * 3], b[21 + j * 3], b[22 + j * 3], byte.MaxValue);
		}
		avatarLook.Clamp();
		return avatarLook;
	}

	public string ToBase64()
	{
		return Convert.ToBase64String(ToBytes());
	}

	public static AvatarLook FromBase64(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return null;
		}
		try
		{
			return FromBytes(Convert.FromBase64String(s));
		}
		catch
		{
			return null;
		}
	}
}
