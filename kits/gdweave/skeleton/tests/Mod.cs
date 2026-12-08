// The {{mod}} scripts the adapter changes. Their stand-ins are built from the "res://" entries of
// "requires" in games/{{community}}/adapter/adapter.json (Script.Fixture), which the build finds in
// the newest version of the mod. Write nothing else of the scripts here: the build could not compare it.
namespace Kastrel.Connect.Tests
{
    static class {{suite}}Mod
    {
        // TODO: the script the adapter changes, as in adapter.json
        public const string Main = "res://TODO.gdc";
    }
}
