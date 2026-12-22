using LiteNetLib.Utils;
using UnityEngine;

namespace SailwindMP;

internal static class NetPack
{
	private const float QMax = 0.70710677f;

	private static readonly float[] sc = new float[4];

	public static void PutQ(NetDataWriter w, Quaternion q)
	{
		float[] array = sc;
		array[0] = q.x;
		array[1] = q.y;
		array[2] = q.z;
		array[3] = q.w;
		float num = Mathf.Sqrt(array[0] * array[0] + array[1] * array[1] + array[2] * array[2] + array[3] * array[3]);
		if (num < 1E-06f)
		{
			array[0] = (array[1] = (array[2] = 0f));
			array[3] = 1f;
		}
		else
		{
			for (int i = 0; i < 4; i++)
			{
				array[i] /= num;
			}
		}
		int num2 = 0;
		float num3 = Mathf.Abs(array[0]);
		for (int j = 1; j < 4; j++)
		{
			float num4 = Mathf.Abs(array[j]);
			if (num4 > num3)
			{
				num3 = num4;
				num2 = j;
			}
		}
		float num5 = ((array[num2] < 0f) ? (-1f) : 1f);
		w.Put((byte)num2);
		for (int k = 0; k < 4; k++)
		{
			if (k != num2)
			{
				float num6 = Mathf.Clamp(array[k] * num5 / 0.70710677f, -1f, 1f);
				w.Put((short)Mathf.RoundToInt(num6 * 32767f));
			}
		}
	}

	public static Quaternion GetQ(NetDataReader r)
	{
		int num = r.GetByte() & 3;
		float[] array = sc;
		array[0] = (array[1] = (array[2] = (array[3] = 0f)));
		float num2 = 0f;
		for (int i = 0; i < 4; i++)
		{
			if (i != num)
			{
				array[i] = (float)r.GetShort() / 32767f * 0.70710677f;
				num2 += array[i] * array[i];
			}
		}
		array[num] = Mathf.Sqrt(Mathf.Max(0f, 1f - num2));
		return new Quaternion(array[0], array[1], array[2], array[3]);
	}

	public static void PutRel(NetDataWriter w, float rel)
	{
		if (float.IsNaN(rel) || float.IsInfinity(rel))
		{
			w.Put(short.MinValue);
		}
		else
		{
			w.Put((short)Mathf.Clamp(Mathf.RoundToInt(rel * 100f), -32000, 32000));
		}
	}

	public static float GetRel(NetDataReader r)
	{
		short num = r.GetShort();
		if (num != short.MinValue)
		{
			return (float)num / 100f;
		}
		return float.NaN;
	}

	public static void PutLocalPos(NetDataWriter w, Vector3 v)
	{
		w.Put((short)Mathf.Clamp(Mathf.RoundToInt(v.x * 1000f), -32000, 32000));
		w.Put((short)Mathf.Clamp(Mathf.RoundToInt(v.y * 1000f), -32000, 32000));
		w.Put((short)Mathf.Clamp(Mathf.RoundToInt(v.z * 1000f), -32000, 32000));
	}

	public static Vector3 GetLocalPos(NetDataReader r)
	{
		return new Vector3((float)r.GetShort() / 1000f, (float)r.GetShort() / 1000f, (float)r.GetShort() / 1000f);
	}

	public static void PutYaw(NetDataWriter w, float deg)
	{
		float num = deg % 360f;
		if (num < 0f)
		{
			num += 360f;
		}
		w.Put((ushort)Mathf.Clamp(Mathf.RoundToInt(num / 360f * 65535f), 0, 65535));
	}

	public static float GetYaw(NetDataReader r, bool signed)
	{
		float num = (float)(int)r.GetUShort() / 65535f * 360f;
		if (signed && num > 180f)
		{
			num -= 360f;
		}
		return num;
	}

	public static void PutUnroll(NetDataWriter w, float u)
	{
		float num = Mathf.Clamp01((u + 1f) / 4f);
		w.Put((ushort)Mathf.RoundToInt(num * 65535f));
	}

	public static float GetUnroll(NetDataReader r)
	{
		return (float)(int)r.GetUShort() / 65535f * 4f - 1f;
	}
}
