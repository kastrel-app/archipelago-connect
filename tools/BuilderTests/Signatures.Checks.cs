using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Kastrel.Connect.Build.Tests
{
    static partial class Checks
    {
        static string Self { get { return typeof(Checks).Assembly.Location; } }

        static void SignatureReading()
        {
            Section("reading signatures");
            var all = Signatures.Read(new[] { Self });
            var d = all.Types["Sample.Derived"];
            Same("base type", "Sample.Base", d.Base);
            Check("arrays, by-ref, generics, pointers, function pointers and nested generic types",
                d.Members.Contains("method static System.String Take(System.Int32[] a, System.Int32[,] b, System.String& c, System.Collections.Generic.List`1<System.String> d, System.Int32* e, fnptr f, System.Collections.Generic.Dictionary`2+Enumerator<System.Int32,System.Int32> g)"),
                string.Join(" | ", d.Members));
            Check("generic methods and types", d.Members.Contains("method static !!0 Id(!!0 x)") && all.Types["Sample.Box`1"].Members.Contains("field !0 Value"));
            Check("constructors with their parameters", d.Members.Contains("method System.Void .ctor(System.Int32 x)"));
            Check("volatile fields as plain fields", d.Members.Contains("field System.Int32 V"));
            Check("properties, also without getter, and events",
                d.Members.Contains("property System.Int32 P") && d.Members.Contains("property System.Int32 WriteOnly") && d.Members.Contains("event System.Action E"));
            Check("static properties", all.Types["Sample.Base"].Members.Contains("property static System.String StaticProp"));
            Check("private and internal members too", d.Members.Contains("field System.Int32 hidden") && d.Members.Contains("method System.Void Internal()"));
            Check("nested types", all.Types.ContainsKey("Sample.Derived+Inner"));
            Same("a generic base type", "System.Collections.Generic.List`1<System.Int32>", all.Types["Sample.Listy"].Base);
            Check("[FromGame] marks a game type, other attributes do not", all.Types["Sample.Game"].FromGame && !all.Types["Sample.Old"].FromGame && !d.FromGame);
            Check("no types the compiler made", !all.Types.Keys.Any(k => k.Contains('<')));

            var pub = Signatures.Read(new[] { Self }, publicOnly: true);
            var pd = pub.Types["Sample.Derived"];
            Check("public only: no internal types", !pub.Types.ContainsKey("Sample.Hidden") && pub.Types.ContainsKey("Sample.Derived+Inner"));
            Check("no private or internal members", !pd.Members.Contains("field System.Int32 hidden") && !pd.Members.Contains("method System.Void Internal()"));
            Check("a property with one public accessor stays", pd.Members.Contains("property System.Int32 PrivateGet") && pd.Members.Contains("property System.Int32 WriteOnly"));

            var junk = Path.Combine(Path.GetTempPath(), "kastrel-not-dotnet-" + Guid.NewGuid().ToString("N") + ".dll");
            File.WriteAllText(junk, "not an assembly");
            try { Check("files that are no .NET assembly are skipped", Signatures.Read(new[] { junk }).Types.Count == 0); }
            finally { File.Delete(junk); }

            Check("Has looks in base types", all.Has("Sample.Derived", "field System.Int32 BaseField") && !all.Has("Sample.Derived", "field System.Int32 Nope") && !all.Has("No.Type", "x"));
            Check("HasName ignores the signature", all.HasName("Sample.Derived", "BaseField") && all.HasName("Sample.Derived", "Take") && !all.HasName("Sample.Derived", "Nope"));
            Same("the name of a member", "Take", Signatures.MemberName("method static System.String Take(System.Int32 a)"));
            Same("of a field", "V", Signatures.MemberName("field System.Int32 V"));
            Check("the tests' own types are no stand-ins",
                !Signatures.IsStandIn(new Signatures.TypeInfo("Kastrel.Connect.Tests.World", null, false, new List<string>())) && Signatures.IsStandIn(d));
        }

        static Signatures Mod(params (string Type, string Base, string[] Members)[] types)
        {
            var s = new Signatures();
            foreach (var (type, b, members) in types) s.Types[type] = new Signatures.TypeInfo(type, b, false, members.ToList());
            return s;
        }

        static Signatures Only(Signatures all, params string[] types)
        {
            var s = new Signatures();
            foreach (var t in types) s.Types[t] = all.Types[t];
            return s;
        }

        static void StandInComparison()
        {
            Section("comparing stand-ins with a mod");
            var all = Signatures.Read(new[] { Self });
            var standIn = Only(all, "Sample.Derived", "Sample.Game");
            var real = all.Types["Sample.Derived"].Members;
            Same("the same type with more around it", new string[0], Signatures.Mismatches(standIn, Mod(("Sample.Derived", "Sample.Base", real.Concat(new[] { "method System.Void More()" }).ToArray()))));
            var problems = Signatures.Mismatches(standIn, Mod(("Sample.Derived", "System.Object", real.Where(m => m != "method System.Void M()").Append("method System.Void M(System.Int32 x)").ToArray())));
            Same("another base type, and a member that differs, with what the mod has instead", new[]
            {
                "Sample.Derived derives from System.Object in the mod, the stand-in from Sample.Base",
                "Sample.Derived: the mod has no method System.Void M(); it has method System.Void M(System.Int32 x)",
            }, problems);
            problems = Signatures.Mismatches(standIn, Mod(("Sample.Derived", "Sample.Base", real.Where(m => !m.Contains(" Take(")).ToArray())));
            Check("a member the mod lacks altogether", problems.Count == 1 && problems[0].EndsWith(")") && !problems[0].Contains("it has"), string.Join(" | ", problems));
            Same("an empty constructor needs no counterpart", new string[0], Signatures.Mismatches(Only(all, "Sample.Old"), Mod(("Sample.Old", "System.Object", new string[0]))));
            Same("game types and types the mod lacks are not compared", new string[0], Signatures.Mismatches(standIn, Mod(("Sample.Game", "System.Object", new string[0]))));
        }

        static void Members(string temp)
        {
            Section("the names an adapter requires");
            var dir = Path.Combine(temp, "mod");
            Directory.CreateDirectory(Path.Combine(dir, "plugins"));
            File.Copy(Self, Path.Combine(dir, "plugins", "Mod.dll"));
            File.WriteAllText(Path.Combine(dir, "plugins", "Readme.dll"), "not an assembly");
            var requires = new List<string>
            {
                "Sample.Derived::M", "Sample.Derived::BaseField", "Sample.Derived::P", "Sample.Derived::E", "Sample.Derived::.ctor",
                "Sample.Derived+Inner::.ctor", "Sample.Manager::Instance", "Sample.Listy::Add", "Sample.Derived::Nope", "NoSeparator", "Sample.Missing::X",
            };
            Same("found on the type, its base types (generic ones too) and nested types; missing ones are listed, also those of a base outside the mod", new[]
            {
                "Sample.Listy::Add", "Sample.Derived::Nope", "NoSeparator (not Type::Member)", "Sample.Missing::X",
            }, Program.MemberCheck(requires, dir));
        }

        static void Hashes(string temp)
        {
            Section("the sources of an adapter");
            var root = Path.Combine(temp, "hash");
            var adapter = Path.Combine(root, "games", "g", "adapter");
            Directory.CreateDirectory(Path.Combine(adapter, "bin"));
            Directory.CreateDirectory(Path.Combine(adapter, "obj"));
            Directory.CreateDirectory(Path.Combine(root, "kit"));
            Directory.CreateDirectory(Path.Combine(root, "lib"));
            File.WriteAllText(Path.Combine(adapter, "Adapter.cs"), "class A {}\n");
            File.WriteAllText(Path.Combine(adapter, "adapter.json"), "{ \"name\": \"A\", \"version\": \"1.0.0\" }\n");
            File.WriteAllText(Path.Combine(adapter, "bin", "A.dll"), "built");
            File.WriteAllText(Path.Combine(root, "kit", "Kit.cs"), "class K {}\n");
            File.WriteAllBytes(Path.Combine(root, "kit", "icon.png"), new byte[] { 1, 2, 3 });
            File.WriteAllText(Path.Combine(root, "lib", "KastrelConnect.cs"), "class L {}\n");
            File.WriteAllText(Path.Combine(root, "games", "Directory.Build.props"), "<Project />\n");
            string Hash() { return Program.SourceHash(root, adapter); }

            var first = Hash();
            Check("a hash of 64 hex digits", first.Length == 64 && first.All(Uri.IsHexDigit));
            File.WriteAllText(Path.Combine(adapter, "Adapter.cs"), "class A {}\r\n");
            Same("line endings do not count", first, Hash());
            File.WriteAllText(Path.Combine(adapter, "adapter.json"), "{ \"name\": \"A\", \"version\": \"1.0.7\" }\n");
            Same("nor the version", first, Hash());
            File.WriteAllText(Path.Combine(adapter, "bin", "A.dll"), "built again");
            File.WriteAllText(Path.Combine(adapter, "obj", "x.cs"), "class X {}");
            Same("nor what a build left", first, Hash());
            foreach (var (file, change) in new[]
            {
                (Path.Combine(adapter, "Adapter.cs"), "class B {}\n"),
                (Path.Combine(root, "kit", "Kit.cs"), "class K2 {}\n"),
                (Path.Combine(root, "lib", "KastrelConnect.cs"), "class L2 {}\n"),
                (Path.Combine(root, "games", "Directory.Build.props"), "<Project></Project>\n"),
            })
            {
                var before = Hash();
                File.WriteAllText(file, change);
                Check(Path.GetFileName(file) + " counts", before != Hash());
            }
            var was = Hash();
            File.WriteAllBytes(Path.Combine(root, "kit", "icon.png"), new byte[] { 1, 2, 4 });
            Check("other files count byte for byte", was != Hash());
        }

        static void Scaffold(string temp)
        {
            Section("a new game");
            var root = Path.Combine(temp, "new");
            Directory.CreateDirectory(Path.Combine(root, "games"));
            Directory.CreateDirectory(Path.Combine(root, "lib"));
            Environment.CurrentDirectory = root;
            var text = Output(() => Run("new", "my-game", "Some_Author-Some_Mod"), out var code);
            Same("new makes it", 0, code);
            var game = Path.Combine(root, "games", "my-game");
            var a = Json(Path.Combine(game, "adapter", "adapter.json"));
            Same("an adapter named after the mod", "Some_Mod_Autoconnect", (string)a["name"]);
            Same("version 1.0.0", "1.0.0", (string)a["version"]);
            Same("the game's mod", "Some_Author-Some_Mod", (string)Json(Path.Combine(game, "manifest.json"))["mod"]);
            Check("with its sources", File.Exists(Path.Combine(game, "adapter", "Adapter.cs")) && File.ReadAllText(Path.Combine(game, "adapter", "Adapter.cs")).Contains("namespace Kastrel.Connect.Some_Mod"));
            Check("and tests that fail until they test something", File.ReadAllText(Path.Combine(root, "tests", "my-game", "Tests.cs")).Contains("static class MyGame") && File.Exists(Path.Combine(root, "tests", "my-game", "Mod.cs")));
            Check("and says so", text.Contains("created games/my-game"));

            Run("new", "7-days", "Author-7Days");
            Check("names that start with a digit are made valid", File.ReadAllText(Path.Combine(root, "tests", "7-days", "Tests.cs")).Contains("static class _7Days")
                && File.ReadAllText(Path.Combine(root, "games", "7-days", "adapter", "Adapter.cs")).Contains("namespace Kastrel.Connect._7Days"));

            foreach (var (args, message) in new[]
            {
                (new[] { "new", "My Game", "A-B" }, "community must look like lethal-company"),
                (new[] { "new", "other", "nodash" }, "mod must be Namespace-Name"),
                (new[] { "new", "my-game", "A-B" }, "exists already"),
                (new[] { "new", "only-one" }, "usage: new"),
                (new[] { "describe" }, "usage: describe"),
                (new[] { "launch" }, "unknown command launch"),
            })
            {
                text = Output(() => Run(args), out code);
                Check(string.Join(" ", args) + ": " + message, code == 2 && text.Contains(message), text);
            }
        }
    }
}
