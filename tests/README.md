# Adapter tests

`dotnet run --project tests` runs every adapter's compiled code outside the game. The build runs it before anything else and then checks the stand-ins against the newest version of each mod.

## How it works

- **Stand-ins** (`tests/<community>/Mod.cs`): the mod's types the adapter uses, with the mod's own namespaces, names, signatures and parameter names, holding only what the adapter touches. Their bodies record what the adapter did (`World.Log`). `dotnet run --project tools/Builder -- describe <community> <Namespace.Type>` prints a mod type the way the check compares it.
- **The game's types** (Unity, the game's own classes, Easy Save) are stand-ins too, marked `[FromGame]`. The build cannot download a game, so these are not compared with anything; keep them to what the game really has.
- **The check**: for every stand-in of a mod type, the build looks the type up in the newest version of the mod and requires the same base type and every member exactly so: static or not, types, and parameter names. Harmony binds patch parameters by name, so a renamed parameter breaks an adapter just like a removed method. A stand-in that matches no mod and is not `[FromGame]` fails the build too, and so does an entry of `requires` in `adapter.json` without a stand-in. Every week the same runs against the newest mods.
- **Running an adapter** (`AdapterRun`): sets the connection Kastrel would have written and calls the adapter's methods. Patches run through `CallPatched`, which binds the prefix's parameters the way Harmony does and fails where Harmony would. The methods an adapter names for Harmony (`"Type:Method"`) are read from its compiled code and have to exist.

## What only the game can test

Harmony itself and Unity do not run outside Unity. So `Awake` (reading the file next to the plugin, installing the patches) and the waits in `Later` are not covered here; neither are the game's own types. That is the last step in "Adding a game": play it once through Kastrel.

## Adding tests for a game

1. `tests/<community>/Mod.cs`: stand-ins for every type and member in the adapter's `requires`, written after `describe`.
2. `tests/<community>/Tests.cs`: one static class with a `Run()` that `Program.cs` calls. Cover every case the adapter tells apart: not started by Kastrel, Kastrel not running, already connected, host and other players.

This folder is not part of an adapter's sources: changing a test never publishes a new adapter version.
