# Sailwind "MMO": guide for modders (v0.12.8)

How to make your mod work alongside Sailwind "MMO".

## How the multiplayer works

- Players run the client mod (BepInEx). A dedicated server relays data between them. The server does not load game mods.
- Each game renders other boats from its **own** installed assets. No models or textures are sent. A custom boat or sail is only visible to players who also have it.

## What is synchronized

| Synchronized | Not synchronized |
|---|---|
| Boat position and rotation | Loose items, furniture, cargo |
| Boat model (scene index, then name) | NPC crew, animals, buildings |
| Installed sails, sail colours, active boat parts | Custom textures and custom paint from mods |
| Vanilla paint, flags, lanterns | Sail positions beyond the first 16 |
| Player avatar and pose | Data from other mods |

If a boat model cannot be found, another boat is shown in its place.

## Controlled while online

- **Wind and storms:** simulated by the server per region. Local wind changes are overwritten.
- **Time of day:** follows the server. Time skips are pulled back.
- **Day number:** always the player's own save.
- **NPC boats:** hidden.

## API

Namespace `SailwindMP`, assembly `SailwindMP.dll`.

```csharp
// true while connecting to or connected to a server
bool online = MMOApi.IsOnline;

// shows your mod in the "Mods" tab as Compatible
MMOApi.RegisterMod("com.you.yourmod", ModSide.Shared);
```

| `ModSide` | Meaning | Shown as |
|---|---|---|
| `Client` | Only affects the player who installed it | Client |
| `Shared` | Every player needs it to see the same thing | Client + Server |
| `Server` | What it changes is controlled by the server | Server |

`RegisterMod` only labels your mod. It does not synchronize anything, so call it only after testing online. `Client + Server` does not mean something must be installed on the dedicated server.

## Optional dependency

Keep your mod working without the MMO installed. Declare a soft dependency and call the API from a separate method.

```csharp
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using SailwindMP;

[BepInPlugin("com.you.yourmod", "Your Mod", "1.0.0")]
[BepInDependency("com.sailwindmmo.mod", BepInDependency.DependencyFlags.SoftDependency)]
public class YourPlugin : BaseUnityPlugin
{
    private void Start()
    {
        if (Chainloader.PluginInfos.ContainsKey("com.sailwindmmo.mod"))
        {
            RegisterWithMMO();
        }
    }

    // Separate and not inlined, so SailwindMP types load only when the mod is present
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void RegisterWithMMO()
    {
        MMOApi.RegisterMod("com.you.yourmod", ModSide.Client);
    }
}
```

## Tips

- **Boats:** use a normal `BoatRefs` with a `SaveableObject`, a unique name and a stable scene index. Players with different boat mods may otherwise see the wrong boat.
- **Gameplay mods:** check `MMOApi.IsOnline` before changing wind or time.
- **New islands:** players without your mod see open sea. A custom wind profile needs a change on the server.
- **Random worlds:** every player needs the same seed.

## Test checklist

Use two players, and back up your save first.

1. Both have your mod: does each see the other correctly?
2. Only one has it: any errors, wrong boats or missing parts?
3. Sleep, cross midnight and reconnect.
4. Press **F11** and check `BepInEx/LogOutput.log`.
