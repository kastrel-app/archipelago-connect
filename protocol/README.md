# Kastrel Archipelago Connect, protocol 1

How a game's Archipelago mod learns that [Kastrel](https://github.com/kastrel-app/kastrel) started it, and where to connect, so the player does not have to type anything.

## The file

Before it starts a profile with Archipelago on, Kastrel writes this file into the profile folder:

```
<profile>/_state/kastrel-local/archipelago-connect.json
```

```json
{
  "protocol": 1,
  "host": "127.0.0.1",
  "port": 38281,
  "slot": "Player1",
  "game": "Lethal Company",
  "role": "host"
}
```

| Field | Meaning |
|---|---|
| `protocol` | Always `1` for this version. A mod must ignore files with any other value. |
| `host`, `port` | Where to connect. Normally Kastrel's proxy on this computer. Connect with the WebSocket scheme your client library uses by default; the proxy speaks the same as an Archipelago server. |
| `slot` | The player's slot name. Use it where the mod needs one, for example to name a save. |
| `password` | Usually missing or empty. Pass it along as it is. |
| `game` | The Archipelago game name. |
| `role` | `host` or `join`, for information. Kastrel only writes the file when this game should connect: in games where only the host connects to the multiworld, a player who joins gets no file. |
| `serverHost`, `serverPort` | Optional: where the multiworld itself is. Only for handing the connection on to players who do not use Kastrel (some mods send the host's connection to everyone); never connect to it yourself. |

Fields may be added later without changing `protocol`. Ignore fields you do not know.

## The proxy

Kastrel's proxy only listens on this computer and only while Kastrel runs. It opens the connection to the real server and replaces the slot name and password of the login with the ones set in Kastrel. That is why the file holds no password, and why it does not matter what a save or a config file remembers from earlier.

## What a mod does

1. Find the file: start at the folder of the mod's own DLL, which sits inside the profile, and go up one folder at a time until `_state/kastrel-local/archipelago-connect.json` exists.
2. If there is no file, or it cannot be read, or `protocol` is not `1`: the game was not started by Kastrel with Archipelago on. Behave as usual.
3. If nothing accepts a TCP connection at `host:port`, Kastrel is no longer running. Behave as usual.
4. Otherwise connect to `host:port`, at the moment the mod would normally connect after the player entered the data.

Kastrel removes the file when Archipelago is turned off for the profile. It is never part of an exported profile.

## Why a file

Kastrel cannot reliably hand environment variables or arguments to a game: Steam starts the game from its own, already running process, and the Epic launcher starts games from a link without arguments. The profile, on the other hand, is only loaded when Kastrel starts the game.

## Library

[`lib/KastrelConnect.cs`](../lib/KastrelConnect.cs) does all of the above in one file without dependencies, from C# 7.3 and .NET 3.5 on. Copy it into the mod:

```csharp
using Kastrel.Connect;

KastrelConnection c;
if (KastrelConnect.TryGet(out c) && c.IsReachable(500))
{
    // connect to c.Host, c.Port with slot c.Slot and password c.Password
}
```
