using UnityEngine;

namespace SailwindMP;

// Online, only the hour follows the server. The day number always belongs to the player's own save.
public partial class MPPlugin
{
	private bool slept;

	private bool ownDaySet;

	private int ownDay;

	private float lastHour;

	private float nextDayLog;

	private void SyncHour(float dt)
	{
		Sun sun = Sun.sun;
		if (IsWorldAuthority || !hasTimeTarget || (Object)(object)sun == (Object)null)
		{
			return;
		}
		if (sleepWarpActive || GameState.sleeping)
		{
			slept = true;
			return;
		}
		float elapsed = (Time.unscaledTime - tgtRecvAt) * Mathf.Max(0f, tgtTimescale);
		float target = Mathf.Repeat(tgtGlobalTime + elapsed, 24f);
		float delta = Mathf.DeltaAngle(sun.globalTime * 15f, target * 15f) / 15f;
		if (slept || Mathf.Abs(delta) > 2f)
		{
			slept = false;
			sun.globalTime = target;
		}
		else if (Mathf.Abs(delta) > 0.002f)
		{
			float step = (Mathf.Abs(delta) > 1f) ? delta : delta * Mathf.Clamp01(dt * 1.5f);
			// May pass 24: the game then starts the new day itself. Never step back into yesterday.
			sun.globalTime = Mathf.Max(0f, sun.globalTime + step);
		}
	}

	// Whatever else changes it, the day only advances when the clock passes midnight
	private void KeepOwnDay()
	{
		Sun sun = Sun.sun;
		if (!IsClient || !IsSaveLoaded() || (Object)(object)sun == (Object)null)
		{
			ownDaySet = false;
			return;
		}
		float hour = Mathf.Repeat(sun.globalTime, 24f);
		if (!ownDaySet)
		{
			ownDaySet = true;
			ownDay = GameState.day;
			lastHour = hour;
		}
		if (sleepWarpActive || GameState.sleeping)
		{
			return;
		}
		if (lastHour > 22f && hour < 2f)
		{
			ownDay++;
		}
		lastHour = hour;
		if (GameState.day != ownDay)
		{
			if (Time.unscaledTime >= nextDayLog)
			{
				nextDayLog = Time.unscaledTime + 10f;
				Logger.LogInfo((object)("Day changed to " + GameState.day + " while online, keeping " + ownDay));
			}
			GameState.day = ownDay;
		}
	}
}
