using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Kastrel.Connect.Build.Tests
{
    static partial class Checks
    {
        const string BaseUrl = "https://example.invalid/packages";

        static void Downloads(string temp, Thunderstore store)
        {
            Section("mods from Thunderstore");
            var root = Path.Combine(temp, "describe");
            Directory.CreateDirectory(Path.Combine(root, "games", "lethal-company"));
            Directory.CreateDirectory(Path.Combine(root, "games", "no-mod"));
            Directory.CreateDirectory(Path.Combine(root, "lib"));
            File.WriteAllText(Path.Combine(root, "games", "lethal-company", "manifest.json"), "{ \"mod\": \"Test-Mod\" }");
            File.WriteAllText(Path.Combine(root, "games", "no-mod", "manifest.json"), "{ }");
            Directory.CreateDirectory(Path.Combine(root, "games", "two-packages"));
            File.WriteAllText(Path.Combine(root, "games", "two-packages", "manifest.json"), "{ \"mod\": \"Test-Mod\", \"checkAlso\": [\"Test-Core\"] }");
            store.Packages["Test-Core"] = ("0.5.0", () => Thunderstore.Zip(typeof(Program).Assembly.Location));
            store.Packages["Test-Mod"] = ("1.2.3", () => Thunderstore.Zip(Self));

            using var http = new HttpClient();
            var refs = Path.Combine(root, "refs", "lethal-company");
            var (version, dir) = Program.FetchMod(http, "Test-Mod", refs).GetAwaiter().GetResult();
            Check("the newest version is downloaded and unpacked", version == "1.2.3" && File.Exists(Path.Combine(dir, "plugins", "BuilderTests.dll")) && store.Downloads == 1);
            Program.FetchMod(http, "Test-Mod", refs).GetAwaiter().GetResult();
            Same("only once", 1, store.Downloads);
            store.Packages["Test-Mod"] = ("1.2.4", () => Thunderstore.Zip(Self));
            (version, dir) = Program.FetchMod(http, "Test-Mod", refs).GetAwaiter().GetResult();
            Check("a newer one replaces it", version == "1.2.4" && store.Downloads == 2 && Directory.GetDirectories(refs).Length == 1);
            Check("a package Thunderstore does not have is an error", Thrown(() => Program.FetchMod(http, "No-Such", refs).GetAwaiter().GetResult()) is HttpRequestException);

            Environment.CurrentDirectory = root;
            var text = Output(() => Run("describe", "lethal-company"), out var code);
            Check("describe lists the mod's types", code == 0 && text.Contains("Test-Mod 1.2.4") && text.Split('\n').Any(l => l.TrimEnd() == "Sample.Derived"), text);
            text = Output(() => Run("describe", "lethal-company", "Sample.Derived", "--thunderstore", store.Url), out code);
            Check("and a type as the stand-in check sees it", code == 0 && text.Contains("Sample.Derived : Sample.Base") && text.Contains("  method System.Void M()"), text);
            text = Output(() => Run("describe", "lethal-company", "Sample.Old"), out code);
            Check("a type without members", code == 0 && text.Contains("Sample.Old : System.Object"), text);
            text = Output(() => Run("describe", "two-packages", "Sample.Old", "Kastrel.Connect.Build.Signatures"), out code);
            Check("a mod in two packages: the types of both", code == 0 && text.Contains("Test-Mod 1.2.4") && text.Contains("and Test-Core 0.5.0") && text.Contains("Kastrel.Connect.Build.Signatures : System.Object")
                && Directory.Exists(Path.Combine(root, "refs", "two-packages+Test-Core", "Test-Core-0.5.0")) && Directory.Exists(Path.Combine(root, "refs", "two-packages", "Test-Mod-1.2.4")), text);
            foreach (var (args, message) in new[]
            {
                (new[] { "describe", "lethal-company", "No.Type" }, "No.Type is not in Test-Mod 1.2.4"),
                (new[] { "describe", "missing" }, "no games/missing/manifest.json"),
                (new[] { "describe", "no-mod" }, "manifest.json: mod missing"),
            })
            {
                text = Output(() => Run(args), out code);
                Check(string.Join(" ", args) + ": " + message, code == 2 && text.Contains(message), text);
            }
        }

        /// <summary>
        /// A stand-in package of a game's mod: the test programs, whose stand-ins match by definition,
        /// and what its adapters' entries describe and nothing more: the GDScript of "requires" in a
        /// .pck, and each mod of "dependencies" where the kit's loader finds mods (kit.json "dependencies").
        /// </summary>
        static IEnumerable<(string, byte[])> Package(string root, string game, string[] tests)
        {
            foreach (var t in tests) yield return ("plugins/" + Path.GetFileName(t), File.ReadAllBytes(t));
            foreach (var c in Json(Path.Combine(game, "manifest.json"))["companions"]?.AsArray() ?? new JsonArray())
            {
                if ((string)c["source"] != "kastrel") continue;
                var dir = Path.Combine(game, (string)c["path"]);
                var adapter = Json(Path.Combine(dir, "adapter.json"));
                var scripts = Godot.Scripts(adapter["requires"]?.AsArray().Select(r => (string)r).Where(r => r.StartsWith("res://")) ?? Enumerable.Empty<string>());
                if (scripts.Count > 0) yield return ((string)c["path"] + ".pck", Godot.Pack(scripts));
                var kit = Program.KitOf(root, dir);
                if (kit == null || Program.KitInfo(root, kit)["dependencies"] is not JsonObject d) continue;
                foreach (var name in adapter["dependencies"]?.AsArray().Select(x => (string)x) ?? Enumerable.Empty<string>())
                    yield return (((string)d["in"]).Replace("*", name), System.Text.Encoding.UTF8.GetBytes(new JsonObject { [(string)d["key"]] = name }.ToJsonString()));
            }
        }

        static string Sha(string file)
        {
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
        }

        /// <summary>The published packages of an index, by name, the way the build reads them.</summary>
        static Dictionary<string, JsonObject> Published(string index)
        {
            var published = new Dictionary<string, JsonObject>();
            foreach (var game in Json(index)["games"].AsObject())
                foreach (var c in game.Value["companions"].AsArray())
                    if ((string)c["source"] == "kastrel") published[(string)c["name"]] = c.AsObject();
            return published;
        }

        static void Builds(string temp, Thunderstore store)
        {
            Section("builds that stop early");
            var noLib = Path.Combine(temp, "no-lib");
            Directory.CreateDirectory(Path.Combine(noLib, "games"));
            Directory.CreateDirectory(Path.Combine(noLib, "lib"));
            Copy(Path.Combine(Repo, ".config"), Path.Combine(noLib, ".config"));
            var text = Output(() => Program.Build(noLib, null, BaseUrl).GetAwaiter().GetResult(), out var code);
            Check("without library checks nothing is built", code == 1 && text.Contains("FAILED library"), text);

            var noTests = Path.Combine(temp, "no-tests");
            Directory.CreateDirectory(Path.Combine(noTests, "games"));
            Copy(Path.Combine(Repo, "lib"), Path.Combine(noTests, "lib"));
            Copy(Path.Combine(Repo, ".config"), Path.Combine(noTests, ".config"));
            text = Output(() => Program.Build(noTests, null, BaseUrl).GetAwaiter().GetResult(), out code);
            Check("nor without adapter tests", code == 1 && text.Contains("FAILED adapter tests"), text);

            Section("a whole build of this repository");
            var root = CopyRepo(Path.Combine(temp, "full"));
            // every test program's DLL, once the build made them
            string[] tests() { return Program.TestPrograms(root).Select(p => Path.Combine(root, "build", p.Name, p.Dll)).ToArray(); }
            var mods = new Dictionary<string, string>();
            var also = new List<string>();
            foreach (var game in Directory.GetDirectories(Path.Combine(root, "games")))
            {
                var manifest = Json(Path.Combine(game, "manifest.json"));
                var mod = (string)manifest["mod"];
                mods[Path.GetFileName(game)] = mod;
                // the stand-ins themselves stand in for the mods: they match by definition
                store.Packages[mod] = ("9.9." + mods.Count, () => Thunderstore.Zip(Package(root, game, tests())));
                // a mod spread over more packages: the same for each of them
                foreach (var more in manifest["checkAlso"]?.AsArray().Select(x => (string)x) ?? Enumerable.Empty<string>())
                {
                    also.Add(more);
                    store.Packages[more] = ("9.8." + mods.Count, () => Thunderstore.Zip(Package(root, game, tests())));
                }
            }
            // the loaders' assemblies the kits are built against: the real ones, as no stand-in has the sha256 kit.json pins
            using (var http = new HttpClient())
            {
                Program.Thunderstore = RealThunderstore;
                try { foreach (var kit in Program.Kits(root)) Program.FetchReference(http, root, kit).GetAwaiter().GetResult(); }
                finally { Program.Thunderstore = store.Url; }
            }
            Environment.CurrentDirectory = root;
            text = Output(() => Run("build", "--base-url", BaseUrl + "/"), out code);
            Same("it passes", 0, code);
            var dist = Path.Combine(root, "dist");
            var index = Json(Path.Combine(dist, "index.json"));
            Same("index format 1", 1, (int)index["format"]);
            Same("with every game", mods.Keys.OrderBy(k => k, StringComparer.Ordinal), index["games"].AsObject().Select(g => g.Key));
            foreach (var (community, mod) in mods)
            {
                var manifest = Json(Path.Combine(root, "games", community, "manifest.json"));
                var adapter = Json(Path.Combine(root, "games", community, "adapter", "adapter.json"));
                var entry = index["games"][community];
                Check(community + ": the game as its manifest says", (string)entry["archipelagoGame"] == (string)manifest["archipelagoGame"] && (string)entry["mod"] == mod
                    && (bool)entry["hostOnly"] == ((bool?)manifest["hostOnly"] ?? false) && (bool?)entry["untested"] == (bool?)manifest["untested"] && (string)entry["modVersion"] == store.Packages[mod].Version);
                // beside it there may be packages from Thunderstore, such as a loader the mod does not name
                var c = entry["companions"].AsArray().Single(x => (string)x["source"] == "kastrel");
                Same(community + ": every companion of the manifest", manifest["companions"].AsArray().Select(x => (string)x["source"] + " " + (string)x["package"]),
                    entry["companions"].AsArray().Select(x => (string)x["source"] + " " + (string)x["package"]));
                var name = "Kastrel-" + (string)adapter["name"];
                var file = name + "-" + (string)adapter["version"] + ".zip";
                Check(community + ": its adapter, packed", (string)c["source"] == "kastrel" && (string)c["name"] == name && (string)c["version"] == (string)adapter["version"]
                    && (string)c["url"] == BaseUrl + "/" + file && (string)c["sha256"] == Sha(Path.Combine(dist, file)) && ((string)c["sourceHash"]).Length == 64, c.ToJsonString());
                using var zip = ZipFile.OpenRead(Path.Combine(dist, file));
                // where the kit's loader looks for the DLL, with the files it needs beside it (kit.json "zip")
                var kit = Program.KitOf(root, Path.Combine(root, "games", community, "adapter"));
                var layout = kit == null ? null : Program.KitInfo(root, kit)["zip"];
                var folder = layout == null ? "" : Program.Fill((string)layout["folder"], adapter, (string)adapter["version"]) + "/";
                var templates = layout?["templates"]?.AsArray().Select(t => folder + (string)t) ?? Enumerable.Empty<string>();
                Same(community + ": what the package holds", new[] { "manifest.json", "README.md", "icon.png", folder + "Kastrel." + (string)adapter["name"] + ".dll" }.Concat(templates),
                    zip.Entries.Select(e => e.FullName));
                foreach (var t in templates)
                {
                    using var template = new StreamReader(zip.GetEntry(t).Open());
                    var expected = Program.Fill(JsonNode.Parse(File.ReadAllText(Path.Combine(root, "kits", kit, Path.GetFileName(t)))), adapter, (string)adapter["version"]);
                    var got = template.ReadToEnd();
                    Check(community + ": " + t + ", filled from adapter.json", !got.Contains("{{") && expected.ToJsonString() == JsonNode.Parse(got).ToJsonString(), got);
                }
                using var reader = new StreamReader(zip.GetEntry("manifest.json").Open());
                var ts = JsonNode.Parse(reader.ReadToEnd());
                Check(community + ": a Thunderstore manifest", (string)ts["name"] == (string)adapter["name"] && (string)ts["version_number"] == (string)adapter["version"]
                    && ((string)ts["website_url"]).StartsWith("https://github.com/") && ts["dependencies"].AsArray().Count == 0);
            }
            var publishedFile = Path.Combine(temp, "published.json");
            File.Copy(Path.Combine(dist, "index.json"), publishedFile);
            Adapters(root, store, Published(publishedFile));
            Games(root, temp, store, Published(publishedFile));

            Section("a build when one mod cannot be fetched and another changed");
            var repoMod = mods["repo"];
            var before = new Dictionary<string, (string, Func<byte[]>)>(store.Packages);
            store.Packages.Remove(repoMod);
            // a new version that is no longer like the stand-ins (it has a RepoAP.Plugin of its own and nothing of APLC);
            // the other games' mods too, or their packages (the stand-ins, every game's) would still hold APLC's types
            foreach (var mod in mods.Values.Concat(also).Where(m => m != repoMod)) store.Packages[mod] = ("10.0.0", () => Thunderstore.Zip(Self));
            text = Output(() => Run("build", "--published", publishedFile, "--bump", "--base-url", BaseUrl), out code);
            Same("fails", 1, code);
            index = Json(Path.Combine(dist, "index.json"));
            Same("what is published stays in the index", Json(publishedFile)["games"].ToJsonString(), index["games"].ToJsonString());
            Check("and says so", text.Contains("keeping the published entry") && text.Contains("FAILED repo: ") && text.Contains("FAILED lethal-company: "), text);
            Check("stand-ins no mod has checked nothing, which fails too", text.Contains("FAILED tests: the stand-in APLC.APLCNetworking matches no type of any mod"));
            foreach (var (mod, package) in before) store.Packages[mod] = package;
        }

        /// <summary>One adapter at a time, in the copy of this repository that was built whole just before.</summary>
        static void Adapters(string root, Thunderstore store, Dictionary<string, JsonObject> published)
        {
            Section("an adapter against what is published");
            var standIns = Signatures.Read(Program.TestPrograms(root).Select(p => Path.Combine(root, "build", p.Name, p.Dll)));
            var modDir = Directory.GetDirectories(Path.Combine(root, "refs", "repo")).Single();
            var adapter = Path.Combine(root, "games", "repo", "adapter");
            var dist = Path.Combine(root, "dist-checks");
            Directory.CreateDirectory(dist);
            JsonObject Build(string dir = null) { return Program.BuildAdapter(root, dir ?? adapter, "repo", new[] { modDir }, "9.9.9", published, BaseUrl, dist, standIns).Entry; }
            Exception Fails(string dir = null) { return Thrown(() => Build(dir)); }
            var json = Path.Combine(adapter, "adapter.json");
            var source = Path.Combine(adapter, "Adapter.cs");
            var (jsonText, sourceText) = (File.ReadAllText(json), File.ReadAllText(source));
            var name = "Kastrel-" + (string)Json(json)["name"];
            var was = published[name];

            var entry = Build();
            Check("unchanged: the published version", (string)entry["version"] == (string)was["version"] && (string)entry["url"] == (string)was["url"] && (string)entry["modVersion"] == "9.9.9");
            Same("and nothing packed", 0, Directory.GetFiles(dist).Length);

            File.WriteAllText(json, jsonText.Replace("\"version\": \"" + was["version"] + "\"", "\"version\": \"0.0.1\""));
            Same("adapter.json behind the published version with the same sources: the published one", (string)was["version"], (string)Build()["version"]);

            File.WriteAllText(json, jsonText);
            File.AppendAllText(source, "// changed\n");
            var next = Program.NextPatch((string)was["version"]);
            var e = Fails();
            Check("changed sources need a new version", e != null && e.Message.Contains("raise version in adapter.json to " + next), e?.Message);
            Program.Bump = true;
            try
            {
                entry = Build();
                Check("with --bump the build raises it", (string)entry["version"] == next && File.ReadAllText(json).Contains("\"" + next + "\"") && File.Exists(Path.Combine(dist, name + "-" + next + ".zip")));
            }
            finally
            {
                Program.Bump = false;
                File.WriteAllText(json, jsonText);
                File.WriteAllText(source, sourceText);
            }

            var bad = Path.Combine(root, "games", "repo", "bad");
            Directory.CreateDirectory(bad);
            foreach (var (content, message) in new[]
            {
                ("{ \"version\": \"1.0.0\" }", "name missing"),
                ("{ \"name\": \"A\" }", "version missing"),
                ("{ \"name\": \"A\", \"version\": \"1.0\" }", "version must be X.Y.Z"),
                ("{ \"name\": \"bad-name\", \"version\": \"1.0.0\" }", "name may only use letters, digits and _"),
                ("{ \"name\": \"A\", \"version\": \"1.0.0\", \"description\": \"" + new string('x', 251) + "\" }", "description longer than 250 characters"),
            })
            {
                File.WriteAllText(Path.Combine(bad, "adapter.json"), content);
                e = Fails(bad);
                Check("adapter.json: " + message, e != null && e.Message.Contains(message), e?.Message);
            }

            var other = Path.Combine(root, "games", "repo", "other");
            Copy(adapter, other);
            void Requires(string list)
            {
                File.WriteAllText(Path.Combine(other, "adapter.json"), "{ \"name\": \"Other_Test\", \"version\": \"1.0.0\", \"requires\": [" + list + "] }");
            }
            Requires("\"RepoAP.Plugin::nope\"");
            e = Fails(other);
            Check("a name the mod does not have", e != null && e.Message == "version 9.9.9 of the mod lacks RepoAP.Plugin::nope", e?.Message);
            Requires("\"Sample.Derived::M\"");
            var selfMod = Path.Combine(root, "self-mod");
            Directory.CreateDirectory(selfMod);
            File.Copy(Self, Path.Combine(selfMod, "Mod.dll"), true);
            e = Thrown(() => Program.BuildAdapter(root, other, "repo", new[] { selfMod }, "1.0.0", published, BaseUrl, dist, standIns));
            Check("a name no stand-in has: nothing tests it", e != null && e.Message == "no stand-in in tests/ for Sample.Derived::M", e?.Message);
            Requires("");
            entry = Build(other);
            Check("a new adapter is packed in its first version", (string)entry["version"] == "1.0.0" && (string)entry["name"] == "Kastrel-Other_Test" && File.Exists(Path.Combine(dist, "Kastrel-Other_Test-1.0.0.zip")));
            Directory.Delete(other, true);
            Directory.Delete(bad, true);
        }

        /// <summary>A game's manifest and its companions, against packages of the Thunderstore stand-in.</summary>
        static void Games(string root, string temp, Thunderstore store, Dictionary<string, JsonObject> published)
        {
            Section("a game's manifest");
            var standIns = Signatures.Read(Program.TestPrograms(root).Select(p => Path.Combine(root, "build", p.Name, p.Dll)));
            var dist = Path.Combine(root, "dist-games");
            Directory.CreateDirectory(dist);
            store.Packages["Plain-Mod"] = ("1.0.0", () => Thunderstore.Zip(typeof(Program).Assembly.Location));
            store.Packages["Wrong-Repo"] = ("1.0.0", () => Thunderstore.Zip(Self));
            var games = Path.Combine(temp, "games");
            JsonObject Game(string community, string manifest, List<string> problems = null)
            {
                var dir = Path.Combine(games, community);
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "manifest.json"), manifest);
                return Program.BuildGame(root, dir, community, new HttpClient(), published, BaseUrl, dist, problems ?? new List<string>(), standIns, new HashSet<string>())
                    .GetAwaiter().GetResult();
            }
            Exception Fails(string community, string manifest) { return Thrown(() => Game(community, manifest)); }

            foreach (var (community, manifest, message) in new[]
            {
                ("Not_A_Community", "{}", "folder name must be the Thunderstore community"),
                ("a", "{ \"mod\": \"Plain-Mod\" }", "manifest.json: archipelagoGame missing"),
                ("b", "{ \"archipelagoGame\": \"G\" }", "manifest.json: mod missing"),
                ("c", "{ \"archipelagoGame\": \"G\", \"mod\": \"nodash\" }", "manifest.json: mod must be Namespace-Name"),
                ("d", "{ \"archipelagoGame\": \"G\", \"mod\": \"Wrong-Repo\" }", "is no longer like the stand-ins in tests/"),
                ("e", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"companions\": [ { \"source\": \"thunderstore\" } ] }", "companion without package"),
                ("f", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"companions\": [ { \"source\": \"thunderstore\", \"package\": \"x\" } ] }", "companion package must be Namespace-Name"),
                ("g", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"companions\": [ { \"source\": \"kastrel\" } ] }", "companion without path"),
                ("h", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"companions\": [ { \"source\": \"elsewhere\" } ] }", "companion source must be kastrel or thunderstore"),
                ("k", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"checkAlso\": [ \"nodash\" ] }", "manifest.json: checkAlso must list packages as Namespace-Name"),
                // the second package of the mod is compared with the stand-ins like the first
                ("l", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"checkAlso\": [ \"Wrong-Repo\" ] }", "is no longer like the stand-ins in tests/"),
            })
            {
                var e = Fails(community, manifest);
                Check(message, e != null && e.Message.Contains(message), e?.Message);
            }
            Check("a mod in two packages that are both like the stand-ins", (string)Game("m", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"checkAlso\": [ \"Plain-Mod\" ] }")["modVersion"] == "1.0.0"
                && Directory.Exists(Path.Combine(root, "refs", "m+Plain-Mod")));
            Check("a mod Thunderstore does not have", Fails("i", "{ \"archipelagoGame\": \"G\", \"mod\": \"No-Such\" }") is HttpRequestException);

            // an adapter that cannot be built keeps its published version; one never published is left out
            var broken = Path.Combine(games, "j", "repo-adapter");
            Directory.CreateDirectory(broken);
            File.WriteAllText(Path.Combine(broken, "adapter.json"), "{ \"name\": \"REPO_Autoconnect\", \"version\": \"x\" }");
            var unknown = Path.Combine(games, "j", "unknown");
            Directory.CreateDirectory(unknown);
            File.WriteAllText(Path.Combine(unknown, "adapter.json"), "{ \"version\": \"1.0.0\" }");
            var problems = new List<string>();
            var game = Game("j", "{ \"archipelagoGame\": \"G\", \"mod\": \"Plain-Mod\", \"hostOnly\": true, \"companions\": [ "
                + "{ \"source\": \"thunderstore\", \"package\": \"Some-Library\" }, { \"source\": \"kastrel\", \"path\": \"repo-adapter\" }, { \"source\": \"kastrel\", \"path\": \"unknown\" } ] }", problems);
            Same("a library from Thunderstore, and the published adapter", new[]
            {
                "{\"source\":\"thunderstore\",\"package\":\"Some-Library\"}",
                published["Kastrel-REPO_Autoconnect"].ToJsonString(),
            }, game["companions"].AsArray().Select(c => c.ToJsonString()));
            Check("both problems are reported", problems.Count == 2 && problems[0].StartsWith("j/repo-adapter: ") && problems[1].StartsWith("j/unknown: "), string.Join(" | ", problems));
            Check("host only", (bool)game["hostOnly"] && (string)game["modVersion"] == "1.0.0" && (string)game["archipelagoGame"] == "G");
        }
    }
}
