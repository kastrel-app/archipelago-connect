// dotnet run --project tools/Builder -- build [--published <index.json>] [--base-url <url>]
//     Runs the library checks and the adapter tests (which have to run at least 95 % of each
//     adapter's lines), builds every adapter, checks it against the newest version of its
//     Archipelago mod and writes dist/ with the packages and index.json. Exit code 1 when anything
//     failed; the index then keeps the published package of what failed.
//
// dotnet run --project tools/Builder -- new <community> <Namespace-ModName>
//     Starts a game entry with an adapter skeleton.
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
                    if (words.Count != 3) throw new Problem("usage: new <community> <Namespace-ModName>");
                    New(root, words[1], words[2]);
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

        // the adapters' own code against stand-ins of the mods and the game; afterwards each game
        // compares the stand-ins of its mod with the newest version of that mod
        Section("Adapter tests");
        Signatures standIns;
        try
        {
            var tests = Path.Combine(root, "build", "tests");
            if (Directory.Exists(tests)) Directory.Delete(tests, true);
            // Debug, with line information for the coverage count: apart from the Release builds that get published
            Run(root, "dotnet", $"build tests -c Debug -p:DebugType=portable -o \"{tests}\"");
            // the tests, counting the lines of each adapter they run (with what it carries of kit/ and lib/):
            // fails when a test fails or less than 95 % of any adapter's lines ran
            Run(root, "dotnet", "coverlet build/tests/Tests.dll --target dotnet --targetargs build/tests/Tests.dll --include [Kastrel.*]* "
                + $"--threshold {Coverage} --threshold-type line --threshold-stat minimum --output build/coverage/");
            standIns = Signatures.Read(new[] { Path.Combine(tests, "Tests.dll") });
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED adapter tests: " + e.Message);
            return 1;
        }
        var modTypes = new HashSet<string>();

        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("kastrel-archipelago-connect-build/1");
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

        var (modVersion, modDir) = await FetchMod(http, mod, Path.Combine(root, "refs", community));
        Console.WriteLine("checking against " + mod + " " + modVersion);

        // the tests ran the adapters against stand-ins: they only count if the mod is still like them
        var modSigs = Signatures.ReadDir(modDir);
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
                        var (entry, packageName) = BuildAdapter(root, adapterDir, community, modDir, modVersion, published, baseUrl, dist, standIns);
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
        return new JsonObject
        {
            ["archipelagoGame"] = apGame,
            ["mod"] = mod,
            ["hostOnly"] = hostOnly,
            ["modVersion"] = modVersion,
            ["companions"] = companions,
        };
    }

    internal static string? TryName(string adapterDir)
    {
        try { return (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(adapterDir, "adapter.json")))!["name"] is string name ? "Kastrel-" + name : null; }
        catch (Exception) { return null; }
    }

    internal static (JsonObject Entry, string Name) BuildAdapter(string root, string dir, string community, string modDir, string modVersion,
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

        var output = Path.Combine(root, "build", community, Path.GetFileName(dir));
        if (Directory.Exists(output)) Directory.Delete(output, true);
        Run(root, "dotnet", $"build \"{dir}\" -c Release -o \"{output}\"");
        var dll = Path.Combine(output, "Kastrel." + name + ".dll");
        if (!File.Exists(dll)) throw new Exception("build produced no " + Path.GetFileName(dll));

        var missing = MemberCheck(requires, modDir);
        if (missing.Count > 0) throw new Exception("version " + modVersion + " of the mod lacks " + string.Join(", ", missing));
        Console.WriteLine(full + ": all " + requires.Count + " names found");

        // what the adapter needs of the mod has to be in the stand-ins, or no test uses it
        var untested = requires.Where(r => r.IndexOf("::", StringComparison.Ordinal) is var sep && (sep < 0 || !standIns.HasName(r[..sep], r[(sep + 2)..]))).ToList();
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
            zip.CreateEntryFromFile(dll, Path.GetFileName(dll));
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

    /// Hash over everything that goes into an adapter's DLL: its own sources, adapter.json without
    /// the version, the kit, the library and the shared build file. Line endings do not count.
    internal static string SourceHash(string root, string dir)
    {
        var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "kit"), "*", SearchOption.AllDirectories))
            .Append(Path.Combine(root, "lib", "KastrelConnect.cs"))
            .Append(Path.Combine(root, "games", "Directory.Build.props"))
            .Select(f => (Rel: Path.GetRelativePath(root, f).Replace('\\', '/'), Full: f))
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
    /// <paramref name="dir"/> declares on the type or one of its base types. Reads metadata only.
    /// </summary>
    internal static List<string> MemberCheck(List<string> requires, string dir)
    {
        var types = new Dictionary<string, (HashSet<string> Members, string? Base)>();
        foreach (var dll in Directory.EnumerateFiles(dir, "*.dll", SearchOption.AllDirectories))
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
        var mod = (string?)JsonNode.Parse(File.ReadAllText(manifest))!["mod"] ?? throw new Problem("manifest.json: mod missing");
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("kastrel-archipelago-connect-build/1");
        var (version, dir) = await FetchMod(http, mod, Path.Combine(root, "refs", community));
        Console.WriteLine(mod + " " + version);
        var sigs = Signatures.ReadDir(dir);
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

    internal static void New(string root, string community, string mod)
    {
        if (!Community.IsMatch(community)) throw new Problem("community must look like lethal-company");
        if (!ModId.IsMatch(mod)) throw new Problem("mod must be Namespace-Name as on Thunderstore");
        var dir = Path.Combine(root, "games", community);
        if (Directory.Exists(dir)) throw new Problem("games/" + community + " exists already");
        var adapter = Path.Combine(dir, "adapter");
        Directory.CreateDirectory(adapter);
        var short_ = Regex.Replace(mod[(mod.IndexOf('-') + 1)..], "[^A-Za-z0-9]", "_");
        var name = short_ + "_Autoconnect";
        var ns = "Kastrel.Connect." + Regex.Replace(short_, "^[0-9]", "_$0");

        File.WriteAllText(Path.Combine(dir, "manifest.json"), $$"""
            {
              "archipelagoGame": "TODO: game name as Archipelago spells it",
              "mod": "{{mod}}",
              "hostOnly": false,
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
        File.WriteAllText(Path.Combine(adapter, "Adapter.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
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
        var tests = Path.Combine(root, "tests", community);
        Directory.CreateDirectory(tests);
        var suite = string.Concat(community.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
        if (char.IsDigit(suite[0])) suite = "_" + suite;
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
        Console.WriteLine("created games/" + community + " with an adapter skeleton and tests/" + community + " for its tests; fill in the TODOs");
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
