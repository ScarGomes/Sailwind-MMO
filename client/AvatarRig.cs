using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using PsychoticLab;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SailwindMP;

public class AvatarRig
{
	public GameObject Root;

	private Component cust;

	private readonly List<Material> made = new List<Material>();

	private readonly Dictionary<Material, Material> inst = new Dictionary<Material, Material>();

	private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();

	private readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();

	private Transform tHips;

	private Transform tSp1;

	private Transform tSp2;

	private Transform tSp3;

	private Transform tNeck;

	private Transform tUpL;

	private Transform tLoL;

	private Transform tUpR;

	private Transform tLoR;

	private Transform tArmL;

	private Transform tArmR;

	private Vector3 hipsRestPos;

	private float phase;

	private float amp;

	private float crouchF;

	private float swimF;

	private float breath;

	private static bool loggedBones;

	private Vector3 ax;

	public static AvatarRig Create(AvatarLook look, bool prune)
	{
		GameObject template = AvatarFactory.GetTemplate();
		if ((Object)(object)template == (Object)null)
		{
			return null;
		}
		GameObject val = null;
		try
		{
			val = Object.Instantiate<GameObject>(template);
			((Object)val).name = "SailwindMP_AvatarModel";
			val.SetActive(true);
			AvatarRig avatarRig = new AvatarRig();
			avatarRig.Root = val;
			avatarRig.Setup();
			avatarRig.Apply(look, prune);
			return avatarRig;
		}
		catch (Exception ex)
		{
			Debug.LogWarning((object)("Sailwind \"MMO\": avatar create failed: " + ex));
			if ((Object)(object)val != (Object)null)
			{
				Object.Destroy((Object)(object)val);
			}
			return null;
		}
	}

	private void Setup()
	{
		cust = (Component)(object)Root.GetComponent<CharacterCustomizer>();
		Renderer[] componentsInChildren = Root.GetComponentsInChildren<Renderer>(true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = true;
		}
		Collider[] componentsInChildren2 = Root.GetComponentsInChildren<Collider>(true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			Object.Destroy((Object)(object)componentsInChildren2[i]);
		}
		MonoBehaviour[] componentsInChildren3 = Root.GetComponentsInChildren<MonoBehaviour>(true);
		for (int i = 0; i < componentsInChildren3.Length; i++)
		{
			((Behaviour)componentsInChildren3[i]).enabled = false;
		}
		Component component = Root.GetComponent("Animator");
		Behaviour val = (Behaviour)(object)((component is Behaviour) ? component : null);
		if ((Object)(object)val != (Object)null)
		{
			val.enabled = false;
		}
		Transform[] componentsInChildren4 = Root.GetComponentsInChildren<Transform>(true);
		foreach (Transform val2 in componentsInChildren4)
		{
			if (!bones.ContainsKey(((Object)val2).name))
			{
				bones[((Object)val2).name] = val2;
			}
		}
		tHips = B("Hips");
		tSp1 = B("Spine_01");
		tSp2 = B("Spine_02");
		tSp3 = B("Spine_03");
		tNeck = B("Neck");
		tUpL = B("UpperLeg_L");
		tLoL = B("LowerLeg_L");
		tUpR = B("UpperLeg_R");
		tLoR = B("LowerLeg_R");
		tArmL = B("Shoulder_L", "UpperArm_L", "Clavicle_L");
		tArmR = B("Shoulder_R", "UpperArm_R", "Clavicle_R");
		componentsInChildren4 = (Transform[])(object)new Transform[11]
		{
			tHips, tSp1, tSp2, tSp3, tNeck, tUpL, tLoL, tUpR, tLoR, tArmL,
			tArmR
		};
		foreach (Transform val3 in componentsInChildren4)
		{
			if ((Object)(object)val3 != (Object)null)
			{
				rest[val3] = val3.localRotation;
			}
		}
		if ((Object)(object)tHips != (Object)null)
		{
			hipsRestPos = tHips.localPosition;
		}
		if ((Object)(object)tHips != (Object)null)
		{
			float num = Root.transform.InverseTransformPoint(tHips.position).y * Root.transform.lossyScale.y;
			if (num > 0.2f && num < 10f)
			{
				Root.transform.localScale = Root.transform.localScale * (1f / num);
			}
		}
		if (loggedBones)
		{
			return;
		}
		loggedBones = true;
		List<string> list = new List<string>();
		string[] array = new string[11]
		{
			"Hips", "Spine_01", "Spine_02", "Spine_03", "Neck", "UpperLeg_L", "LowerLeg_L", "UpperLeg_R", "LowerLeg_R", "Shoulder_L",
			"Shoulder_R"
		};
		for (int j = 0; j < array.Length; j++)
		{
			if (!bones.ContainsKey(array[j]))
			{
				list.Add(array[j]);
			}
		}
		Debug.Log((object)("Sailwind \"MMO\": avatar rig bones missing: " + ((list.Count == 0) ? "none" : string.Join(", ", list.ToArray())) + " | arm bone used: " + (((Object)(object)tArmL != (Object)null) ? ((Object)tArmL).name : "none")));
	}

