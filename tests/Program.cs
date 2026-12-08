// dotnet run --project tests
//     Runs every adapter against the stand-ins, and checks the stand-in check itself. The build
//     (tools/Builder) runs this and then compares the stand-ins with the newest mods.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Kastrel.Connect.Build;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Program
    {
        static int Main()
        {
            // one class per game (tests/<community>/Tests.cs), each with a static Run()
            var games = typeof(Program).Assembly.GetTypes()
                .Where(t => t.Namespace == typeof(Program).Namespace && t.IsAbstract && t.IsSealed && t.GetMethod("Run", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) != null)
                .OrderBy(t => t.Name, StringComparer.Ordinal);
            foreach (var game in games) game.GetMethod("Run", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes).Invoke(null, null);
            StandInCheck();
            UnityCheck();
            MelonCheck();
            MelonRun.Stop();
            Console.WriteLine();
            Console.WriteLine(Failed == 0 ? "all checks passed" : Failed + " checks failed");
            return Failed == 0 ? 0 : 1;
        }

        /// <summary>The comparison the build makes between stand-ins and a mod, on a mod made up here.</summary>
        static void StandInCheck()
        {
            Section("the stand-in check");
            var standIns = Signatures.Read(new[] { typeof(Program).Assembly.Location });
            var chat = standIns.Types["APLC.ChatHandler"];
            const string set = "method static System.Void SetConnectionInfo(System.String url, System.Int32 port, System.String slot, System.String password)";
            Check("a stand-in is read with its full signature", chat.Members.Contains(set), string.Join(" | ", chat.Members));
            Check("game types are marked", standIns.Types["ES3"].FromGame && standIns.Types["Unity.Netcode.NetworkBehaviour"].FromGame && !chat.FromGame);
            Check("the tests' own types are no stand-ins", !Signatures.IsStandIn(standIns.Types[typeof(Program).FullName]) && Signatures.IsStandIn(chat));
            Check("inherited members are found", standIns.Has("StartOfRound", "property System.Boolean IsServer"));

            Signatures Mod(params (string Type, string Base, string[] Members)[] types)
            {
                var s = new Signatures();
                foreach (var (type, b, members) in types) s.Types[type] = new Signatures.TypeInfo(type, b, false, members.ToList());
                return s;
            }
            var exact = Mod(("APLC.ChatHandler", "System.Object", new[] { set, "method static System.Void SendConnectionRequest()" }));
            Same("the same signature, with more around it, passes", new string[0], Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), exact));

            var renamed = Mod(("APLC.ChatHandler", "System.Object", new[] { set.Replace("String url", "String address") }));
            var problems = Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), renamed);
            Check("a renamed parameter fails (Harmony binds by name)", problems.Count == 1 && problems[0].Contains("String address"), string.Join(" | ", problems));

            var retyped = Mod(("APLC.ChatHandler", "System.Object", new[] { set.Replace("Int32 port", "String port") }));
            Check("another parameter type fails", Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), retyped).Count == 1);

            var instance = Mod(("APLC.ChatHandler", "System.Object", new[] { set.Replace("static ", "") }));
            Check("an instance method in place of a static one fails", Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), instance).Count == 1);

            var gone = Mod(("APLC.ChatHandler", "System.Object", new string[0]));
            Check("a member the mod dropped fails", Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), gone).Count == 1);

            var rebased = Mod(("APLC.ChatHandler", "UnityEngine.MonoBehaviour", new[] { set }));
            Check("another base type fails", Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), rebased).Any(p => p.Contains("derives from")));

            Same("game types are not compared", new string[0], Signatures.Mismatches(Filter(standIns, "ES3"), Mod(("ES3", "System.Object", new string[0]))));
            Same("types the mod does not have are left to the build", new string[0], Signatures.Mismatches(Filter(standIns, "APLC.ChatHandler"), Mod()));
        }

        /// <summary>tests/unity stands in for Unity: every type and member in it has to be Unity's own, exactly so.</summary>
        static void UnityCheck()
        {
            Section("the stand-in of Unity");
            var real = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "UnityCoreModule").Value;
            Check("Unity's own module is there to compare with", File.Exists(real), real);
            var unity = Signatures.Read(new[] { real }, publicOnly: true);
            var standIn = Signatures.Read(new[] { typeof(UnityEngine.Object).Assembly.Location }, publicOnly: true);
            var types = standIn.Types.Values.Where(Signatures.IsStandIn).Select(t => t.Name).ToList();
            Check("it has types", types.Count > 5, string.Join(", ", types));
            Same("each of them is one of Unity's", new string[0], types.Where(t => !unity.Types.ContainsKey(t)));
            Same("with Unity's members exactly", new string[0], Signatures.Mismatches(standIn, unity));
        }


        /// <summary>
        /// tests/melonloader stands in for MelonLoader: every type and member in it has to be
        /// MelonLoader's own, exactly so, in the oldest 0.7 the adapters are built against and in
        /// the newest, for Mono games (net35) and IL2CPP games (net6.0) alike.
        /// </summary>
        static void MelonCheck()
        {
            Section("the stand-in of MelonLoader");
            var reals = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Where(a => a.Key == "MelonLoader").Select(a => a.Value).ToList();
            Same("compared with 0.7.0 and 0.7.3, net35 and net6.0", 4, reals.Count);
            var standIn = Signatures.Read(new[] { typeof(MelonLoader.MelonMod).Assembly.Location }, publicOnly: true);
            var types = standIn.Types.Values.Where(Signatures.IsStandIn).Select(t => t.Name).ToList();
            Check("it has types", types.Count > 5, string.Join(", ", types));
            foreach (var real in reals)
            {
                // e.g. 0.7.0/lib/net35
                var parts = real.Split('/', '\\');
                var name = string.Join("/", parts.Skip(parts.Length - 4).Take(3));
                Check("MelonLoader " + name + " is there to compare with", File.Exists(real), real);
                var melon = Signatures.Read(new[] { real }, publicOnly: true);
                Same("each type is one of MelonLoader " + name + "'s", new string[0], types.Where(t => !melon.Types.ContainsKey(t)));
                Same("with its members exactly", new string[0], Signatures.Mismatches(standIn, melon));
            }
        }
        static Signatures Filter(Signatures all, string type)
        {
            var s = new Signatures();
            s.Types[type] = all.Types[type];
            return s;
        }
    }
}
