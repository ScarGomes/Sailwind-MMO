using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace SailwindMP;

// "Mods" tab: the player's installed mods, where they act and whether they work online
public partial class MPPlugin
{
	private Vector2 modsScroll;

	private List<BepInPlugin> installedMods;

	private void DrawModsTab()
	{
		if (installedMods == null)
		{
			installedMods = new List<BepInPlugin>();
			string self = ((BaseUnityPlugin)this).Info.Metadata.GUID;
			foreach (PluginInfo info in Chainloader.PluginInfos.Values)
			{
				if (info.Metadata.GUID != self)
				{
					installedMods.Add(info.Metadata);
				}
			}
			installedMods.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		}
		GUILayout.Label("Client: only you.  Client + Server: every player should have it.  Server: the server controls it online.", sSmall);
		GUILayout.Space(4f);
		ModRow("Mod", "Version", "Side", "Online");
		Separator();
		modsScroll = GUILayout.BeginScrollView(modsScroll, GUILayout.Height(360f));
		foreach (BepInPlugin mod in installedMods)
		{
			bool known = ModCatalog.Known.TryGetValue(mod.GUID, out ModInfo info);
			string side = !known ? "?" : info.Side == ModSide.Shared ? "Client + Server" : info.Side.ToString();
			ModRow(mod.Name, mod.Version.ToString(), side, known ? info.Status.ToString() : "Not tested");
		}
		if (installedMods.Count == 0)
		{
			GUILayout.Label("No other mods installed.", sLabel);
		}
		GUILayout.EndScrollView();
	}

	private void ModRow(string name, string version, string side, string status)
	{
		GUILayout.BeginHorizontal();
		GUILayout.Label(name, sLabel, GUILayout.Width(330f));
		GUILayout.Label(version, sLabel, GUILayout.Width(90f));
		GUILayout.Label(side, sLabel, GUILayout.Width(150f));
		GUILayout.Label(status, sBold);
		GUILayout.EndHorizontal();
	}
}
