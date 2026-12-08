# Adapter tests for GDWeave games

`dotnet run --project tests-gdweave` runs every adapter of the kit `gdweave` outside the game, the way GDWeave would start it. It works like [`tests/`](../tests/README.md); this page says what differs. The build runs it through coverlet like `tests/`.

It needs `GDWeave.dll`, which is on no package feed. The Builder downloads it from Thunderstore as `kits/gdweave/kit.json` says and only keeps it with the checksum pinned there, so a fresh clone runs `dotnet run --project tools/Builder -- build` once first. Every build of this program checks that file against the checksum again before anything reads it (`kits/gdweave/GDWeave.props`).

## What differs from tests/

- **The mod is GDScript**, compiled, inside a `.pck`. There are no .NET stand-ins of it. The stand-in of a script is built from the `res://` entries in the adapter's `adapter.json` (`Script.Fixture`): the functions with their parameters, and the lines the adapter looks for. The build finds those same entries in the mod's real `.pck`, with the same reader (`tools/Builder/GdScript.cs`, linked here).
- **The loader is the real one**: GDWeave's own classes compile the script, parse it, run the adapter's script mods and write the result (`Script.Load`, doing what GDWeave's hook does). The tests then read what GDWeave wrote back with the build's reader and compare it line by line.
- **Starting an adapter** (`AdapterRun`, `Harness.cs`): a new game. It writes Kastrel's file (or none) and calls the adapter's constructor with a stand-in for `IModInterface`, whose log the tests can read. It also checks that every script mod the adapter registers is for a script its `requires` name.
- **The kit's own part** (`Kit.cs`): every adapter's copy of `AddLine` is checked: the line lands in the named function only, with the indentation of the line before it, once, also when GDWeave loads the script again; a missing or repeated anchor changes nothing and logs a warning; texts keep every character.

## Adding tests for a game

`dotnet run --project tools/Builder -- new <community> <Namespace-ModName> --kit gdweave` writes `tests-gdweave/<community>/` with a start. `Tests.cs` has one static class with a `Run()`. Cover every case the adapter tells apart: not started by Kastrel, Kastrel not running, host and other players, the script loaded again, and the mod's script changed.

This folder is not part of an adapter's sources: changing a test never publishes a new adapter version.
