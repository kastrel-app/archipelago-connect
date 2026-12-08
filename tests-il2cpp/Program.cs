// dotnet run --project tests-il2cpp
//     Runs every adapter of the kit bepinex-il2cpp against the stand-ins, then checks what each one
//     carries along. The build (tools/Builder) runs this and then compares the stand-ins with the
//     newest mods.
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
            // every adapter beside the tests: its copy of the kit and of the reader of Kastrel's file;
            // first, while each Later still has its own clock (a game's test puts the tests' clock there)
            var adapters = Directory.GetFiles(AppContext.BaseDirectory, "Kastrel.*.dll")
                .Select(f => Assembly.Load(AssemblyName.GetAssemblyName(f)))
                .OrderBy(a => a.GetName().Name, StringComparer.Ordinal)
                .ToList();
            Section("the adapters");
            Check("every adapter is here", adapters.Count >= 1, string.Join(", ", adapters));
            foreach (var adapter in adapters)
            {
                KitChecks.Ref(adapter);
                KitChecks.Later(adapter);
                FrameChecks.Hook(adapter);
                KitChecks.ConnectFile(adapter);
            }

            // one class per game (tests-il2cpp/<community>/Tests.cs), each with a static Run()
            var games = typeof(Program).Assembly.GetTypes()
                .Where(t => t.Namespace == typeof(Program).Namespace && t.IsAbstract && t.IsSealed && t.GetMethod("Run", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) != null)
                .OrderBy(t => t.Name, StringComparer.Ordinal);
            foreach (var game in games) game.GetMethod("Run", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes).Invoke(null, null);
            AdapterRun.Stop();
            StandInChecks.All();

            Console.WriteLine();
            Console.WriteLine(Failed == 0 ? "all checks passed" : Failed + " checks failed");
            return Failed == 0 ? 0 : 1;
        }
    }
}
