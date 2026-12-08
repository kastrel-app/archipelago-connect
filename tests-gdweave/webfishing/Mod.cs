// The mwmw-Archipelago script the adapter changes. Its stand-in is built from the "res://" entries
// of "requires" in games/webfishing/adapter/adapter.json (Script.Fixture), which the build finds in
// the newest version of the mod: connect_to_server(url, port, slot_name, password) and the line
// out("Added UI") in _on_node_added(node). Nothing else of the script is written here: the build
// could not compare it. How the line lands inside an if block is the kit's check (tests-gdweave/Kit.cs).
namespace Kastrel.Connect.Tests
{
    static class WebfishingMod
    {
        public const string Main = "res://mods/mwmw.Archipelago/main.gdc";
    }
}
