// The WEBFISHING adapter (mwmw-Archipelago), started like GDWeave starts it, then the mod's
// main.gd loaded the way GDWeave changes it in the game. No C# runs once the game is up, so cases
// like "already connected" or "the mod not up yet" do not exist here: the added line runs when the
// mod itself has just built its menu, and the mod's connect_to_server disconnects first anyway.
using System;
using System.Linq;
using Kastrel.Connect.Build;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Webfishing
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.WEBFISHING.Adapter);
        const string Main = WebfishingMod.Main;

        static string Added(int port, string slot = "Mag", string password = "secret")
        {
            return "\tcall_deferred(\"connect_to_server\", \"127.0.0.1\", \"" + port + "\", " + GdScript.Text(new GdScript.Token(GdScript.Constant, slot))
                + ", " + GdScript.Text(new GdScript.Token(GdScript.Constant, password)) + ")";
        }

        public static void Run()
        {
            var unchanged = Script.Lines(Script.Fixture("webfishing", Main));
            Same("the stand-in of main.gd: what adapter.json requires", new[]
            {
                "func connect_to_server(url, port, slot_name, password):", "\tpass", "func _on_node_added(node):", "\tout(\"Added UI\")",
            }, unchanged);

            Section("webfishing: the game starts");
            var run = new AdapterRun(Adapter, "webfishing", null);
            Same("not started by Kastrel: no script is changed", 0, run.ScriptMods.Count);
            Same("and it says so", new[] { "Information: Not started by Kastrel with Archipelago on. Nothing to do." }, run.Log);
            Same("main.gd stays as it is", unchanged, Script.Lines(run.Load(Main)));

            run = new AdapterRun(Adapter, "webfishing", AdapterRun.Connection(World.ClosedPort()));
            Same("Kastrel not running: nothing either", 0, run.ScriptMods.Count);
            Same("and it says so", new[] { "Warning: Kastrel is not running. Connect in the game as usual." }, run.Log);

            using (var proxy = new Proxy())
            {
                run = new AdapterRun(Adapter, "webfishing", AdapterRun.Connection(proxy.Port));
                Same("started by Kastrel: one script mod", 1, run.ScriptMods.Count);
                Same("and it says where it connects", new[] { "Information: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag." }, run.Log);
                run.Log.Clear();
                var main = run.Load(Main);
                Same("main.gd calls connect_to_server right after the mod built its menu, as the Connect button would", new[]
                {
                    "func connect_to_server(url, port, slot_name, password):", "\tpass", "func _on_node_added(node):", "\tout(\"Added UI\")", Added(proxy.Port),
                }, Script.Lines(main));
                Same("and says so", new[] { "Information: Added a line to _on_node_added in res://mods/mwmw.Archipelago/main.gdc." }, run.Log);
                var args = main.SkipWhile(t => !(t.Type == GdScript.Identifier && (string)t.Value == "call_deferred")).Where(t => t.Type == GdScript.Constant).Select(t => t.Value).ToList();
                Check("the port is text, as the mod adds it to \"wss://\" + url + \":\"", args[2] is string p && p == proxy.Port.ToString(), string.Join(", ", args));
                var parameters = Script.Entries("webfishing").Single(e => e.Function == "connect_to_server").Header.Count(t => t.Type == GdScript.Identifier) - 1;
                Same("one value for each parameter of connect_to_server", parameters, args.Count - 1);
                Same("each time the game loads main.gd", Script.Lines(main), Script.Lines(run.Load(Main)));
                Same("no other script of the game or the mod is changed", Script.Lines(Script.Fixture("webfishing", Main)), Script.Lines(run.Load("res://Scenes/HUD/Esc Menu/esc_menu.gdc", Script.Fixture("webfishing", Main))));

                run = new AdapterRun(Adapter, "webfishing", AdapterRun.Connection(proxy.Port, role: "join"));
                Check("joining another player's game: every player connects to their own slot", Script.Lines(run.Load(Main)).Contains(Added(proxy.Port)));

                var slot = "Mag \"the\" \\ Fisher é 🐟";
                run = new AdapterRun(Adapter, "webfishing", AdapterRun.Connection(proxy.Port, slot: slot, password: "p\"w\\d\n"));
                var values = run.Load(Main).Where(t => t.Type == GdScript.Constant).Select(t => t.Value as string).ToList();
                Check("slot and password reach the mod exactly as Kastrel wrote them", values.Contains(slot) && values.Contains("p\"w\\d\n"), string.Join(" | ", values));

                run = new AdapterRun(Adapter, "webfishing", AdapterRun.Connection(proxy.Port, password: null));
                Check("no password: an empty one, as the empty field", Script.Lines(run.Load(Main)).Contains(Added(proxy.Port, password: "")));

                run = new AdapterRun(Adapter, "webfishing", AdapterRun.Connection(proxy.Port));
                run.Log.Clear();
                var changed = Script.Of("func _on_node_added(node):", "\tout(\"Added the UI\")");
                Same("the mod changed and the line is gone: main.gd stays as it is", Script.Lines(changed), Script.Lines(run.Load(Main, changed)));
                Same("and it says so", new[] { "Warning: _on_node_added in res://mods/mwmw.Archipelago/main.gdc has 0 places to add to instead of one. The mod changed; connect in the game as usual." }, run.Log);
            }
        }
    }
}
