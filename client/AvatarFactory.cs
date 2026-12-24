using System;
using PsychoticLab;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.SceneManagement;

namespace SailwindMP;

public static class AvatarFactory
{
	private static GameObject template;

	private static float nextFind;

	public static GameObject GetTemplate()
	{
		if ((Object)(object)template != (Object)null)
		{
			return template;
		}
		if (Time.unscaledTime < nextFind)
		{
			return null;
		}
		nextFind = Time.unscaledTime + 3f;
		try
		{
			CharacterCustomizer val = null;
			int num = -1;
			CharacterCustomizer[] array = Resources.FindObjectsOfTypeAll<CharacterCustomizer>();
			foreach (CharacterCustomizer val2 in array)
			{
				if ((Object)(object)val2 == (Object)null)
				{
					continue;
				}
				Scene scene = ((Component)val2).gameObject.scene;
				if (!scene.IsValid() || ((Object)((Component)val2).transform.root).name.StartsWith("SailwindMP_") || ((Object)((Component)val2).gameObject).name.StartsWith("SailwindMP_"))
				{
					continue;
				}
				// Body built by the Sailwind Player Model mod: not a stable template
				Transform parent0 = ((Component)val2).transform.parent;
				if ((Object)(object)parent0 != (Object)null && ((Object)parent0).name == "LocalPlayerBodyRoot")
				{
					continue;
				}
				int num2 = 0;
				if ((Object)(object)((Component)val2).GetComponentInParent<NPCBoatController>() == (Object)null && (Object)(object)((Component)val2).GetComponentInParent<NPCFishingBoat>() == (Object)null)
				{
					num2 += 2;
				}
				if (((Component)val2).gameObject.activeInHierarchy)
				{
					num2++;
				}
				if (num2 > num)
				{
					val = val2;
					num = num2;
					if (num2 == 3)
					{
						break;
					}
				}
			}
			if ((Object)(object)val == (Object)null)
			{
				return null;
			}
			GameObject obj = Object.Instantiate<GameObject>(((Component)val).gameObject);
			obj.SetActive(false);
			((Object)obj).name = "SailwindMP_AvatarTemplate";
			obj.transform.SetParent((Transform)null, false);
			Object.DontDestroyOnLoad((Object)(object)obj);
			template = obj;
			Transform parent = ((Component)val).transform.parent;
			Debug.Log((object)("Sailwind \"MMO\": avatar template created from NPC '" + ((parent != null) ? ((Object)parent).name : null) + "'."));
		}
		catch (Exception ex)
		{
			Debug.LogWarning((object)("Sailwind \"MMO\": avatar template failed: " + ex.Message));
		}
		return template;
	}
}
