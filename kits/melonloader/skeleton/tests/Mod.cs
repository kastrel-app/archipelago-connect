// Stand-ins for the {{mod}} types the adapter uses, with the mod's own names, signatures and
// parameter names (`dotnet run --project tools/Builder -- describe {{community}} <Namespace.Type>`).
// One for every entry of "requires" in adapter.json. Mark the game's own types [FromGame]. The
// mod's melon derives from the stand-in MelonLoader.MelonMod (tests/melonloader).
using Kastrel.Connect.Tests;
