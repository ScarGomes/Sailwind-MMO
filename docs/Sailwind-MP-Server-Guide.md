# Sailwind "MMO" - Dedicated Server Guide (v0.12.4)

How to run, configure and maintain a dedicated Sailwind "MMO" server, on your own PC or on a VPS.
Not everything here has been tested on every system. If something fails, see "Common problems".

## 1. What the server does
- Accepts players (UDP, port 7777 by default) and relays positions, boats, sails and chat.
- Owns the **world clock**, **wind** and **storms** of every archipelago; clients follow the server.
- Checks with Steam that every player owns Sailwind (auth ticket). This is mandatory and cannot be turned off.
- Optionally keeps the **public server list** (HTTPS, port 443).

## 2. Requirements
- .NET 10 Runtime (the build in the release is framework-dependent, so it must be installed).
- Windows 10/11 or Linux x64.
- A stable internet connection. A small server uses little CPU and bandwidth.

## 3. Download
Download the server for your system from the GitHub Releases page of the mod and extract it to its own folder.
Use the whole folder (not just the .exe). It already includes the libraries it needs. If the Steam library
(`steam_api64.dll` on Windows, `libsteam_api.so` on Linux) is missing, copy it next to the executable.

## 4. Run
- Windows: `dotnet SailwindMP.Server.dll` (or run `SailwindMP.Server.exe`).
- Linux: `dotnet SailwindMP.Server.dll`. To keep it running after you close the terminal use `screen` or `tmux`:

      screen -S sailwind
      dotnet SailwindMP.Server.dll
      (Ctrl+A then D to detach; "screen -r sailwind" to come back)

On the first run the server creates `server.txt`. Edit it and use `/reload` in the console (or restart).

## 5. Open the ports
| Port | Protocol | Used for |
|------|----------|----------|
| 7777 | UDP | Game (required) |
| 80, 443 | TCP | HTTPS public list through a reverse proxy (only if this server hosts the list) |

- **Linux VPS:** `sudo ufw allow 7777/udp` (and `sudo ufw allow 80,443/tcp` if you host the list). Also check your hosting provider's firewall panel.
- **Home PC:** forward UDP 7777 on your router to the PC's local IP and allow it in Windows Firewall. Friends connect to your public IP.
- **Same network (LAN):** use the PC's local IP.

### Risks of exposing a port (read before opening it)
Opening a port makes your machine reachable from the internet. Things to know:
- **Your IP address becomes public.** Anyone who joins (or sees the public list) can see it. Players can find your approximate location from it, and a hostile one can try to attack it (DDoS). Home connections have no protection against that; a VPS or a host with DDoS protection is safer.
- **Open only what is needed:** UDP 7777 (and TCP 80/443 only if you host the list). Never forward other ports.
- **Software risk:** the server is early-stage software and may have bugs, including ones that could crash it or be abused. Do not run it with administrator/root rights, do not run it on a PC you use for sensitive things, and keep the .NET runtime and your OS updated.
- **Home PC specifics:** a dynamic IP changes over time, and port forwarding exposes that PC's port to the whole internet. Consider a dedicated machine or a cheap VPS instead.
- **Public list:** being listed means strangers will connect. Use `Admins=` carefully, keep `TestCommands=false`, and use `/kick` and `/ban` against abusers.
- **Not a guarantee:** the built-in protections (section 9) reduce abuse but do not make a server "safe". You run it at your own risk.
- **If you only play with friends:** you do not need the public list. Keep `Public=false` and share the IP only with them.

## 6. server.txt options
| Option | Default | Description |
|--------|---------|-------------|
| `ServerName` | Sailwind "MMO" Server | Name shown when connecting |
| `Port` | 7777 | UDP game port |
| `MaxPlayers` | 64 | Player limit |
| `NearDistance` | 2500 | Within this distance (m) players update at 20 Hz |
| `MidIntervalMs` | 100 | Send interval at medium distance |
| `FarRelayDistance` | 8000 | Beyond this distance (m) the long interval is used |
| `FarIntervalMs` | 250 | Send interval at long distance |
| `StatsIntervalSec` | 0 | Print bandwidth/CPU/memory every N seconds (0 = off) |
| `Admins` | (empty) | SteamID64 of admins, comma separated |
| `TestCommands` | false | Enables the weather test commands (see section 8). Keep false on a real server |
| `WelcomeEnabled` / `WelcomeMessage` | | Message sent on join. Use `\n` for a new line. Placeholders: `{name} {server} {players} {max}` |
| `Public` | | true = try to appear in the public list |
| `PublicName` | | Name shown in the public list |
| `RegistryUrl` | | Registry address: `https://REGISTRY-DOMAIN/register` |
| `RunRegistry` | false | true = THIS server also hosts the list (put it behind an HTTPS proxy) |
| `RegistryPort` | 7778 | Local port of the list (keep it closed to the internet) |
| `PublicHost` | | This server's public IP or domain |

