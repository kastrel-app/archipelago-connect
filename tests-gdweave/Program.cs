// dotnet run --project tests-gdweave
//     Runs every adapter of the GDWeave kit against scripts built from its "requires" entries, and
//     checks what each adapter carries along. Needs GDWeave.dll, which the Builder downloads and
//     checks (dotnet run --project tools/Builder -- build).
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Program
    {
        static int Main()
        {
            // one class per game (tests-gdweave/<community>/Tests.cs), each with a static Run()
            var games = typeof(Program).Assembly.GetTypes()
                .Where(t => t.Namespace == typeof(Program).Namespace && t.IsAbstract && t.IsSealed && t.GetMethod("Run", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) != null)
                .OrderBy(t => t.Name, StringComparer.Ordinal);
            foreach (var game in games) game.GetMethod("Run", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes).Invoke(null, null);

            // what every adapter carries along: the kit and the reader of Kastrel's file, each copy of them
            var adapters = Directory.GetFiles(AppContext.BaseDirectory, "Kastrel.*.dll")
                .Select(f => Assembly.Load(AssemblyName.GetAssemblyName(f)))
                .OrderBy(a => a.GetName().Name, StringComparer.Ordinal)
                .ToList();
            Check("every adapter is here", adapters.Count >= 1, string.Join(", ", adapters));
            foreach (var adapter in adapters)
            {
                GdweaveKit.Of(adapter);
                KitChecks.ConnectFile(adapter);
            }
            AdapterRun.Stop();
            Console.WriteLine();
            Console.WriteLine(Failed == 0 ? "all checks passed" : Failed + " checks failed");
            return Failed == 0 ? 0 : 1;
        }
    }
}