	private Transform B(params string[] names)
	{
		for (int i = 0; i < names.Length; i++)
		{
			if (bones.TryGetValue(names[i], out var value))
			{
				return value;
			}
		}
		return null;
	}

	private static GameObject AsGo(object o)
	{
		GameObject val = (GameObject)((o is GameObject) ? o : null);
		if ((Object)(object)val != (Object)null)
		{
			return val;
		}
		Component val2 = (Component)((o is Component) ? o : null);
		if (!((Object)(object)val2 != (Object)null))
		{
			return null;
		}
		return val2.gameObject;
	}

	private static void DeactivateGroup(object grp)
	{
		if (grp == null)
		{
			return;
		}
		FieldInfo[] fields = grp.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (FieldInfo fieldInfo in fields)
		{
			if (fieldInfo.Name == "all_Head_Attachment" || fieldInfo.Name == "all_12_Extra" || !(fieldInfo.GetValue(grp) is IList list))
			{
				continue;
			}
			for (int j = 0; j < list.Count; j++)
			{
				GameObject val = AsGo(list[j]);
				if ((Object)(object)val != (Object)null && val.activeSelf)
				{
					val.SetActive(false);
				}
			}
		}
	}

	private static void Act(object grp, string field, int idx)
	{
		if (grp == null || idx < 0)
		{
			return;
		}
		IList list = MPPlugin.F<IList>(grp, field);
		if (list != null && list.Count != 0)
		{
			if (idx >= list.Count)
			{
				idx = list.Count - 1;
			}
			GameObject val = AsGo(list[idx]);
			if ((Object)(object)val != (Object)null)
			{
				val.SetActive(true);
			}
		}
	}

