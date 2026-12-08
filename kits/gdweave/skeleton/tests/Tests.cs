// The {{community}} adapter ({{mod}}), started like GDWeave starts it, then the mod's script loaded
// the way GDWeave changes it in the game. See tests-gdweave/webfishing/Tests.cs for a full set.
using System;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class {{suite}}
    {
        static readonly Type Adapter = typeof({{namespace}}.Adapter);
        const string Main = {{suite}}Mod.Main;

        public static void Run()
        {
            Section("{{community}}: the game starts");
            var run = new AdapterRun(Adapter, "{{community}}", null);
            Same("not started by Kastrel: no script is changed", 0, run.ScriptMods.Count);
            Same("and it says so", new[] { "Information: Not started by Kastrel with Archipelago on. Nothing to do." }, run.Log);

            run = new AdapterRun(Adapter, "{{community}}", AdapterRun.Connection(World.ClosedPort()));
            Same("Kastrel not running: nothing either", 0, run.ScriptMods.Count);

            using (var proxy = new Proxy())
            {
                run = new AdapterRun(Adapter, "{{community}}", AdapterRun.Connection(proxy.Port));
                run.Log.Clear();
                var lines = Script.Lines(run.Load(Main));
                // TODO: the script with the added line, as the mod's own Connect button would call it
                Check("TODO: the line is added", false, string.Join(" | ", lines));
            }
        }
    }
}
