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

            // a mod in two packages: the names are looked for in both
            var second = Path.Combine(temp, "mod-second");
            Directory.CreateDirectory(second);
            File.Copy(typeof(Program).Assembly.Location, Path.Combine(second, "Builder.dll"));
            var both = new List<string> { "Sample.Derived::M", "Kastrel.Connect.Build.Signatures::Read" };
            Same("one package of two lacks what the other has", new[] { "Kastrel.Connect.Build.Signatures::Read" }, Program.MemberCheck(both, dir));
            Same("both together have it all", new string[0], Program.MemberCheck(both, dir, second));
        }

        /// <summary>An adapter of a kit in kits/: what counts for its hash, and how its kit is found.</summary>
        static void KitHashes(string temp)
        {
            Section("the sources of an adapter of another kit");
            var root = Path.Combine(temp, "kit-hash");
            var plain = Path.Combine(root, "games", "p", "adapter");
            var adapter = Path.Combine(root, "games", "k", "adapter");
            var kit = Path.Combine(root, "kits", "other");
            var shared = Path.Combine(root, "kits", "shared");
            foreach (var d in new[] { plain, adapter, Path.Combine(root, "kit"), Path.Combine(root, "lib"), Path.Combine(kit, "skeleton"), Path.Combine(shared, "obj") }) Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(plain, "Adapter.csproj"), "<Project />\n");
            File.WriteAllText(Path.Combine(adapter, "Adapter.cs"), "class A {}\n");
            File.WriteAllText(Path.Combine(adapter, "adapter.json"), "{ \"name\": \"K\", \"version\": \"1.0.0\" }\n");
            File.WriteAllText(Path.Combine(adapter, "other.csproj"), "<Project />\n");
            File.WriteAllText(Path.Combine(root, "kit", "Kit.cs"), "class K {}\n");
            File.WriteAllText(Path.Combine(root, "lib", "KastrelConnect.cs"), "class L {}\n");
            File.WriteAllText(Path.Combine(root, "games", "Directory.Build.props"), "<Project />\n");
            File.WriteAllText(Path.Combine(shared, "Ref.cs"), "class R {}\n");
            File.WriteAllText(Path.Combine(shared, "obj", "x.cs"), "class X {}\n");
            string Hash() { return Program.SourceHash(root, adapter); }
            bool Counts(string file)
            {
                var before = Hash();
                File.AppendAllText(file, "// changed\n");
                return before != Hash();
            }

            Check("Adapter.csproj, or none yet, is the BepInEx 5 kit", Program.KitOf(root, plain) == null && Program.KitOf(root, Path.Combine(root, "games", "none")) == null);
            var e = Thrown(() => Hash());
            Check("any other project file names its kit, which has to be there", e != null && e.Message == "no kit other (kits/other/Adapter.props) for other.csproj", e?.Message);
            File.WriteAllText(Path.Combine(kit, "Adapter.props"), "<Project />\n");
            File.WriteAllText(Path.Combine(kit, "Kit.cs"), "class K {}\n");
            File.WriteAllText(Path.Combine(kit, "skeleton", "Adapter.cs"), "class S {}\n");
            Same("then that is its kit", "other", Program.KitOf(root, adapter));
            Check("its own sources, the library and the kit's files count",
                Counts(Path.Combine(adapter, "Adapter.cs")) && Counts(Path.Combine(root, "lib", "KastrelConnect.cs")) && Counts(Path.Combine(kit, "Kit.cs")) && Counts(Path.Combine(kit, "Adapter.props")));
            Check("the BepInEx 5 kit, its build file and the kit's skeleton for new adapters do not",
                !Counts(Path.Combine(root, "kit", "Kit.cs")) && !Counts(Path.Combine(root, "games", "Directory.Build.props")) && !Counts(Path.Combine(kit, "skeleton", "Adapter.cs")) && !Counts(Path.Combine(shared, "Ref.cs")));
            var alone = Hash();
            File.WriteAllText(Path.Combine(kit, "kit.json"), "{ \"sources\": [\"kits/shared\", \"games/Directory.Build.props\", \"kits/other\"] }\n");
            Check("what kit.json names as sources counts too, folders and single files", alone != Hash() && Counts(Path.Combine(shared, "Ref.cs")) && Counts(Path.Combine(root, "games", "Directory.Build.props")));
            Check("but not what a build left there", !Counts(Path.Combine(shared, "obj", "x.cs")));
            File.WriteAllText(Path.Combine(kit, "kit.json"), "{ \"sources\": [\"kits/nowhere\"] }\n");
            e = Thrown(() => Hash());
            Check("a source that is not there is an error", e != null && e.Message == "kits/other/kit.json: no kits/nowhere", e?.Message);
            File.WriteAllText(Path.Combine(adapter, "second.csproj"), "<Project />\n");
            e = Thrown(() => Hash());
            Check("two project files are one too many", e != null && e.Message.Contains("an adapter has one project file"), e?.Message);
        }

        static void Programs(string temp)
        {
            Section("the test programs");
            var root = Path.Combine(temp, "programs");
            foreach (var d in new[] { "tests", "tests-il2cpp", "tests-notes", "other" }) Directory.CreateDirectory(Path.Combine(root, d));
            File.WriteAllText(Path.Combine(root, "tests", "Tests.csproj"), "<Project />\n");
            File.WriteAllText(Path.Combine(root, "tests-il2cpp", "TestsIl2Cpp.csproj"), "<Project />\n");
            File.WriteAllText(Path.Combine(root, "other", "Other.csproj"), "<Project />\n");
            Same("every folder named tests... with a project file, and the DLL it builds", new[] { "tests/Tests.dll", "tests-il2cpp/TestsIl2Cpp.dll" },
                Program.TestPrograms(root).Select(p => p.Name + "/" + p.Dll));
            File.WriteAllText(Path.Combine(root, "tests", "More.csproj"), "<Project />\n");
            var e = Thrown(() => Program.TestPrograms(root));
            Check("one project file each", e != null && e.Message == "tests holds more than one project file", e?.Message);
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
                (new[] { "new", "kit-game", "A-B", "--kit", "melon" }, "no kit melon; there is none in kits/"),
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

        static void KitScaffold(string temp)
        {
            Section("a new game of another kit");
            var root = Path.Combine(temp, "new");
            foreach (var kit in new[] { "melon", "plain" })
            {
                var skeleton = Path.Combine(root, "kits", kit, "skeleton");
                Directory.CreateDirectory(Path.Combine(skeleton, "tests"));
                File.WriteAllText(Path.Combine(skeleton, "Adapter.cs"), "// {{mod}} as {{name}}\r\nnamespace {{namespace}} {}\r\n");
                File.WriteAllText(Path.Combine(skeleton, "tests", "Tests.cs"), "static class {{suite}} { /* {{community}} */ }\n");
                File.WriteAllText(Path.Combine(skeleton, "tests", "notes.txt"), "not a source");
            }
            Directory.CreateDirectory(Path.Combine(root, "kits", "shared"));
            File.WriteAllText(Path.Combine(root, "kits", "melon", "kit.json"), "{ \"tests\": \"tests-melon\" }");
            Environment.CurrentDirectory = root;

            var text = Output(() => Run("new", "kit-game", "Some_Author-Some_Mod", "--kit", "nope"), out var code);
            Check("a kit that is not there, with those that are", code == 2 && text.Contains("no kit nope; there are melon, plain"), text);
            text = Output(() => Run("new", "kit-game", "Some_Author-Some_Mod", "--kit", "melon"), out code);
            Same("new --kit makes it", 0, code);
            var adapter = Path.Combine(root, "games", "kit-game", "adapter");
            Same("the project file is named after the kit, beside the build file that takes the kit's", new[] { "Adapter.cs", "Directory.Build.props", "adapter.json", "melon.csproj" },
                Directory.GetFiles(adapter).Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal));
            Check("which it finds by the project's name", File.ReadAllText(Path.Combine(adapter, "Directory.Build.props")).Contains("..\\..\\..\\kits\\$(MSBuildProjectName)\\Adapter.props"));
            Same("the kit's skeleton, filled in", "// Some_Author-Some_Mod as Some_Mod_Autoconnect\nnamespace Kastrel.Connect.Some_Mod {}\n", File.ReadAllText(Path.Combine(adapter, "Adapter.cs")));
            Same("the same manifest and adapter.json as any game", "Some_Mod_Autoconnect|True",
                (string)Json(Path.Combine(adapter, "adapter.json"))["name"] + "|" + (bool)Json(Path.Combine(root, "games", "kit-game", "manifest.json"))["untested"]);
            var tests = Path.Combine(root, "tests-melon", "kit-game");
            Check("its tests go to the kit's test program", Directory.GetFiles(tests).Length == 1 && File.ReadAllText(Path.Combine(tests, "Tests.cs")) == "static class KitGame { /* kit-game */ }\n"
                && text.Contains("the kit melon and tests-melon/kit-game"), text);
            File.WriteAllText(Path.Combine(root, "kits", "plain", "skeleton", "adapter.json"), "{ \"name\": \"{{name}}\", \"dependencies\": [\"TODO\"] }\r\n");
            Run("new", "plain-game", "A-B", "--kit", "plain");
            Check("or to tests/ when the kit names none", File.Exists(Path.Combine(root, "tests", "plain-game", "Tests.cs")));
            Same("a kit whose adapters list more brings its own adapter.json", "{ \"name\": \"B_Autoconnect\", \"dependencies\": [\"TODO\"] }\n",
                File.ReadAllText(Path.Combine(root, "games", "plain-game", "adapter", "adapter.json")));

            // kits that differ in what they are built for share a skeleton
            foreach (var (kit, json) in new[] { ("melon-old", "{ \"skeleton\": \"kits/melon\", \"tests\": \"tests-melon\" }"), ("bepinex-old", "{ \"skeleton\": \"kit\" }"), ("lost", "{ \"skeleton\": \"kits/nowhere\" }") })
            {
                Directory.CreateDirectory(Path.Combine(root, "kits", kit));
                File.WriteAllText(Path.Combine(root, "kits", kit, "kit.json"), json);
            }
            text = Output(() => Run("new", "old-game", "A-B", "--kit", "lost"), out code);
            Check("a kit whose shared skeleton is not there is none", code == 2 && text.Contains("no kit lost; there are bepinex-old, melon, melon-old, plain"), text);
            Run("new", "old-game", "A-B", "--kit", "melon-old");
            adapter = Path.Combine(root, "games", "old-game", "adapter");
            Check("the skeleton of the kit it names, under its own name and in its own test program",
                File.ReadAllText(Path.Combine(adapter, "Adapter.cs")) == "// A-B as B_Autoconnect\nnamespace Kastrel.Connect.B {}\n" && File.Exists(Path.Combine(adapter, "melon-old.csproj"))
                && File.Exists(Path.Combine(root, "tests-melon", "old-game", "Tests.cs")));
            text = Output(() => Run("new", "older-game", "A-B", "--kit", "bepinex-old"), out code);
            adapter = Path.Combine(root, "games", "older-game", "adapter");
            Same("the BepInEx 5 skeleton for a kit that names its folder, with the kit's project and build file", new[] { "Adapter.cs", "Directory.Build.props", "adapter.json", "bepinex-old.csproj" },
                Directory.GetFiles(adapter).Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal));
            Check("which is the one of a game without a kit", File.ReadAllText(Path.Combine(adapter, "Adapter.cs")) == File.ReadAllText(Path.Combine(root, "games", "my-game", "adapter", "Adapter.cs")).Replace("Some_Author-Some_Mod", "A-B").Replace("Kastrel.Connect.Some_Mod", "Kastrel.Connect.B")
                && File.ReadAllText(Path.Combine(root, "tests", "older-game", "Tests.cs")).Contains("static class OlderGame")
                && text.Contains("an adapter skeleton of the kit bepinex-old and tests/older-game"), text);
        }
    }
}
