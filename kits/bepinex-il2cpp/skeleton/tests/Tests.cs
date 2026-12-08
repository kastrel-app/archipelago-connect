// The {{community}} adapter: every case it tells apart (see tests-il2cpp/README.md).
using System;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class {{suite}}
    {
        static readonly Type Adapter = typeof({{namespace}}.Adapter);

        public static void Run()
        {
            Section("{{community}}");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            // then with AdapterRun.Connection(port) and a Proxy: Frames.Play(seconds, frame) with the
            // mod's hooked method as the frame, and what the stand-ins saw in World.Calls
            Check("TODO: test the adapter", false);
        }
    }
}
