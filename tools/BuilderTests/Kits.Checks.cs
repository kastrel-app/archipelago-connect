using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;

namespace Kastrel.Connect.Build.Tests
{
    static partial class Checks
    {
        /// <summary>kit.json "reference": a loader's assembly from Thunderstore, pinned by its sha256.</summary>
        static void KitReference(string temp, Thunderstore store)
        {
            Section("a kit's reference from Thunderstore");
            var root = Path.Combine(temp, "reference");
            var kit = Path.Combine(root, "kits", "loader");
            Directory.CreateDirectory(kit);
            Directory.CreateDirectory(Path.Combine(root, "kits", "plain"));
            File.WriteAllText(Path.Combine(root, "kits", "plain", "kit.json"), "{ }");
            Directory.CreateDirectory(Path.Combine(root, "kits", "no-kit-json"));
            var dll = Encoding.UTF8.GetBytes("the loader");
            void Pin(string sha, string file = "core/Loader.dll", string package = "Test-Loader")
            {
                File.WriteAllText(Path.Combine(kit, "kit.json"), "{ \"reference\": { \"package\": \"" + package + "\", \"version\": \"2.0.1\", \"file\": \"" + file + "\", \"sha256\": \"" + sha + "\", \"property\": \"LoaderDll\" } }");
            }
            var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(dll)).ToLowerInvariant();
            store.Packages["Test-Loader"] = ("2.0.1", () => Thunderstore.Zip(new[] { ("core/Loader.dll", dll), ("README.md", new byte[] { 1 }) }));
            using var http = new HttpClient();
            void Fetch() { Program.FetchReference(http, root, "loader").GetAwaiter().GetResult(); }
            var path = Path.Combine(root, "refs", "_kits", "loader", "Loader.dll");

            Pin(sha);
            Same("the kits: the folders of kits/ with a kit.json", new[] { "loader", "plain" }, Program.Kits(root));
            Same("none without kits/", new string[0], Program.Kits(temp));
            var e = Thrown(() => Program.ReferenceArg(root, "loader"));
            Check("not fetched yet: no build with it", e != null && e.Message == "core/Loader.dll of Test-Loader 2.0.1 is not fetched and checked (" + path + ")", e?.Message);
            var before = store.Downloads;
            var text = Output(() => { Fetch(); return 0; }, out _);
            Check("the exact version is fetched and only the file is kept", File.ReadAllBytes(path).SequenceEqual(dll) && store.Downloads == before + 1 && Directory.GetFiles(Path.GetDirectoryName(path)).Length == 1
                && text.Contains("fetched core/Loader.dll of Test-Loader 2.0.1 for the kit loader"), text);
            Fetch();
            Same("only once", before + 1, store.Downloads);
            Same("the build gets its path as the kit's property", " -p:LoaderDll=\"" + path + "\"", Program.ReferenceArg(root, "loader"));
            Check("kits without a reference get nothing", Program.ReferenceArg(root, "plain") == "" && Program.ReferenceArg(root, null) == "" && Thrown(() => Program.FetchReference(http, root, "plain").Wait()) == null);

            File.WriteAllBytes(path, Encoding.UTF8.GetBytes("changed"));
            e = Thrown(() => Program.ReferenceArg(root, "loader"));
            Check("a file that changed is not built with", e != null && e.Message.Contains("is not fetched and checked"), e?.Message);
            Fetch();
            Check("but fetched again", File.ReadAllBytes(path).SequenceEqual(dll) && store.Downloads == before + 2);

            File.Delete(path);
            Pin(new string('0', 64));
            e = Thrown(Fetch);
            Check("another file than kit.json pins is not kept", e != null && e.Message == "core/Loader.dll of Test-Loader 2.0.1 is not the one kits/loader/kit.json pins (its sha256 is " + sha + ")" && !File.Exists(path), e?.Message);
            Pin(sha, "core/Other.dll");
            e = Thrown(Fetch);
            Check("a file the package does not have", e != null && e.Message == "Test-Loader 2.0.1 has no core/Other.dll", e?.Message);
            Pin(sha, package: "nodash");
            e = Thrown(Fetch);
            Check("a package that is not Namespace-Name", e != null && e.Message == "kits/loader/kit.json: reference package must be Namespace-Name", e?.Message);
            File.WriteAllText(Path.Combine(kit, "kit.json"), "{ \"reference\": { \"package\": \"Test-Loader\" } }");
            e = Thrown(Fetch);
            Check("a reference without all it needs", e != null && e.Message == "kits/loader/kit.json: reference needs package, version, file, sha256 and property", e?.Message);
            store.Packages["Test-Loader"] = ("2.0.2", store.Packages["Test-Loader"].Zip);
            Pin(sha);
            Check("a version Thunderstore does not have", Thrown(Fetch) is HttpRequestException);
        }

