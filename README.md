# Sailwind "MMO"

Multiplayer mod for Sailwind (BepInEx). Sail and meet other players; the rest of the game stays the same.
**The mod is still in development and may be unstable or have bugs.**

## Compatibility with other mods
Many mods should work alongside Sailwind "MMO", but most combinations are **not tested online yet** and some conflict.
Press **F9** and open the `Mods` tab to see what is expected of each mod you have installed. Modders: see [`docs/MODDING.md`]([docs/MODDING.md](https://github.com/ScarGomes/Sailwind-MMO/blob/main/docs/MODDING.md)).
Before reporting a bug, remove other mods and check that it still happens.

## For players
1. Install BepInEx 5 in your Sailwind folder and copy `SailwindMP.dll` to `BepInEx/plugins`.
2. Start the game through Steam, load a save and press **F9** to open the multiplayer menu.
3. Pick a server from the public list (or type an IP and port in the Direct tab) and connect.
4. Chat: **Enter** to open it, **Tab** switches between Global and Local. Commands: `/mute name`, `/unmute name`, `/help`.
5. The on-screen Multiplayer button can be hidden in Settings (F9 still works).

Everyone must use the same mod version as the server. Servers check that you own Sailwind on Steam.
Hosting from the game menu is disabled: only the dedicated server can verify every player's Steam ownership.

## For server owners
See [`docs/Sailwind-MP-Server-Guide.md`](docs/Sailwind-MP-Server-Guide.md).

## Reporting bugs
Press **F11** right after the problem happens (saves `BepInEx/SailwindMP_dump.txt`, which includes the latest mod log lines).
Post that file and `BepInEx/LogOutput.log` in the mod's post on the official Sailwind Discord server.
Server logs are written to `logs/server-YYYY-MM-DD.log`.

## Credits
* **Scar Gomes** – Project creation, direction, testing, and maintenance.
* **Claude Sonnet 5.5 (Anthropic)** – Made with AI assistance for C# code generation and implementation.

## License
MIT - see [`LICENSE`](LICENSE). Sailwind "MMO" is an unofficial fan-made mod, not affiliated with the Sailwind developer.