	public void Apply(AvatarLook look, bool prune)
	{
		if ((Object)(object)cust == (Object)null || (Object)(object)Root == (Object)null)
		{
			return;
		}
		look.Clamp();
		object obj = MPPlugin.F<object>(cust, "male");
		object obj2 = MPPlugin.F<object>(cust, "female");
		object grp = MPPlugin.F<object>(cust, "allGender");
		DeactivateGroup(obj);
		DeactivateGroup(obj2);
		DeactivateGroup(grp);
		object grp2 = (look.Female ? obj2 : obj);
		bool flag = look.Get(LookSlot.HeadNoElem) == 1;
		int num = look.Get(LookSlot.HatType);
		int idx = look.Get(LookSlot.Arms);
		Act(grp2, flag ? "headNoElements" : "headAllElements", look.Get(LookSlot.Head));
		Act(grp2, "eyebrow", look.Get(LookSlot.Eyebrow));
		if (!look.Female && num != 2)
		{
			Act(grp2, "facialHair", look.Get(LookSlot.FacialHair));
		}
		Act(grp2, "torso", look.Get(LookSlot.Torso));
		Act(grp2, "arm_Upper_Right", idx);
		Act(grp2, "arm_Upper_Left", idx);
		Act(grp2, "arm_Lower_Right", idx);
		Act(grp2, "arm_Lower_Left", idx);
		Act(grp2, "hand_Right", look.Get(LookSlot.Hands));
		Act(grp2, "hand_Left", look.Get(LookSlot.Hands));
		Act(grp2, "hips", look.Get(LookSlot.Hips));
		Act(grp2, "leg_Right", look.Get(LookSlot.Legs));
		Act(grp2, "leg_Left", look.Get(LookSlot.Legs));
		if (num == 0)
		{
			Act(grp, "all_Hair", look.Get(LookSlot.Hair));
		}
		else
		{
			string[] array = new string[4] { null, "headCoverings_Base_Hair", "headCoverings_No_FacialHair", "headCoverings_No_Hair" };
			Act(grp, array[num], look.Get(LookSlot.Hat));
		}
		Act(grp, "back_Attachment", look.Get(LookSlot.Back));
		Act(grp, "shoulder_Attachment_Right", look.Get(LookSlot.Shoulders));
		Act(grp, "shoulder_Attachment_Left", look.Get(LookSlot.Shoulders));
		Act(grp, "elbow_Attachment_Right", look.Get(LookSlot.Elbows));
		Act(grp, "elbow_Attachment_Left", look.Get(LookSlot.Elbows));
		Act(grp, "hips_Attachment", look.Get(LookSlot.HipsAtt));
		Act(grp, "knee_Attachement_Right", look.Get(LookSlot.Knees));
		Act(grp, "knee_Attachement_Left", look.Get(LookSlot.Knees));
		Act(grp, "elf_Ear", look.Get(LookSlot.Ear));
		ApplyColors(look);
		SkinnedMeshRenderer[] componentsInChildren = Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		foreach (SkinnedMeshRenderer val in componentsInChildren)
		{
			if (!((Object)(object)val == (Object)null))
			{
				if (((Component)val).gameObject.activeInHierarchy)
				{
					val.updateWhenOffscreen = true;
				}
				else if (prune)
				{
					Object.Destroy((Object)(object)((Component)val).gameObject);
				}
			}
		}
	}

	private static void Col(Material m, string prop, Color32 c)
	{
		if ((Object)(object)m != (Object)null && m.HasProperty(prop))
		{
			m.SetColor(prop, (Color)c);
		}
	}

