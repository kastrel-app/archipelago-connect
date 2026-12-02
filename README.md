# Kastrel Archipelago Connect

Lets [Kastrel](https://github.com/kastrel-app/kastrel) connect a game's Archipelago mod to a multiworld, so nobody has to type an address, slot or password in the game.

- [`protocol/`](protocol/README.md): how a mod learns that Kastrel started the game and where to connect.
- [`lib/KastrelConnect.cs`](lib/KastrelConnect.cs): that protocol in one file without dependencies, to copy into a mod.
- `games/`: one folder per game, named after its Thunderstore community. It says which Archipelago mod the game uses and which companion mods Kastrel installs with it.
- `games/<community>/adapter/`: for mods that do not know the protocol, a small BepInEx plugin of ours that adds it while the game runs. The original mod stays untouched.
- [`tests/`](tests/README.md): runs the adapters outside the game, with the real Harmony and a stand-in for Unity, against stand-ins of the mods, which the build compares with the real mods.

## How Kastrel uses this

When a profile is switched to Archipelago, Kastrel looks the game up in `index.json` of the release [`packages`](../../releases/tag/packages). If there is an entry, it installs the Archipelago mod from Thunderstore and the companions, our adapters from that release. Kastrel only trusts the index with a valid signature (`index.json.sig`, Ed25519) and every package only with the checksum the index names.

## Adding a game

```
dotnet run --project tools/Builder -- new <community> <Namespace-ModName>
```

creates `games/<community>/` with `manifest.json` and an adapter skeleton. Then:

1. Read the mod's source and find where it connects after the player entered the data.
2. Write the adapter: patch the moment the mod would connect, read the connection with `KastrelConnect.TryGet`, call the mod's connect function. Reach game and mod by name through `Ref` (in `kit/Kit.cs`), so the adapter builds without their DLLs.
3. List every mod member the adapter uses in `requires` of `adapter.json`. The build checks them against the newest version of the mod, every week too.
4. Set `archipelagoGame`, `hostOnly` and the mod's plugin ID.
5. Write stand-ins and tests in `tests/<community>/` (see [tests/README.md](tests/README.md)). `dotnet run --project tools/Builder -- describe <community> <Namespace.Type>` shows the mod's types as the check sees them.
6. Test it in the game through Kastrel.

A mod that supports the protocol itself needs no adapter: leave `companions` empty.

`manifest.json`:

| Field | Meaning |
|---|---|
| `archipelagoGame` | The game's name as Archipelago spells it. |
| `mod` | The Archipelago mod on Thunderstore, `Namespace-Name`. |
| `hostOnly` | Only the host's game connects to the multiworld; the others get everything through the host. `false` when every player connects, even if the host hands out the connection (APLC). |
| `companions` | Installed with the mod: `{ "source": "kastrel", "path": "adapter" }` for one of ours, `{ "source": "thunderstore", "package": "Namespace-Name" }` for any other. |

## Building

Needs the .NET SDK 8 or newer.

```
dotnet run --project tools/Builder -- build
```

runs the library checks and the adapter tests, builds every adapter, checks it and its stand-ins against the newest version of its mod and writes the packages and `index.json` to `dist/`. Pull requests run the same without publishing.

Everything here is tested, and the tests have to run at least 95 % of the lines of each part, or the build fails:

- `lib/KastrelConnect.cs`: `lib/tests`;
- every adapter, with its copy of the kit and the library: `tests/` (see [tests/README.md](tests/README.md));
- the Builder: `tools/BuilderTests`, its parts one by one and whole builds of a copy of this repository against a Thunderstore served on the computer. It takes a few minutes and runs before every build in CI:

```
dotnet tool restore
dotnet build tools/BuilderTests -c Debug -o build/builder-tests
dotnet coverlet build/builder-tests/BuilderTests.dll --target dotnet --targetargs build/builder-tests/BuilderTests.dll --include "[Builder]*" --threshold 95 --threshold-type line
```

Test code itself is not counted.

## Publishing

Every push to `main` publishes new adapter versions, then the new index. The build keeps a hash of each adapter's sources (with the kit, the library and the shared build file); when they changed since the published version, it raises the patch version itself and commits `adapter.json` back as "Adapter versions". Pull that before working on. A published version is never replaced; raise `version` by hand only for a bigger step (1.1.0, 2.0.0).

## Made with AI

This project is developed with AI coding tools, openly and on purpose. That is how one person in their spare time can build and maintain it and give it to the community for free. It is not unchecked: the build only publishes what passes its tests, which have to cover at least 95 % of every part, and every adapter is compared with the real mod it works with.

If software made this way is not for you, that is fine; nobody has to use it. Whether AI is used here is not up for discussion, and issues about it will be closed.

## License

MIT, see [LICENSE](LICENSE).
