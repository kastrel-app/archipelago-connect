# Kastrel Archipelago Connect

Lets [Kastrel](https://github.com/kastrel-app/kastrel) connect a game's Archipelago mod to a multiworld, so nobody has to type an address, slot or password in the game.

- [`protocol/`](protocol/README.md): how a mod learns that Kastrel started the game and where to connect.
- [`lib/KastrelConnect.cs`](lib/KastrelConnect.cs): that protocol in one file without dependencies, to copy into a mod.
- `games/`: one folder per game, named after its Thunderstore community. It says which Archipelago mod the game uses and which companion mods Kastrel installs with it.
- `games/<community>/adapter/`: for mods that do not know the protocol, a small plugin of ours for the game's mod loader that adds it while the game runs. The original mod stays untouched.
- `kit/` and `kits/`: what every adapter of one loader is built with (see [Kits](#kits)).
- [`tests/`](tests/README.md) and the other `tests...` folders: run the adapters outside the game, with the real Harmony and stand-ins for Unity and the loaders, against stand-ins of the mods, which the build compares with the real mods.

## How Kastrel uses this

When a profile is switched to Archipelago, Kastrel looks the game up in `index.json` of the release [`packages`](../../releases/tag/packages). If there is an entry, it installs the Archipelago mod from Thunderstore and the companions, our adapters from that release. Kastrel only trusts the index with a valid signature (`index.json.sig`, Ed25519) and every package only with the checksum the index names.

## Adding a game

```
dotnet run --project tools/Builder -- new <community> <Namespace-ModName> [--kit <kit>]
```

creates `games/<community>/` with `manifest.json` and an adapter skeleton, for BepInEx 5 or for the kit named (see [Kits](#kits)). Then:

1. Read the mod's source and find where it connects after the player entered the data.
2. Write the adapter: patch the moment the mod would connect, read the connection with `KastrelConnect.TryGet`, call the mod's connect function. Reach game and mod by name through `Ref` (in `kit/Kit.cs`, for the other kits in `kits/shared/Ref.cs`), so the adapter builds without their DLLs.
3. List every mod member the adapter uses in `requires` of `adapter.json`. The build checks them against the newest version of the mod, every week too. For a mod written in GDScript the entries name its scripts instead (see [Kits](#kits)).
4. Set `archipelagoGame`, `hostOnly` and the mod's plugin ID.
5. Write stand-ins and tests in `tests/<community>/`, or in the test program of the kit (see [tests/README.md](tests/README.md)). `dotnet run --project tools/Builder -- describe <community> <Namespace.Type>` shows the mod's types as the check sees them.
6. Test it in the game through Kastrel, then take `"untested": true` out of `manifest.json`.

A mod that supports the protocol itself needs no adapter: leave `companions` empty.

`manifest.json`:

| Field | Meaning |
|---|---|
| `archipelagoGame` | The game's name as Archipelago spells it. |
| `mod` | The Archipelago mod on Thunderstore, `Namespace-Name`. |
| `hostOnly` | Only the host's game connects to the multiworld; the others get everything through the host. `false` when every player connects, even if the host hands out the connection (APLC). |
| `untested` | `true` until somebody played the game through Kastrel with this entry and it connected. The adapter passed its tests against the mod, but nobody saw it in the game yet. Kastrel can say so. Leave it out once it is confirmed. |
| `companions` | Installed with the mod: `{ "source": "kastrel", "path": "adapter" }` for one of ours, `{ "source": "thunderstore", "package": "Namespace-Name" }` for any other. A mod that does not name its mod loader among its Thunderstore dependencies gets the loader here, first. |
| `checkAlso` | Further Thunderstore packages the mod's code is in, when it is spread over more than one (`["Namespace-Name"]`). The build checks the adapter and the stand-ins against all of them. |

## Kits

A kit is what the adapters of one mod loader are built with: the build file, and a few sources compiled into each adapter. An adapter's project file is named after its kit, and that name is all that says which kit it is.

| Kit | Project file | For | Tests |
|---|---|---|---|
| BepInEx 5 (`kit/`, `games/Directory.Build.props`) | `Adapter.csproj` | Unity games with Mono | `tests/` |
| `kits/bepinex-net35` | `bepinex-net35.csproj` | BepInEx 5 in old Unity games on .NET Framework 3.5 | `tests/` |
| `kits/bepinex-il2cpp` | `bepinex-il2cpp.csproj` | BepInEx 6 in IL2CPP games | `tests-il2cpp/` |
| `kits/melonloader` | `melonloader.csproj` | MelonLoader in IL2CPP games | `tests/` |
| `kits/melonloader-net35` | `melonloader-net35.csproj` | MelonLoader in Mono games | `tests/` |
| `kits/gdweave` | `gdweave.csproj` | GDWeave 2.0.14 in Godot 3 games (WEBFISHING), whose mods are GDScript | `tests-gdweave/` |

A kit in `kits/<kit>/` holds `Adapter.props` (imported by the `Directory.Build.props` beside the adapter's project file), its own sources, `kit.json` and a `skeleton/` for `new --kit`. `kit.json` names what else goes into its adapters (`"sources"`, counted in their source hash), the test program its adapters are tested in when that is not `tests` (`"tests"`), and the folder of the kit whose skeleton it shares (`"skeleton"`: `kits/melonloader`, or `kit` for BepInEx 5). `kits/shared/` is for all of them: `Ref`, and `Later`, which waits without Unity.

A kit for a loader that is no .NET plugin loader says more in `kit.json`:

| Field | Meaning |
|---|---|
| `reference` | An assembly its adapters and tests are built against that is on no package feed: the Thunderstore `package`, its exact `version`, the `file` in it, the file's `sha256` and the MSBuild `property` that takes its path. The build downloads it into `refs/_kits/<kit>/` and only uses it with exactly that checksum. |
| `zip` | Where the adapter goes in its package when the loader does not look in the package's root: the `folder`, and `templates` beside the kit's files that are written next to it, filled in from `adapter.json` (`{{name}}`, `{{description}}`, `{{version}}`, ...). |
| `dependencies` | Where the loader's mods name themselves: files of the mod's package (`in`, `*` for any folder) and the `key` in them. Every entry of `"dependencies"` in an adapter's `adapter.json` has to be such a name in the newest version of the mod. |

GDWeave mods are GDScript in a `.pck`, so a GDWeave adapter adds a line to the mod's own script while the game loads it (`AddLine` in `kits/gdweave/Kit.cs`). Its `requires` name what that needs, and the build reads the mod's `.pck` for them:

- `res://path/script.gdc::function(first, second)`: the function with exactly these parameter names;
- `res://path/script.gdc::function(first): line`: that function with this line in it, alone on its line and exactly once.

The build fails on a pack or script format it does not know instead of guessing. `describe` lists .NET types only. `dotnet run --project tests-gdweave` needs the GDWeave.dll the Builder downloads, so a fresh clone runs the build once first.

The BepInEx 5 kit and `lib/KastrelConnect.cs` are in the source hash of every BepInEx 5 adapter. Changing them publishes a new version of each, so a new loader gets a kit of its own.

## Building

Needs the .NET SDK 8 or newer.

```
dotnet run --project tools/Builder -- build
```

runs the library checks and the adapter tests, builds every adapter, checks it and its stand-ins against the newest version of its mod and writes the packages and `index.json` to `dist/`. Pull requests run the same without publishing.

Everything here is tested, and the tests have to run at least 95 % of the lines of each part, or the build fails:

- `lib/KastrelConnect.cs`: `lib/tests`;
- every adapter, with its copy of its kit and the library: `tests/` and the other test programs, every folder named `tests...` (see [tests/README.md](tests/README.md));
- the Builder: `tools/BuilderTests`, its parts one by one and whole builds of a copy of this repository against a Thunderstore served on the computer (only the kits' pinned references come from thunderstore.io). It takes a few minutes and runs before every build in CI:

```
dotnet tool restore
dotnet build tools/BuilderTests -c Debug -o build/builder-tests
dotnet coverlet build/builder-tests/BuilderTests.dll --target dotnet --targetargs build/builder-tests/BuilderTests.dll --include "[Builder]*" --threshold 95 --threshold-type line
```

Test code itself is not counted.

## Publishing

Every push to `main` publishes new adapter versions, then the new index. The build keeps a hash of each adapter's sources (with its kit, the library and the build file); when they changed since the published version, it raises the patch version itself and commits `adapter.json` back as "Adapter versions". Pull that before working on. A published version is never replaced; raise `version` by hand only for a bigger step (1.1.0, 2.0.0).

## Made with AI

This project is developed with AI coding tools, openly and on purpose. That is how one person in their spare time can build and maintain it and give it to the community for free. It is not unchecked: the build only publishes what passes its tests, which have to cover at least 95 % of every part, and every adapter is compared with the real mod it works with.

If software made this way is not for you, that is fine; nobody has to use it. Whether AI is used here is not up for discussion, and issues about it will be closed.

## License

MIT, see [LICENSE](LICENSE).
