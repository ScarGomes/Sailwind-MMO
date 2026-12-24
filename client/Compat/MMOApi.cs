namespace SailwindMP;

// Client: only the player who installed it is affected.
// Shared: every player needs it to see the same thing (boats, sails, islands, paint).
// Server: what it changes is controlled by the server while online.
public enum ModSide
{
	Client,
	Shared,
	Server
}

public enum ModStatus
{
	Unknown,
	Compatible,
	Partial,
	Incompatible
}

public struct ModInfo
{
	public ModSide Side;

	public ModStatus Status;

	public ModInfo(ModSide side, ModStatus status)
	{
		Side = side;
		Status = status;
	}
}

// Public entry point for other mods
public static class MMOApi
{
	public static bool IsOnline => MPPlugin.IsClient;

	public static void RegisterMod(string guid, ModSide side)
	{
		ModCatalog.Known[guid] = new ModInfo(side, ModStatus.Compatible);
	}
}
