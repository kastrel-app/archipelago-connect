// dotnet run --project tools/Builder -- build [--published <index.json>] [--base-url <url>]
//     Runs the library checks and the adapter tests (which have to run at least 95 % of each
//     adapter's lines), builds every adapter, checks it against the newest version of its
//     Archipelago mod and writes dist/ with the packages and index.json. Exit code 1 when anything
//     failed; the index then keeps the published package of what failed.
//
// dotnet run --project tools/Builder -- new <community> <Namespace-ModName> [--kit <kit>]
//     Starts a game entry with an adapter skeleton, for the BepInEx 5 kit or the named kit of kits/.
//
// dotnet run --project tools/Builder -- describe <community> [Namespace.Type ...]
//     Prints the types of the game's mod, or the members of the named ones.
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Kastrel.Connect.Build;

static class Program
{
    const string DefaultBaseUrl = "https://github.com/kastrel-app/archipelago-connect/releases/download/packages";
    const string Website = "https://github.com/kastrel-app/archipelago-connect";
    internal static readonly Regex PackageName = new("^[A-Za-z0-9_]+$");
    internal static readonly Regex Version = new(@"^\d+\.\d+\.\d+$");
    internal static readonly Regex ModId = new("^[A-Za-z0-9_]+-[A-Za-z0-9_]+$");
    internal static readonly Regex Community = new("^[a-z0-9-]+$");
    /// <summary>Lines of the library and of every adapter the tests have to run, in percent.</summary>
    const int Coverage = 95;

    /// <summary>Where mods are downloaded from (`--thunderstore <url>`; the Builder's own tests serve them locally).</summary>
    internal static string Thunderstore = "https://thunderstore.io";

    internal static async Task<int> Main(string[] args)
    {
        var command = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "build";
        Thunderstore = Option(args, "--thunderstore") ?? Thunderstore;
        // the words of the command, without the options and their values
        var words = args.Where((a, i) => !a.StartsWith("--") && (i == 0 || !args[i - 1].StartsWith("--") || args[i - 1] == "--bump")).ToList();
        try
        {
            var root = FindRoot();
            switch (command)
            {
                case "build":
                    Bump = args.Contains("--bump");
                    return await Build(root, Option(args, "--published"), Option(args, "--base-url") ?? DefaultBaseUrl);
                case "new":
                    if (words.Count != 3) throw new Problem("usage: new <community> <Namespace-ModName> [--kit <kit>]");
                    New(root, words[1], words[2], Option(args, "--kit"));
                    return 0;
                case "describe":
                    if (words.Count < 2) throw new Problem("usage: describe <community> [Namespace.Type ...]");
                    await Describe(root, words[1], words.Skip(2).ToList());
                    return 0;
                default:
                    throw new Problem("unknown command " + command);
            }
        }
        catch (Problem p)
        {
            Console.Error.WriteLine(p.Message);
            return 2;
        }
    }

    internal sealed class Problem(string message) : Exception(message);

    /// With --bump: an adapter whose sources changed since its published version gets the next
    /// patch version written into its adapter.json (the CI commits that back).
    internal static bool Bump;

