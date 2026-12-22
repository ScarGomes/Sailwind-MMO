using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SailwindMP;

[HarmonyPatch(typeof(PlayerNeeds), "DrainEnergyFromMovement")]
internal static class NeedsDrainPatch
{
	private static readonly FieldInfo fWater = AccessTools.Field(typeof(PlayerNeeds), "water");

	private static readonly FieldInfo fFood = AccessTools.Field(typeof(PlayerNeeds), "food");

	private static readonly FieldInfo fDebt = AccessTools.Field(typeof(PlayerNeeds), "foodDebt");

	private static float w0;

	private static float f0;

	private static float d0;

	internal static float LastScale = 1f;

	private static void Prefix()
	{
		w0 = (float)fWater.GetValue(null);
		f0 = (float)fFood.GetValue(null);
		d0 = (float)fDebt.GetValue(null);
	}

	private static void Postfix()
	{
		LastScale = 1f;
		MPPlugin instance = MPPlugin.Instance;
		if (!((Object)(object)instance == (Object)null) && instance.cfgFixLowFpsDrain.Value)
		{
			float num = Mathf.Clamp(instance.cfgDrainRefFps.Value, 20f, 240f);
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			float num2 = 1f / num;
			if (!(unscaledDeltaTime <= num2))
			{
				float num3 = (LastScale = num2 / unscaledDeltaTime);
				fWater.SetValue(null, w0 + ((float)fWater.GetValue(null) - w0) * num3);
				fFood.SetValue(null, f0 + ((float)fFood.GetValue(null) - f0) * num3);
				fDebt.SetValue(null, d0 + ((float)fDebt.GetValue(null) - d0) * num3);
			}
		}
	}
}
