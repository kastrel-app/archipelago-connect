// The {{community}} adapter: every case it tells apart (see tests/README.md). MelonRun starts it
// the way MelonLoader does.
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class {{suite}}
    {
        public static void Run()
        {
            Section("{{community}}");
            Check("TODO: test the adapter", false);
        }
    }
}