    internal static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    internal static string FindRoot()
    {
        for (var d = new DirectoryInfo(Environment.CurrentDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "games")) && Directory.Exists(Path.Combine(d.FullName, "lib"))) return d.FullName;
        throw new Problem("run this inside the archipelago-connect repository");
    }

    // ------------------------------------------------------------------------------------- build

    internal static async Task<int> Build(string root, string? publishedFile, string baseUrl)
    {
        // what is out already, by package name: a published version is never built again
        var published = new Dictionary<string, JsonObject>();
        var publishedGames = new Dictionary<string, JsonObject>();
        if (publishedFile != null && File.Exists(publishedFile))
        {
            var old = JsonNode.Parse(File.ReadAllText(publishedFile))!;
            foreach (var game in old["games"]!.AsObject())
            {
                publishedGames[game.Key] = game.Value!.AsObject();
                foreach (var c in game.Value!["companions"]!.AsArray())
                    if ((string?)c!["source"] == "kastrel") published[(string)c["name"]!] = c.AsObject();
            }
        }

        var dist = Path.Combine(root, "dist");
        if (Directory.Exists(dist)) Directory.Delete(dist, true);
        Directory.CreateDirectory(dist);
        var problems = new List<string>();

        Section("Library");
        try
        {
            // its checks, counting the lines of KastrelConnect.cs they run (not those of the checks themselves)
            Run(root, "dotnet", "tool restore");
            Run(root, "dotnet", "build lib/tests -c Debug -o build/lib-tests");
            Run(root, "dotnet", "coverlet build/lib-tests/LibTests.dll --target dotnet --targetargs build/lib-tests/LibTests.dll --include [LibTests]* --include-test-assembly "
                + $"--exclude-by-file **/lib/tests/Program.cs --threshold {Coverage} --threshold-type line --output build/lib-coverage/");
            Run(root, "dotnet", "build lib/net35 -c Release");
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED library: " + e.Message);
            return 1;
        }

        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("kastrel-archipelago-connect-build/1");

        // the adapters' own code against stand-ins of the mods and the game; afterwards each game
        // compares the stand-ins of its mod with the newest version of that mod
        Section("Adapter tests");
        Signatures standIns;
        try
        {
            var programs = TestPrograms(root);
            if (programs.Count == 0) throw new Exception("no test program (tests/Tests.csproj)");
            foreach (var kit in Kits(root)) await FetchReference(http, root, kit);
            foreach (var (name, dll) in programs)
            {
                var tests = Path.Combine(root, "build", name);
                if (Directory.Exists(tests)) Directory.Delete(tests, true);
                // the assemblies of the kits tested here that are on no package feed
                var references = string.Concat(Kits(root).Where(k => ((string?)KitInfo(root, k)["tests"] ?? "tests") == name).Select(k => ReferenceArg(root, k)));
                // Debug, with line information for the coverage count: apart from the Release builds that get published
                Run(root, "dotnet", $"build {name} -c Debug -p:DebugType=portable -o \"{tests}\"" + references);
                // the tests, counting the lines of each adapter they run (with what it carries of its kit and lib/):
                // fails when a test fails or less than 95 % of any adapter's lines ran
                Run(root, "dotnet", $"coverlet build/{name}/{dll} --target dotnet --targetargs build/{name}/{dll} --include [Kastrel.*]* "
                    + $"--threshold {Coverage} --threshold-type line --threshold-stat minimum --output build/{(name == "tests" ? "" : name + "-")}coverage/");
            }
            standIns = Signatures.Read(programs.Select(p => Path.Combine(root, "build", p.Name, p.Dll)));
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED adapter tests: " + e.Message);
            return 1;
        }
        var modTypes = new HashSet<string>();

        var games = new JsonObject();
        foreach (var dir in Directory.GetDirectories(Path.Combine(root, "games")).OrderBy(d => d, StringComparer.Ordinal))
        {
            var community = Path.GetFileName(dir);
            Section(community);
            try
            {
                games[community] = await BuildGame(root, dir, community, http, published, baseUrl, dist, problems, standIns, modTypes);
            }
            catch (Exception e)
            {
                problems.Add(community + ": " + e.Message);
                Console.WriteLine("FAILED: " + e.Message);
                // e.g. Thunderstore unreachable: what is published stays as it is
                if (publishedGames.TryGetValue(community, out var keep))
                {
                    Console.WriteLine("keeping the published entry");
                    games[community] = keep.DeepClone();
                }
            }
        }

        // a stand-in that matches no mod is a typo or a game type without [FromGame]; either way it checks nothing
        foreach (var t in standIns.Types.Values.Where(t => Signatures.IsStandIn(t) && !t.FromGame && !modTypes.Contains(t.Name)).OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            var p = "tests: the stand-in " + t.Name + " matches no type of any mod; mark it [FromGame] if it is the game's";
            problems.Add(p);
            Console.WriteLine("FAILED " + p);
        }

        var index = new JsonObject { ["format"] = 1, ["games"] = games };
        var text = index.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).Replace("\r\n", "\n") + "\n";
        File.WriteAllText(Path.Combine(dist, "index.json"), text);

        Section("Result");
        foreach (var f in Directory.GetFiles(dist).OrderBy(f => f)) Console.WriteLine("dist/" + Path.GetFileName(f));
        foreach (var p in problems) Console.WriteLine("FAILED " + p);
        return problems.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// The test programs: every folder of the repository whose name starts with "tests" and that
    /// holds a project file, with the DLL that project builds (named after it). One per loader
    /// whose assemblies cannot share a program with the others.
    /// </summary>
    internal static List<(string Name, string Dll)> TestPrograms(string root)
    {
        var programs = new List<(string, string)>();
        foreach (var dir in Directory.GetDirectories(root, "tests*").OrderBy(d => d, StringComparer.Ordinal))
        {
            var projects = Directory.GetFiles(dir, "*.csproj");
            if (projects.Length == 0) continue;
            if (projects.Length > 1) throw new Exception(Path.GetFileName(dir) + " holds more than one project file");
            programs.Add((Path.GetFileName(dir), Path.GetFileNameWithoutExtension(projects[0]) + ".dll"));
        }
        return programs;
    }

    /// <summary>
    /// The mod of a game and the packages named in "checkAlso" (a mod whose code is spread over
    /// several packages), each downloaded into a folder of its own: the mod's version and all folders.
    /// </summary>
    internal static async Task<(string Version, List<string> Dirs)> FetchMods(HttpClient http, string root, string community, JsonObject manifest, string mod, string says)
    {
        var (modVersion, modDir) = await FetchMod(http, mod, Path.Combine(root, "refs", community));
        Console.WriteLine(says + mod + " " + modVersion);
        var dirs = new List<string> { modDir };
        foreach (var node in manifest["checkAlso"]?.AsArray() ?? new JsonArray())
        {
            var also = (string?)node ?? "";
            if (!ModId.IsMatch(also)) throw new Exception("manifest.json: checkAlso must list packages as Namespace-Name");
            var (version, dir) = await FetchMod(http, also, Path.Combine(root, "refs", community + "+" + also));
            Console.WriteLine("and " + also + " " + version);
            dirs.Add(dir);
        }
        return (modVersion, dirs);
    }

    static IEnumerable<string> Dlls(IEnumerable<string> dirs) => dirs.SelectMany(d => Directory.EnumerateFiles(d, "*.dll", SearchOption.AllDirectories));

    internal static async Task<JsonObject> BuildGame(string root, string dir, string community, HttpClient http,
        Dictionary<string, JsonObject> published, string baseUrl, string dist, List<string> problems,
        Signatures standIns, HashSet<string> modTypes)
    {
        if (!Community.IsMatch(community)) throw new Exception("folder name must be the Thunderstore community, e.g. lethal-company");
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "manifest.json")))!.AsObject();
        var apGame = (string?)manifest["archipelagoGame"] ?? throw new Exception("manifest.json: archipelagoGame missing");
        var mod = (string?)manifest["mod"] ?? throw new Exception("manifest.json: mod missing");
        if (!ModId.IsMatch(mod)) throw new Exception("manifest.json: mod must be Namespace-Name");
        var hostOnly = (bool?)manifest["hostOnly"] ?? false;
        var untested = (bool?)manifest["untested"] ?? false;

        var (modVersion, modDirs) = await FetchMods(http, root, community, manifest, mod, "checking against ");

        // the tests ran the adapters against stand-ins: they only count if the mod is still like them
        var modSigs = Signatures.Read(Dlls(modDirs));
        foreach (var t in standIns.Types.Keys) if (modSigs.Types.ContainsKey(t)) modTypes.Add(t);
        var mismatches = Signatures.Mismatches(standIns, modSigs);
        foreach (var m in mismatches) Console.WriteLine("  " + m);
        if (mismatches.Count > 0) throw new Exception("version " + modVersion + " of the mod is no longer like the stand-ins in tests/ (see above)");
        Console.WriteLine("stand-ins match " + mod + " " + modVersion);

        var companions = new JsonArray();
        foreach (var node in manifest["companions"]?.AsArray() ?? new JsonArray())
        {
            var c = node!.AsObject();
            switch ((string?)c["source"])
            {
                case "thunderstore":
                    var package = (string?)c["package"] ?? throw new Exception("companion without package");
                    if (!ModId.IsMatch(package)) throw new Exception("companion package must be Namespace-Name");
                    companions.Add(new JsonObject { ["source"] = "thunderstore", ["package"] = package });
                    break;
                case "kastrel":
                    var path = (string?)c["path"] ?? throw new Exception("companion without path");
                    var adapterDir = Path.GetFullPath(Path.Combine(dir, path));
                    string? name = null;
                    try
                    {
                        var (entry, packageName) = BuildAdapter(root, adapterDir, community, modDirs, modVersion, published, baseUrl, dist, standIns);
                        name = packageName;
                        companions.Add(entry);
                    }
                    catch (Exception e)
                    {
                        problems.Add(community + "/" + path + ": " + e.Message);
                        Console.WriteLine("FAILED: " + e.Message);
                        name ??= TryName(adapterDir);
                        if (name != null && published.TryGetValue(name, out var keep))
                        {
                            Console.WriteLine("keeping the published " + name + " " + keep["version"]);
                            companions.Add(keep.DeepClone());
                        }
                    }
                    break;
                default:
                    throw new Exception("companion source must be kastrel or thunderstore");
            }
        }
        var game = new JsonObject
        {
            ["archipelagoGame"] = apGame,
            ["mod"] = mod,
            ["hostOnly"] = hostOnly,
        };
        // only where it is set, so the entries of tested games stay as they are
        if (untested) game["untested"] = true;
        game["modVersion"] = modVersion;
        game["companions"] = companions;
        return game;
    }

    internal static string? TryName(string adapterDir)
    {
        try { return (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(adapterDir, "adapter.json")))!["name"] is string name ? "Kastrel-" + name : null; }
        catch (Exception) { return null; }
    }

    internal static (JsonObject Entry, string Name) BuildAdapter(string root, string dir, string community, IReadOnlyList<string> modDirs, string modVersion,
        Dictionary<string, JsonObject> published, string baseUrl, string dist, Signatures standIns)
    {
        var adapterJson = Path.Combine(dir, "adapter.json");
        var a = JsonNode.Parse(File.ReadAllText(adapterJson))!.AsObject();
        var name = (string?)a["name"] ?? throw new Exception("adapter.json: name missing");
        var version = (string?)a["version"] ?? throw new Exception("adapter.json: version missing");
        if (!Version.IsMatch(version)) throw new Exception("adapter.json: version must be X.Y.Z");

        // a published version is never replaced: changed sources need the next version
        var hash = SourceHash(root, dir);
        if (published.TryGetValue("Kastrel-" + name, out var out_) && (string?)out_["sourceHash"] is string was && was != hash
            && Compare(version, (string)out_["version"]!) <= 0)
        {
            var next = NextPatch((string)out_["version"]!);
            if (!Bump) throw new Exception($"sources changed since the published {out_["version"]}; raise version in adapter.json to {next}");
            File.WriteAllText(adapterJson, Regex.Replace(File.ReadAllText(adapterJson), "(\"version\"\\s*:\\s*\")[^\"]+(\")", "${1}" + next + "${2}"));
            Console.WriteLine($"sources changed: version {version} -> {next}");
            version = next;
        }
        var description = (string?)a["description"] ?? "";
        if (!PackageName.IsMatch(name)) throw new Exception("adapter.json: name may only use letters, digits and _");
        if (!Version.IsMatch(version)) throw new Exception("adapter.json: version must be X.Y.Z");
        if (description.Length > 250) throw new Exception("adapter.json: description longer than 250 characters");
        var full = "Kastrel-" + name;
        var requires = a["requires"]?.AsArray().Select(r => (string)r!).ToList() ?? new List<string>();
        // members of .NET types, and functions and lines of GDScript in the mod's .pck files
        var scripts = requires.Where(r => r.StartsWith("res://", StringComparison.Ordinal)).ToList();
        var members = requires.Where(r => !r.StartsWith("res://", StringComparison.Ordinal)).ToList();
        var kit = KitOf(root, dir);
        var info = kit == null ? new JsonObject() : KitInfo(root, kit);

        var output = Path.Combine(root, "build", community, Path.GetFileName(dir));
        if (Directory.Exists(output)) Directory.Delete(output, true);
        Run(root, "dotnet", $"build \"{dir}\" -c Release -o \"{output}\"" + ReferenceArg(root, kit));
        var dll = Path.Combine(output, "Kastrel." + name + ".dll");
        if (!File.Exists(dll)) throw new Exception("build produced no " + Path.GetFileName(dll));

        var missing = MemberCheck(members, modDirs.ToArray());
        missing.AddRange(GdScript.Check(scripts, modDirs));
        var dependencies = Dependencies(info, a, modDirs);
        missing.AddRange(dependencies.Missing);
        if (missing.Count > 0) throw new Exception("version " + modVersion + " of the mod lacks " + string.Join(", ", missing));
        Console.WriteLine(full + ": all " + (requires.Count + dependencies.Count) + " names found");

        // what the adapter needs of the mod has to be in the stand-ins, or no test uses it; the
        // tests of a GDScript mod feed the adapter what its entries describe, so these are their own stand-ins
        var untested = members.Where(r => r.IndexOf("::", StringComparison.Ordinal) is var sep && (sep < 0 || !standIns.HasName(r[..sep], r[(sep + 2)..]))).ToList();
        if (untested.Count > 0) throw new Exception("no stand-in in tests/ for " + string.Join(", ", untested));

        // the published version, also when adapter.json lags behind it with the same sources
        if (published.TryGetValue(full, out var old) && ((string?)old["version"] == version
            || (Compare(version, (string)old["version"]!) < 0 && (string?)old["sourceHash"] == hash)))
        {
            Console.WriteLine(full + " " + version + " is published already and unchanged");
            var keep = old.DeepClone().AsObject();
            keep["modVersion"] = modVersion;
            keep["sourceHash"] = hash;
            return (keep, full);
        }

        var file = full + "-" + version + ".zip";
        var zipPath = Path.Combine(dist, file);
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var thunderstore = new JsonObject
            {
                ["name"] = name,
                ["version_number"] = version,
                ["website_url"] = Website,
                ["description"] = description,
                ["dependencies"] = new JsonArray(),
            };
            Entry(zip, "manifest.json", thunderstore.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            Entry(zip, "README.md", "# " + name.Replace('_', ' ') + "\n\n" + description + "\n\nInstalled by Kastrel for Archipelago profiles. Without Kastrel it does nothing.\nSource: " + Website + "\n");
            zip.CreateEntryFromFile(Path.Combine(root, "kit", "icon.png"), "icon.png");
            // where the kit's loader looks for it (kit.json "zip"), with the files it needs there
            var layout = info["zip"];
            var folder = layout == null ? "" : Fill((string)layout["folder"]!, a, version) + "/";
            zip.CreateEntryFromFile(dll, folder + Path.GetFileName(dll));
            foreach (var template in layout?["templates"]?.AsArray() ?? new JsonArray())
                Entry(zip, folder + (string)template!, Fill(JsonNode.Parse(File.ReadAllText(Path.Combine(root, "kits", kit!, (string)template!))), a, version)!
                    .ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        var sha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zipPath))).ToLowerInvariant();
        Console.WriteLine("packed " + file);
        return (new JsonObject
        {
            ["source"] = "kastrel",
            ["name"] = full,
            ["version"] = version,
            ["url"] = baseUrl.TrimEnd('/') + "/" + file,
            ["sha256"] = sha,
            ["modVersion"] = modVersion,
            ["sourceHash"] = hash,
        }, full);
    }

    /// <summary>
    /// The kit an adapter is built with: the name of its project file. Adapter.csproj (null here)
    /// is the BepInEx 5 kit in kit/; any other name is a folder of kits/.
    /// </summary>
    internal static string? KitOf(string root, string adapterDir)
    {
        var projects = Directory.Exists(adapterDir) ? Directory.GetFiles(adapterDir, "*.csproj") : Array.Empty<string>();
        if (projects.Length > 1) throw new Exception("an adapter has one project file, named after its kit");
        var kit = projects.Length == 0 ? "Adapter" : Path.GetFileNameWithoutExtension(projects[0]);
        if (kit == "Adapter") return null;
        if (!File.Exists(Path.Combine(root, "kits", kit, "Adapter.props"))) throw new Exception("no kit " + kit + " (kits/" + kit + "/Adapter.props) for " + Path.GetFileName(projects[0]));
        return kit;
    }

    /// <summary>What kits/&lt;kit&gt;/kit.json says: "sources" (what else goes into its adapters), "tests" (its test program), "skeleton" (the kit whose skeleton it shares) and what the kits of other loaders need.</summary>
    internal static JsonObject KitInfo(string root, string kit)
    {
        var file = Path.Combine(root, "kits", kit, "kit.json");
        return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file))!.AsObject() : new JsonObject();
    }

    /// <summary>A kit's own files and those its kit.json names as "sources" (files or folders, from the repository's root), without the skeletons for new adapters.</summary>
    internal static IEnumerable<string> KitFiles(string root, string kit)
    {
        var paths = new List<string> { Path.Combine("kits", kit) };
        paths.AddRange(KitInfo(root, kit)["sources"]?.AsArray().Select(s => (string)s!) ?? Enumerable.Empty<string>());
        foreach (var path in paths)
        {
            var full = Path.Combine(root, path);
            if (File.Exists(full)) yield return full;
            else if (Directory.Exists(full))
                foreach (var f in Directory.EnumerateFiles(full, "*", SearchOption.AllDirectories).Where(f => !Built(f) && !Parts(f).Contains("skeleton"))) yield return f;
            else throw new Exception("kits/" + kit + "/kit.json: no " + path);
        }
    }

    /// <summary>The kits in kits/: the folders with a kit.json.</summary>
    internal static List<string> Kits(string root)
    {
        var kits = Path.Combine(root, "kits");
        return Directory.Exists(kits)
            ? Directory.GetDirectories(kits).Where(k => File.Exists(Path.Combine(k, "kit.json"))).Select(k => Path.GetFileName(k)!).OrderBy(k => k, StringComparer.Ordinal).ToList()
            : new List<string>();
    }

    /// <summary>
    /// kit.json "reference": an assembly the kit's adapters and tests are built against that is on
    /// no package feed, as a Thunderstore package, its exact version, the file in it, the file's
    /// sha256 and the MSBuild property that takes its path. Null for kits without one.
    /// </summary>
    static (string Package, string Version, string File, string Sha256, string Property, string Path)? Reference(string root, string kit)
    {
        var r = KitInfo(root, kit)["reference"];
        if (r == null) return null;
        string Field(string key) => (string?)r[key] ?? throw new Exception("kits/" + kit + "/kit.json: reference needs package, version, file, sha256 and property");
        var (package, version, file, sha, property) = (Field("package"), Field("version"), Field("file"), Field("sha256"), Field("property"));
        if (!ModId.IsMatch(package)) throw new Exception("kits/" + kit + "/kit.json: reference package must be Namespace-Name");
        return (package, version, file, sha, property, Path.Combine(root, "refs", "_kits", kit, Path.GetFileName(file)));
    }

    static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Downloads a kit's reference (once) into refs/_kits/&lt;kit&gt;/, and only keeps it with the sha256 kit.json pins.</summary>
    internal static async Task FetchReference(HttpClient http, string root, string kit)
    {
        var reference = Reference(root, kit);
        if (reference == null) return;
        var (package, version, file, sha, _, path) = reference.Value;
        if (File.Exists(path) && Sha256(File.ReadAllBytes(path)) == sha) return;
        var dash = package.IndexOf('-');
        var info = JsonNode.Parse(await http.GetStringAsync($"{Thunderstore.TrimEnd('/')}/api/experimental/package/{package[..dash]}/{package[(dash + 1)..]}/{version}/"))!;
        using var zip = new ZipArchive(new MemoryStream(await http.GetByteArrayAsync((string)info["download_url"]!)));
        var entry = zip.Entries.FirstOrDefault(e => e.FullName.Replace('\\', '/') == file) ?? throw new Exception(package + " " + version + " has no " + file);
        var bytes = new MemoryStream();
        using (var s = entry.Open()) s.CopyTo(bytes);
        var got = Sha256(bytes.ToArray());
        if (got != sha) throw new Exception(file + " of " + package + " " + version + " is not the one kits/" + kit + "/kit.json pins (its sha256 is " + got + ")");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes.ToArray());
        Console.WriteLine("fetched " + file + " of " + package + " " + version + " for the kit " + kit);
    }

    /// <summary>The MSBuild property with the kit's reference, checked again; "" for kits without one.</summary>
    internal static string ReferenceArg(string root, string? kit)
    {
        var reference = kit == null ? null : Reference(root, kit);
        if (reference == null) return "";
        var (package, version, file, sha, property, path) = reference.Value;
        if (!File.Exists(path) || Sha256(File.ReadAllBytes(path)) != sha) throw new Exception(file + " of " + package + " " + version + " is not fetched and checked (" + path + ")");
        return $" -p:{property}=\"{path}\"";
    }

    /// <summary>
    /// A text or a JSON template of a kit filled in from adapter.json: "{{key}}" in a text is the
    /// key's text there, a value that is only "{{key}}" becomes the key's value as it is (a list,
    /// say). {{version}} is the version being packed.
    /// </summary>
    internal static string Fill(string text, JsonObject adapter, string version) =>
        Regex.Replace(text, @"\{\{(\w+)\}\}", m => m.Groups[1].Value == "version" ? version
            : adapter[m.Groups[1].Value] is JsonValue v && v.TryGetValue<string>(out var s) ? s : throw new Exception("adapter.json: " + m.Groups[1].Value + " missing, the kit's package needs it"));

    internal static JsonNode? Fill(JsonNode? node, JsonObject adapter, string version) => node switch
    {
        JsonObject o => new JsonObject(o.Select(p => KeyValuePair.Create(p.Key, Fill(p.Value, adapter, version)))),
        JsonArray a => new JsonArray(a.Select(x => Fill(x, adapter, version)).ToArray()),
        JsonValue v when v.TryGetValue<string>(out var text) => Regex.Match(text, @"^\{\{(\w+)\}\}$") is { Success: true } m && m.Groups[1].Value != "version"
            ? adapter[m.Groups[1].Value]?.DeepClone() ?? throw new Exception("adapter.json: " + m.Groups[1].Value + " missing, the kit's package needs it")
            : JsonValue.Create(Fill(text, adapter, version)),
        _ => node?.DeepClone(),
    };

    /// <summary>
    /// kit.json "dependencies": where the mods of the kit's loader name themselves (files of the
    /// mod's package, * for any folder, and the key there). Every entry of "dependencies" in
    /// adapter.json has to be one of those names in the newest version of the mod.
    /// </summary>
    internal static (int Count, List<string> Missing) Dependencies(JsonObject kit, JsonObject adapter, IEnumerable<string> modDirs)
    {
        if (kit["dependencies"] is not JsonObject d) return (0, new List<string>());
        var files = new Regex("^" + Regex.Escape((string)d["in"]!).Replace(@"\*", "[^/]*") + "$");
        var key = (string)d["key"]!;
        var listed = adapter["dependencies"]?.AsArray().Select(x => (string)x!).ToList() ?? throw new Exception("adapter.json: dependencies missing (the mods of the loader it needs)");
        var names = new HashSet<string>();
        foreach (var dir in modDirs)
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(f => files.IsMatch(Path.GetRelativePath(dir, f).Replace('\\', '/'))))
            {
                try { if ((string?)JsonNode.Parse(File.ReadAllText(f))?[key] is string name) names.Add(name); }
                catch (Exception e) when (e is JsonException or InvalidOperationException) { } // not the file the kit means
            }
        return (listed.Count, listed.Where(n => !names.Contains(n)).Select(n => n + " (no " + d["in"] + " with " + key + " " + n + ")").ToList());
    }

    static string[] Parts(string file) => file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    static bool Built(string file) => Parts(file).Any(p => p is "bin" or "obj");

    /// Hash over everything that goes into an adapter's DLL: its own sources, adapter.json without
    /// the version, the kit, the library and the shared build file. Line endings do not count.
    internal static string SourceHash(string root, string dir)
    {
        var kit = KitOf(root, dir);
        var own = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(f => !Built(f));
        var all = kit == null
            ? own.Concat(Directory.EnumerateFiles(Path.Combine(root, "kit"), "*", SearchOption.AllDirectories))
                .Append(Path.Combine(root, "lib", "KastrelConnect.cs"))
                .Append(Path.Combine(root, "games", "Directory.Build.props"))
            : own.Append(Path.Combine(root, "lib", "KastrelConnect.cs")).Concat(KitFiles(root, kit));
        var files = all
            .Select(f => (Rel: Path.GetRelativePath(root, f).Replace('\\', '/'), Full: f))
            .DistinctBy(f => f.Rel)
            .OrderBy(f => f.Rel, StringComparer.Ordinal);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (rel, full) in files)
        {
            var bytes = File.ReadAllBytes(full);
            if (Path.GetExtension(full) is ".cs" or ".csproj" or ".json" or ".props")
            {
                var text = System.Text.Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n");
                if (Path.GetFileName(full) == "adapter.json") text = Regex.Replace(text, "\"version\"\\s*:\\s*\"[^\"]*\"", "");
                bytes = System.Text.Encoding.UTF8.GetBytes(text);
            }
            sha.AppendData(System.Text.Encoding.UTF8.GetBytes(rel + "\0"));
            sha.AppendData(bytes);
            sha.AppendData(new byte[] { 0 });
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    internal static int Compare(string a, string b)
    {
        var x = a.Split('.').Select(int.Parse).ToArray();
        var y = b.Split('.').Select(int.Parse).ToArray();
        for (int i = 0; i < 3; i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]);
        return 0;
    }

    internal static string NextPatch(string v)
    {
        var p = v.Split('.').Select(int.Parse).ToArray();
        return $"{p[0]}.{p[1]}.{p[2] + 1}";
    }

    internal static void Entry(ZipArchive zip, string name, string text)
    {
        using var w = new StreamWriter(zip.CreateEntry(name).Open());
        w.Write(text);
    }

    /// <summary>Downloads the newest version of a Thunderstore package (once) and returns its version and folder.</summary>
    internal static async Task<(string Version, string Dir)> FetchMod(HttpClient http, string mod, string refs)
    {
        var dash = mod.IndexOf('-');
        var info = JsonNode.Parse(await http.GetStringAsync($"{Thunderstore.TrimEnd('/')}/api/experimental/package/{mod[..dash]}/{mod[(dash + 1)..]}/"))!;
        var latest = info["latest"]!;
        var version = (string)latest["version_number"]!;
        var dir = Path.Combine(refs, mod + "-" + version);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any()) return (version, dir);
        if (Directory.Exists(refs)) Directory.Delete(refs, true);
        Directory.CreateDirectory(dir);
        var bytes = await http.GetByteArrayAsync((string)latest["download_url"]!);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        zip.ExtractToDirectory(dir);
        return (version, dir);
    }

    // ------------------------------------------------------------------------------ member check

    /// <summary>
    /// The entries of `requires` ("Namespace.Type::Member", ".ctor" for constructors) that no DLL in
    /// <paramref name="dirs"/> declares on the type or one of its base types. Reads metadata only.
    /// </summary>
    internal static List<string> MemberCheck(List<string> requires, params string[] dirs)
    {
        var types = new Dictionary<string, (HashSet<string> Members, string? Base)>();
        foreach (var dll in Dlls(dirs))
        {
            try
            {
                using var stream = File.OpenRead(dll);
                using var pe = new PEReader(stream);
                if (!pe.HasMetadata) continue;
                var md = pe.GetMetadataReader();
                foreach (var h in md.TypeDefinitions)
                {
                    var t = md.GetTypeDefinition(h);
                    var members = new HashSet<string>();
                    foreach (var m in t.GetMethods()) members.Add(md.GetString(md.GetMethodDefinition(m).Name));
                    foreach (var f in t.GetFields()) members.Add(md.GetString(md.GetFieldDefinition(f).Name));
                    foreach (var p in t.GetProperties()) members.Add(md.GetString(md.GetPropertyDefinition(p).Name));
                    foreach (var e in t.GetEvents()) members.Add(md.GetString(md.GetEventDefinition(e).Name));
                    types.TryAdd(FullName(md, t), (members, BaseName(md, t.BaseType)));
                }
            }
            catch (BadImageFormatException)
            {
                // not a .NET assembly
            }
        }

        var missing = new List<string>();
        foreach (var req in requires)
        {
            var sep = req.IndexOf("::", StringComparison.Ordinal);
            if (sep < 0) { missing.Add(req + " (not Type::Member)"); continue; }
            var found = false;
            for (string? cur = req[..sep]; cur != null && types.TryGetValue(cur, out var info); cur = info.Base)
                if (info.Members.Contains(req[(sep + 2)..])) { found = true; break; }
            if (!found) missing.Add(req);
        }
        return missing;
    }

    internal static string FullName(MetadataReader md, TypeDefinition t)
    {
        var name = md.GetString(t.Name);
        if (t.IsNested) return FullName(md, md.GetTypeDefinition(t.GetDeclaringType())) + "+" + name;
        var ns = md.GetString(t.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    internal static string? BaseName(MetadataReader md, EntityHandle h)
    {
        if (h.IsNil) return null;
        if (h.Kind == HandleKind.TypeDefinition) return FullName(md, md.GetTypeDefinition((TypeDefinitionHandle)h));
        if (h.Kind == HandleKind.TypeSpecification)
        {
            // a generic base such as Singleton<Manager>: its members are those of Singleton`1
            var blob = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)h).Signature);
            if (blob.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return null;
            blob.ReadSignatureTypeCode();
            return BaseName(md, blob.ReadTypeHandle());
        }
        var tr = md.GetTypeReference((TypeReferenceHandle)h);
        var name = md.GetString(tr.Name);
        // a nested type of another assembly, written like FullName writes nested types
        if (tr.ResolutionScope.Kind == HandleKind.TypeReference) return BaseName(md, (TypeReferenceHandle)tr.ResolutionScope) + "+" + name;
        var ns = md.GetString(tr.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    // ---------------------------------------------------------------------------------- describe

    /// <summary>Prints the newest version's types, or the members of the named ones as the stand-in check writes them.</summary>
    internal static async Task Describe(string root, string community, List<string> types)
    {
        var manifest = Path.Combine(root, "games", community, "manifest.json");
        if (!File.Exists(manifest)) throw new Problem("no games/" + community + "/manifest.json");
        var json = JsonNode.Parse(File.ReadAllText(manifest))!.AsObject();
        var mod = (string?)json["mod"] ?? throw new Problem("manifest.json: mod missing");
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("kastrel-archipelago-connect-build/1");
        var (version, dirs) = await FetchMods(http, root, community, json, mod, "");
        var sigs = Signatures.Read(Dlls(dirs));
        if (types.Count == 0)
        {
            foreach (var t in sigs.Types.Keys.OrderBy(t => t, StringComparer.Ordinal)) Console.WriteLine(t);
            return;
        }
        foreach (var t in types)
        {
            if (!sigs.Types.TryGetValue(t, out var info)) throw new Problem(t + " is not in " + mod + " " + version);
            Console.WriteLine();
            Console.WriteLine(t + (info.Base == null ? "" : " : " + info.Base));
            foreach (var m in info.Members) Console.WriteLine("  " + m);
        }
    }

    // --------------------------------------------------------------------------------------- new

    internal static void New(string root, string community, string mod, string? kit = null)
    {
        if (!Community.IsMatch(community)) throw new Problem("community must look like lethal-company");
        if (!ModId.IsMatch(mod)) throw new Problem("mod must be Namespace-Name as on Thunderstore");
        var dir = Path.Combine(root, "games", community);
        if (Directory.Exists(dir)) throw new Problem("games/" + community + " exists already");
        bool Known(string k) => Skeleton(root, k) is not string s || File.Exists(Path.Combine(s, "Adapter.cs"));
        if (kit != null && !Known(kit))
        {
            var kits = Directory.Exists(Path.Combine(root, "kits"))
                ? Directory.GetDirectories(Path.Combine(root, "kits")).Select(k => Path.GetFileName(k)!).Where(Known).OrderBy(k => k, StringComparer.Ordinal).ToList()
                : new List<string>();
            throw new Problem("no kit " + kit + "; there " + (kits.Count == 0 ? "is none in kits/" : "are " + string.Join(", ", kits)));
        }
        var skeleton = Skeleton(root, kit);
        // where its tests go: the test program of its kit
        var program = kit == null ? "tests" : (string?)KitInfo(root, kit)["tests"] ?? "tests";
        var made = "created games/" + community + " with an adapter skeleton" + (kit == null ? "" : " of the kit " + kit) + " and " + program + "/" + community + " for its tests; fill in the TODOs";
        var adapter = Path.Combine(dir, "adapter");
        Directory.CreateDirectory(adapter);
        var short_ = Regex.Replace(mod[(mod.IndexOf('-') + 1)..], "[^A-Za-z0-9]", "_");
        var name = short_ + "_Autoconnect";
        var ns = "Kastrel.Connect." + Regex.Replace(short_, "^[0-9]", "_$0");
        var suite = string.Concat(community.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
        if (char.IsDigit(suite[0])) suite = "_" + suite;

        File.WriteAllText(Path.Combine(dir, "manifest.json"), $$"""
            {
              "archipelagoGame": "TODO: game name as Archipelago spells it",
              "mod": "{{mod}}",
              "hostOnly": false,
              "untested": true,
              "companions": [
                { "source": "kastrel", "path": "adapter" }
              ]
            }

            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(adapter, "adapter.json"), $$"""
            {
              "name": "{{name}}",
              "version": "1.0.0",
              "description": "Connects {{mod}} to the Archipelago room set in Kastrel.",
              "requires": [
                "TODO.Type::Member"
              ]
            }

            """.Replace("\r\n", "\n"));
        // the project file carries the kit's name, and the build file beside it takes the kit's in
        // place of games/Directory.Build.props; BepInEx 5 needs neither
        File.WriteAllText(Path.Combine(adapter, (kit ?? "Adapter") + ".csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        if (kit != null)
            File.WriteAllText(Path.Combine(adapter, "Directory.Build.props"),
                "<Project>\n  <!-- the kit this adapter is built with: the one its project file is named after -->\n"
                + "  <Import Project=\"$(MSBuildThisFileDirectory)..\\..\\..\\kits\\$(MSBuildProjectName)\\Adapter.props\" />\n</Project>\n");
        var tests = Path.Combine(root, program, community);
        Directory.CreateDirectory(tests);
        if (skeleton != null)
        {
            string Fill(string file) => File.ReadAllText(file).Replace("\r\n", "\n").Replace("{{mod}}", mod).Replace("{{name}}", name)
                .Replace("{{namespace}}", ns).Replace("{{community}}", community).Replace("{{suite}}", suite);
            File.WriteAllText(Path.Combine(adapter, "Adapter.cs"), Fill(Path.Combine(skeleton, "Adapter.cs")));
            // a kit whose adapters list more or other things brings its own
            if (File.Exists(Path.Combine(skeleton, "adapter.json"))) File.WriteAllText(Path.Combine(adapter, "adapter.json"), Fill(Path.Combine(skeleton, "adapter.json")));
            foreach (var f in Directory.GetFiles(Path.Combine(skeleton, "tests"), "*.cs")) File.WriteAllText(Path.Combine(tests, Path.GetFileName(f)), Fill(f));
            Console.WriteLine(made);
            return;
        }
        File.WriteAllText(Path.Combine(adapter, "Adapter.cs"), $$"""
            // Connects {{mod}} to the multiworld Kastrel set.
            // List every mod member used through Ref in adapter.json "requires".
            using BepInEx;
            using HarmonyLib;
            using Kastrel.Connect.Kit;

            namespace {{ns}}
            {
                [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
                [BepInDependency("TODO: the mod's BepInPlugin GUID", BepInDependency.DependencyFlags.HardDependency)]
                public class Adapter : BaseUnityPlugin
                {
                    static Adapter self;
                    static KastrelConnection target;

                    void Awake()
                    {
                        self = this;
                        KastrelConnection c;
                        if (!KastrelConnect.TryGet(out c)) return;
                        target = c;
                        var trigger = AccessTools.Method("TODO.Type:Method");
                        if (trigger == null)
                        {
                            Logger.LogWarning("Trigger not found. Connect in the game as usual.");
                            return;
                        }
                        new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(trigger, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
                    }

                    static void After()
                    {
                        Later.Run(self.Logger, 1f, 20f, () => true, Connect);
                    }

                    static void Connect()
                    {
                        if (!target.IsReachable(1000)) return;
                        // TODO: call the mod's connect function with target.Host, target.Port, target.Slot, target.Password
                    }
                }
            }

            """.Replace("\r\n", "\n"));
        // and its tests, which fail until they test something
        File.WriteAllText(Path.Combine(tests, "Mod.cs"), $$"""
            // Stand-ins for the {{mod}} types the adapter uses, with the mod's own names, signatures and
            // parameter names (`dotnet run --project tools/Builder -- describe {{community}} <Namespace.Type>`).
            // One for every entry of "requires" in adapter.json. Mark the game's own types [FromGame].
            using Kastrel.Connect.Tests;

            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(tests, "Tests.cs"), $$"""
            // The {{community}} adapter: every case it tells apart (see tests/README.md).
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

            """.Replace("\r\n", "\n"));
        Console.WriteLine(made);
    }

    /// <summary>
    /// The folder with the skeleton for a kit's new adapters: its own, or that of the kit whose
    /// folder its kit.json names as "skeleton" (kits that differ in what they are built for, not
    /// in how an adapter is written). Null for BepInEx 5, whose folder is kit and whose skeleton
    /// is the one in New.
    /// </summary>
    internal static string? Skeleton(string root, string? kit)
    {
        var from = kit == null ? "kit" : (string?)KitInfo(root, kit)["skeleton"] ?? "kits/" + kit;
        return from == "kit" ? null : Path.Combine(root, from, "skeleton");
    }

    // ------------------------------------------------------------------------------------ helpers

    internal static void Section(string title)
    {
        Console.WriteLine();
        Console.WriteLine("== " + title);
    }

    internal static void Run(string dir, string exe, string args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo(exe, args) { WorkingDirectory = dir, UseShellExecute = false };
        using var p = System.Diagnostics.Process.Start(psi)!;
        p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception(exe + " " + args + " failed with exit code " + p.ExitCode);
    }
}