	private void ApplyColors(AvatarLook look)
	{
		SkinnedMeshRenderer[] componentsInChildren = Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		foreach (SkinnedMeshRenderer val in componentsInChildren)
		{
			if ((Object)(object)val == (Object)null || !((Component)val).gameObject.activeInHierarchy)
			{
				continue;
			}
			Material[] sharedMaterials = ((Renderer)val).sharedMaterials;
			bool flag = false;
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				Material val2 = sharedMaterials[j];
				if (!((Object)(object)val2 == (Object)null) && !made.Contains(val2))
				{
					if (!inst.TryGetValue(val2, out var value))
					{
						value = new Material(val2);
						((Object)value).name = ((Object)val2).name + " (MP)";
						inst[val2] = value;
						made.Add(value);
					}
					sharedMaterials[j] = value;
					flag = true;
				}
			}
			if (flag)
			{
				((Renderer)val).sharedMaterials = sharedMaterials;
			}
		}
		for (int k = 0; k < made.Count; k++)
		{
			Material val3 = made[k];
			Col(val3, "_Color_Skin", look.C[0]);
			Col(val3, "_Color_Hair", look.C[1]);
			Col(val3, "_Color_Stubble", look.C[2]);
			Col(val3, "_Color_Scar", look.C[3]);
			Col(val3, "_Color_Primary", look.C[4]);
			Col(val3, "_Color_Secondary", look.C[5]);
			Col(val3, "_Color_Leather_Primary", look.C[6]);
			Col(val3, "_Color_Leather_Secondary", look.C[7]);
			Col(val3, "_Color_Metal_Primary", look.C[8]);
			Col(val3, "_Color_Metal_Secondary", look.C[9]);
			if (val3.HasProperty("_BodyArt_Amount"))
			{
				val3.SetFloat("_BodyArt_Amount", 0f);
			}
		}
	}

	private void Rot(Transform b, float deg)
	{
		if (!((Object)(object)b == (Object)null) && !((Object)(object)b.parent == (Object)null) && rest.TryGetValue(b, out var value))
		{
			b.rotation = Quaternion.AngleAxis(deg, ax) * (b.parent.rotation * value);
		}
	}

	public void Animate(float dt, float speed, bool crouch, bool swim)
	{
		if (!((Object)(object)Root == (Object)null) && !((Object)(object)tHips == (Object)null))
		{
			ax = Root.transform.right;
			float num = 1f - Mathf.Exp((0f - dt) * 8f);
			amp = Mathf.Lerp(amp, Mathf.Clamp01((speed - 0.2f) / 1.2f), num);
			crouchF = Mathf.Lerp(crouchF, crouch ? 1f : 0f, num);
			swimF = Mathf.Lerp(swimF, swim ? 1f : 0f, num);
			float num2 = swimF * (0.4f + 0.6f * Mathf.Clamp01(speed / 1.5f));
			float num3 = (swim ? 0.9f : Mathf.Clamp(speed * 0.42f, 0.7f, 2.3f));
			if (amp > 0.02f || swimF > 0.05f)
			{
				phase += dt * num3 * (float)Math.PI * 2f;
			}
			breath += dt * 1.6f;
			float num4 = Mathf.Sin(phase);
			float num5 = Mathf.Cos(phase);
			float num6 = amp * (1f - swimF);
			float num7 = num4 * 32f * num6 * (1f - 0.45f * crouchF);
			float num8 = Mathf.Max(0f, num5) * 45f * num6;
			float num9 = Mathf.Max(0f, 0f - num5) * 45f * num6;
			float num10 = num4 * 22f * num2;
			float deg = 0f - num7 - 75f * crouchF + num10;
			float deg2 = num7 - 75f * crouchF - num10;
			float deg3 = num8 + 105f * crouchF + 12f * swimF + Mathf.Max(0f, 0f - num10) * 0.8f;
			float deg4 = num9 + 105f * crouchF + 12f * swimF + Mathf.Max(0f, num10) * 0.8f;
			float num11 = num7 * 0.8f;
			float deg5 = num11 - 15f * crouchF + swimF * (-100f + 55f * num4);
			float deg6 = 0f - num11 - 15f * crouchF + swimF * (-100f - 55f * num4);
			float num12 = Mathf.Sin(breath);
			float deg7 = swimF * 78f;
			float num13 = crouchF * 0.4f + Mathf.Abs(num5) * 0.02f * num6;
			tHips.localPosition = hipsRestPos + (((Object)(object)tHips.parent != (Object)null) ? tHips.parent.InverseTransformVector(-Root.transform.up * num13) : Vector3.zero);
			Rot(tHips, deg7);
			Rot(tSp1, crouchF * 18f + num6 * 3f + num12 * 1.2f);
			Rot(tSp2, crouchF * 8f + Mathf.Sin(breath + 0.4f) * 1f);
			Rot(tSp3, num12 * 0.8f);
			Rot(tNeck, (0f - swimF) * 55f - crouchF * 10f);
			Rot(tArmL, deg5);
			Rot(tArmR, deg6);
			Rot(tUpL, deg);
			Rot(tLoL, deg3);
			Rot(tUpR, deg2);
			Rot(tLoR, deg4);
		}
	}

	public void Destroy()
	{
		if ((Object)(object)Root != (Object)null)
		{
			Object.Destroy((Object)(object)Root);
			Root = null;
		}
		for (int i = 0; i < made.Count; i++)
		{
			if ((Object)(object)made[i] != (Object)null)
			{
				Object.Destroy((Object)(object)made[i]);
			}
		}
		made.Clear();
		inst.Clear();
	}
}
