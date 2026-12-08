# Adapter tests

`dotnet run --project tests` runs every adapter's compiled code outside the game, the way the game would start it. The build runs the same through coverlet and then checks the stand-ins against the newest version of each mod.

## How it works

- **Stand-ins** (`tests/<community>/Mod.cs`): the mod's types the adapter uses, with the mod's own namespaces, names, signatures and parameter names, holding only what the adapter touches. Their bodies record what the adapter did (`World.Log`), and a test can break one on purpose (`World.Use`, `World.Broken`). A stand-in may not have members the real type lacks, so a value it needs to keep goes into `World.Static<T>`. `dotnet run --project tools/Builder -- describe <community> <Namespace.Type>` prints a mod type the way the check compares it.
- **The game's types** (the game's own classes, Easy Save, Unity's networking) are stand-ins too, marked `[FromGame]`. The build cannot download a game, so these are not compared with anything; keep them to what the game really has, base types included.
- **The check**: for every stand-in of a mod type, the build looks the type up in the newest version of the mod and requires the same base type and every member exactly so: static or not, types, and parameter names. Harmony binds patch parameters by name, so a renamed parameter breaks an adapter just like a removed method. A stand-in that matches no mod and is not `[FromGame]` fails the build too, and so does an entry of `requires` in `adapter.json` without a stand-in. Every week the same runs against the newest mods.
- **Unity** (`tests/unity`): the real UnityEngine from NuGet is hollow, every method of it fails outside the game. In its place the tests have their own `UnityEngine.CoreModule` with the few types the adapters and BepInEx use, working: objects that compare equal to null once destroyed, `GameObject.AddComponent`, coroutines and the clock. `UnityPlayer.Play(seconds)` lets time pass frame by frame and runs the coroutines. Every public type and member in it is compared with the real module on each run, so it cannot drift from Unity.
- **Harmony** is the real one (HarmonyX; the version BepInEx 5 brings does not run on .NET 8, a newer one with the same API does).
- **Running an adapter** (`AdapterRun`): a new game. It writes the connection file Kastrel would write into the profile (the tests' own folder, where the adapter DLL is), or none, and calls the plugin's `Awake`. The patches it installs are real, so calling a stand-in's method runs the adapter's prefix or postfix. `World.Unity(obj, "Start")` calls a game method the way Unity does. `Patched` lists what the adapter patched.
- **The kit and the connection file** (`Shared.cs`): every adapter carries its own copy of `kit/Kit.cs` and `lib/KastrelConnect.cs`, so each copy is tested in each adapter.

## MelonLoader

The adapters of the kits `melonloader` (IL2CPP games, .NET 6) and `melonloader-net35` (Mono games) run here too, on .NET 8 like the others.

- **MelonLoader** (`tests/melonloader`): the real `MelonLoader.dll` logs through MelonLoader's native side and fails outside the game. In its place the tests have their own, with the few types the adapters and the mods' stand-ins use: `MelonMod` and its callbacks, `MelonLogger.Instance` (which keeps what was logged), the assembly attributes and `MelonPreferences_Entry<T>`. Every public type and member in it is compared on each run with the real one from NuGet, in 0.7.0 (what the adapters are built against) and 0.7.3 (the newest), `lib/net35` and `lib/net6.0` each.
- **Running an adapter** (`MelonRun`, `tests/MelonHarness.cs`): a new game. It writes Kastrel's file (or none), makes the melon with its constructor, sets `LoggerInstance` and `HarmonyInstance` as MelonLoader does, then calls `OnEarlyInitializeMelon`, `OnInitializeMelon` and `OnLateInitializeMelon`. Given the stand-in of the mod's melon, it calls the mod's callback first each time, as MelonLoader does for a melon the adapter depends on. `Scene(name)` reports a scene to both, `Play(seconds)` lets time pass frame by frame on the adapter's own clock (`Later.Now`) and calls `OnUpdate`. `Log` and `Patched` work as in `AdapterRun`.
- Not covered: whether the adapter's `MelonGame` and `MelonAdditionalDependencies` match the mod's. The build does not compare those either.

## Coverage

The build counts the lines of each adapter (with its copy of kit and library) that the tests ran. Below 95 % for any adapter the build fails, just as when a test fails. To see it yourself:

```powershell
dotnet tool restore
dotnet build tests -c Debug -p:DebugType=portable -o build/tests
dotnet coverlet build/tests/Tests.dll --target dotnet --targetargs build/tests/Tests.dll --include "[Kastrel.*]*" --format cobertura --output build/coverage/
```

What stays uncovered are branches the game never takes, such as a game method an adapter patches not existing at all.

## The other test programs

Loaders that cannot share one program with BepInEx 5 have their own, every folder named `tests...` with one project file: [`tests-il2cpp/`](../tests-il2cpp/README.md) for BepInEx 6 in IL2CPP games and [`tests-gdweave/`](../tests-gdweave/README.md) for GDWeave. A kit says which one its adapters are tested in (`"tests"` in its `kit.json`). The build runs each through coverlet with the same 95 % and reads the stand-ins of all of them, this one first.

What all of them share is in `tests/shared/`, compiled here and linked by the others: `Checks`, `World`, `Proxy` (a Kastrel listening on a port) and `[FromGame]` in `Core.cs`, and in `Kit.cs` the checks of what every adapter carries along, whatever its kit (`KitChecks.Ref`, `Later` and `ConnectFile`).

## What only the game can test

The game's own types are stand-ins written by hand, and Unity is a stand-in that only does what the adapters need. Whether the real game behaves the same, and how APLC and the other mods react, only the game shows. That is the last step in "Adding a game": play it once through Kastrel.

## Adding tests for a game

1. `tests/<community>/Mod.cs`: stand-ins for every type and member in the adapter's `requires`, written after `describe`, and for the game's types it touches (`[FromGame]`, with their real base types).
2. `tests/<community>/Tests.cs`: one static class with a `Run()` that `Program.cs` calls. Start the game with `AdapterRun`, then do what the game does. Cover every case the adapter tells apart: not started by Kastrel, Kastrel not running, already connected, host and other players, the game or mod failing, and waiting too long.

This folder is not part of an adapter's sources: changing a test never publishes a new adapter version.