Lines starting with `#` are comments. After editing, use `/reload` in the console.

### Finding your SteamID64
Open the mod menu (F9) in game: it shows "Your SteamID64". Put it in `Admins=`.

## 7. Public server list
- The official server runs the registry (`RunRegistry=true`). Other servers just register with it.
- To appear in the list, set in your `server.txt`:

      Public=true
      PublicName=My Server
      PublicHost=YOUR.PUBLIC.IP
      RegistryUrl=https://sailwindmmo.duckdns.org/register
      RunRegistry=false

- If you host the list yourself: `RunRegistry=true`, set up HTTPS (below) and `RegistryUrl=http://127.0.0.1:7778/register`.
- On Windows the registry may require running the server as administrator (or allowing the address with `netsh http add urlacl`).
- If the server does not show up: check `PublicHost`, the ports (UDP 7777 and TCP 443) and the `[registry]` messages in the console.
- The list name comes from `PublicName`. The ping shown in the list is the full round-trip time.

### HTTPS for the registry (registry host only)
The registry speaks plain HTTP on local port 7778. Put a reverse proxy with a certificate in front of it.
1. Point a domain (A record) to the server's public IP.
2. Install Caddy (https://caddyserver.com/docs/install) and set `/etc/caddy/Caddyfile` to:

       registry.example.com {
           reverse_proxy localhost:7778
       }

3. `sudo ufw allow 80,443/tcp`, `sudo ufw delete allow 7778/tcp`, `sudo systemctl reload caddy`.

Caddy obtains and renews the certificate by itself.

## 8. Commands
### Server console
`/kick <name>`, `/ban <name>`, `/say <message>`, `/stats`, `/reload`.
### In-game chat (admins)
`/kick <name>` and the other admin commands. To become an admin, put your SteamID64 in `Admins=` and reconnect.
### Weather test commands (only with `TestCommands=true`)
- `/weather`: shows the wind of your region.
- `/newwind`: rolls a completely new wind.
- `/wind <angle 0-360> <speed 0-40>`: fixes the wind (0 = toward +Z/north, 90 = toward +X/east).
- `/storm [distance|off]`: places the storms around you (default 1500 m), or moves them away with `off`.
These exist for testing. Keep them off on a real server.

## 9. Protections
- Steam ownership check for every player (mandatory).
- Limit of 400 packets per second per player; repeated offenders are disconnected.
- Format and coordinate validation of received packets.
- Bans are saved to a file and survive restarts.
- There is no protection against a player modifying their own game (money, items): that lives on their client.

## 10. Logs and maintenance
- Everything printed in the console is also written to `logs/server-YYYY-MM-DD.log`. Files older than 14 days are deleted.
- To update: stop the server, replace the files in `publish` (keep `server.txt`, `logs/` and the ban list) and start again.
- Players must use the same mod version as the server (current protocol: 14).
- When the last player leaves, the clock, wind and storms are reset.

## 11. Common problems
| Symptom | What to check |
|---------|---------------|
| Steam error on startup | `steam_api64.dll` / `libsteam_api.so` next to the executable |
| Nobody can join | UDP port 7777 open in the OS firewall AND in the provider panel/router; correct IP |
| "Steam not detected" on the client | The game must be launched through Steam with a genuine copy |
| Server not in the list | See section 7 |
| Players with a different version are rejected | Update the mod and the server to the same version |
| High ping | Ping is the distance to the server; pick a VPS close to most of your players |

## 12. Reporting bugs
On the client, press F11 right after the problem (writes `BepInEx/SailwindMP_dump.txt`). Post that file, `BepInEx/LogOutput.log` and, for server problems, the file from `logs/`, in the mod's post on the official Sailwind Discord server.
The mod is still in development and may have bugs and be unstable.

## 13. License
MIT (see `LICENSE`). Include a copy of `LICENSE` when distributing the server. Third-party libraries: LiteNetLib and Steamworks.NET (MIT).