        /// <summary>kit.json "zip" templates filled from adapter.json, and "dependencies" looked for in the mod.</summary>
        static void KitPackaging(string temp)
        {
            Section("a kit's package and the mods it needs");
            var adapter = JsonNode.Parse("{ \"name\": \"N\", \"description\": \"say \\\"hi\\\"\", \"dependencies\": [\"a.B\", \"c\"], \"count\": 3 }").AsObject();
            Same("{{key}} in a text: adapter.json's text, {{version}} the version packed", "GDWeave/mods/Kastrel.N/1.0.1", Program.Fill("GDWeave/mods/Kastrel.{{name}}/{{version}}", adapter, "1.0.1"));
            var e = Thrown(() => Program.Fill("{{nope}}", adapter, "1.0.0"));
            Check("a key adapter.json does not have", e != null && e.Message == "adapter.json: nope missing, the kit's package needs it", e?.Message);
            e = Thrown(() => Program.Fill("{{dependencies}}", adapter, "1.0.0"));
            Check("or not as text", e != null && e.Message == "adapter.json: dependencies missing, the kit's package needs it", e?.Message);
            var template = JsonNode.Parse("{ \"Id\": \"Kastrel.{{name}}\", \"Dependencies\": \"{{dependencies}}\", \"Metadata\": { \"Version\": \"{{version}}\", \"Description\": \"{{description}}\", \"N\": 1, \"Count\": \"{{count}}\", \"No\": null }, \"List\": [\"{{name}}\", true] }");
            Same("a JSON template: a value of only {{key}} is the value as it is, quotes stay quotes",
                "{\"Id\":\"Kastrel.N\",\"Dependencies\":[\"a.B\",\"c\"],\"Metadata\":{\"Version\":\"1.0.1\",\"Description\":\"say \\u0022hi\\u0022\",\"N\":1,\"Count\":3,\"No\":null},\"List\":[\"N\",true]}",
                Program.Fill(template, adapter, "1.0.1").ToJsonString());
            Check("the template itself stays as it was", template["Id"].ToString() == "Kastrel.{{name}}");
            e = Thrown(() => Program.Fill(JsonNode.Parse("[\"{{nope}}\"]"), adapter, "1.0.0"));
            Check("a value of a key adapter.json does not have", e != null && e.Message == "adapter.json: nope missing, the kit's package needs it", e?.Message);

            var mod = Path.Combine(temp, "loader-mods");
            foreach (var (dir, content) in new[]
            {
                ("one", "{ \"Id\": \"a.B\" }"), ("broken", "{ not json"), ("list", "[1]"), ("no-id", "{ \"Name\": \"x\" }"),
            })
            {
                Directory.CreateDirectory(Path.Combine(mod, "Loader", "mods", dir));
                File.WriteAllText(Path.Combine(mod, "Loader", "mods", dir, "manifest.json"), content);
            }
            File.WriteAllText(Path.Combine(mod, "manifest.json"), "{ \"Id\": \"c\" }");
            Directory.CreateDirectory(Path.Combine(mod, "Loader", "mods", "one", "deeper"));
            File.WriteAllText(Path.Combine(mod, "Loader", "mods", "one", "deeper", "manifest.json"), "{ \"Id\": \"c\" }");
            var kit = JsonNode.Parse("{ \"dependencies\": { \"in\": \"Loader/mods/*/manifest.json\", \"key\": \"Id\" } }").AsObject();
            var (count, missing) = Program.Dependencies(kit, adapter, new[] { mod });
            Check("each one adapter.json lists, found where kit.json says and nowhere else; files that are not the kind it means do not count",
                count == 2 && missing.SequenceEqual(new[] { "c (no Loader/mods/*/manifest.json with Id c)" }), string.Join(" | ", missing));
            var second = Path.Combine(temp, "loader-mods-second");
            Directory.CreateDirectory(Path.Combine(second, "Loader", "mods", "C"));
            File.WriteAllText(Path.Combine(second, "Loader", "mods", "C", "manifest.json"), "{ \"Id\": \"c\" }");
            Same("found in any package of the mod", 0, Program.Dependencies(kit, adapter, new[] { mod, second }).Missing.Count);
            e = Thrown(() => Program.Dependencies(kit, JsonNode.Parse("{ }").AsObject(), new[] { mod }));
            Check("a kit that needs them: adapter.json has to list them", e != null && e.Message == "adapter.json: dependencies missing (the mods of the loader it needs)", e?.Message);
            Same("a kit that does not: none", "0 0", string.Join(" ", new[] { Program.Dependencies(new JsonObject(), adapter, new[] { mod }) }.Select(d => d.Count + " " + d.Missing.Count)));
        }
    }
}
