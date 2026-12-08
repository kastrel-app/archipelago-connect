# Adapter tests for IL2CPP games

`dotnet run --project tests-il2cpp` runs every adapter of the kit `bepinex-il2cpp` (BepInEx 6, `BasePlugin`) outside the game, the way the game would start it. It works like [`tests/`](../tests/README.md); this page says what differs. The build runs it through coverlet like `tests/` and compares its stand-ins with the newest mods.

## Why a program of its own

BepInEx 6 is the same NuGet package (`BepInEx.Core`) and the same type names (`BepInEx.BepInPlugin`, `BepInEx.Logging.ManualLogSource`) as the BepInEx 5 in `tests/`, at another version. One program cannot hold both. This one references `..\games\*\adapter\bepinex-il2cpp.csproj` only, and links what every test program shares from `tests/shared/` (`Checks`, `World`, `Proxy`, `[FromGame]`, `KitChecks`).

## What differs from tests/

- **The loader is the real one**: `BepInEx.Unity.IL2CPP` and `BepInEx.Core` 6.0.0-be.665, the build the adapters are compiled against. Harmony is HarmonyX 2.16.1 (the 2.10 of BepInEx 6 does not run on .NET 8; the API is the same). Like the kit, the program downloads BepInEx's DLLs and references them directly (here copied next to the tests), because BepInEx.Unity.IL2CPP as a package pulls in Cpp2IL from a feed of its own; what they need at run time comes from nuget.org (HarmonyX with the MonoMod it brings, SemanticVersioning). So it restores from the BepInEx feed and nuget.org only.
- **No Unity**: an IL2CPP game's Unity is native code, and the adapters do not use it. `Unity.cs` only has the base types the mods' injected classes derive from (`UnityEngine.MonoBehaviour` and its bases, each with the `(IntPtr)` constructor), as `[FromGame]` stand-ins in this program's own DLL. They are compared with nothing: the game's interop assemblies, where the real ones live, are made by BepInEx on the game's first start.
- **Starting an adapter** (`AdapterRun`, `Harness.cs`): a new game. It writes Kastrel's file (or none), makes the plugin the way `BasePlugin`'s constructor leaves it (log and config file set, without the loader that constructor needs) and calls `Load()`. Every static field of the adapter is reset first. `first` runs before that, for what BepInEx loads before the adapter: the mod (`AdapterRun.Plugin<T>()` makes a stand-in of the mod's plugin the same way, then call its `Load()`). `AdapterRun.Fresh(type)` resets a stand-in's statics, `SaveConfig` and `ConfigText` write and read a plugin's config file as BepInEx keeps it (in the tests' own `config` folder).
- **Time and frames** (`Frames`, `Harness.cs`): the kit has no Unity clock. Its `Later` asks `Later.Now`, which `AdapterRun` points at `Frames.Now`, and it runs when the mod's method the adapter hooked runs. `Frames.Play(seconds, update)` calls that method once a frame, 16 frames a second, while the clock moves; `Play(0)` is one frame. For a private method: `() => World.Unity(obj, "Update")`.
- **The kit's own part** (`Kit.cs`): besides `KitChecks.Ref`, `Later` and `ConnectFile`, every adapter's copy of the frame hook (`Frame.Hook`) is checked: a method found, not found, and a name Harmony cannot read.
- **Its stand-ins as the build reads them**: the Unity types are `[FromGame]`, and every stand-in of a mod's MonoBehaviour has the constructor taking the native pointer, which the build then compares with the mod's.

## Adding tests for a game

`dotnet run --project tools/Builder -- new <community> <Namespace-ModName> --kit bepinex-il2cpp` writes `tests-il2cpp/<community>/` with a start. Then as in `tests/`: `Mod.cs` with the stand-ins (the mod's plugin derives from the real `BepInEx.Unity.IL2CPP.BasePlugin`, its MonoBehaviours from `UnityEngine.MonoBehaviour` with their `(IntPtr ptr)` constructor), `Tests.cs` with one static class and its `Run()`. A type both programs need (the Archipelago client library) is written in each; the build reads `tests/` first.

This folder is not part of an adapter's sources: changing a test never publishes a new adapter version.
