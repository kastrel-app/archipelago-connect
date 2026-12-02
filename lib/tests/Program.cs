using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Kastrel.Connect;

static class Program
{
    static int failed;

    static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "ok   " : "FAIL ") + name);
        if (!ok) failed++;
    }

    static int Main()
    {
        var good = "{\"protocol\": 1, \"host\": \"127.0.0.1\", \"port\": 38281, \"slot\": \"Player \\\"One\\\" \\u00e9\", \"game\": \"Lethal Company\", \"role\": \"host\"}";

        var c = KastrelConnect.Parse(good);
        Check("reads a complete file", c != null && c.Host == "127.0.0.1" && c.Port == 38281 && c.Game == "Lethal Company" && c.IsHost);
        Check("unescapes strings", c != null && c.Slot == "Player \"One\" \u00e9");
        Check("password is empty when left out", c != null && c.Password == "");
        Check("uri", c != null && c.Uri == "ws://127.0.0.1:38281");

        Check("byte order mark and unknown fields are fine",
            KastrelConnect.Parse("\uFEFF{\"protocol\":1,\"host\":\"h\",\"port\":1,\"extra\":{\"a\":[1,2,{\"b\":null}]},\"flag\":true}") != null);
        Check("no real server unless given", c != null && c.ServerHost == "" && c.ServerPort == 0);
        var withServer = KastrelConnect.Parse("{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":1,\"serverHost\":\"archipelago.gg\",\"serverPort\":38281}");
        Check("real server", withServer != null && withServer.ServerHost == "archipelago.gg" && withServer.ServerPort == 38281);
        var badServer = KastrelConnect.Parse("{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":1,\"serverHost\":\"x\",\"serverPort\":0}");
        Check("a real server without port is dropped", badServer != null && badServer.ServerHost == "");
        Check("join role", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1,\"role\":\"join\"}").IsHost == false);
        Check("newer protocol is refused", KastrelConnect.Parse(good.Replace("\"protocol\": 1", "\"protocol\": 2")) == null);
        Check("missing protocol is refused", KastrelConnect.Parse("{\"host\":\"h\",\"port\":1}") == null);
        Check("missing host is refused", KastrelConnect.Parse("{\"protocol\":1,\"port\":1}") == null);
        Check("bad port is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":70000}") == null);
        Check("fractional port is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1.5}") == null);
        Check("port as text is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":\"1\"}") == null);
        Check("broken json is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1") == null);
        Check("trailing text is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1} x") == null);
        Check("an array is refused", KastrelConnect.Parse("[1]") == null);
        Check("empty text is refused", KastrelConnect.Parse("") == null && KastrelConnect.Parse(null) == null);
        Check("an empty object is refused", KastrelConnect.Parse("{}") == null);
        Check("a port beyond any number is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1e20}") == null);
        Check("host as a number is refused", KastrelConnect.Parse("{\"protocol\":1,\"host\":5,\"port\":1}") == null);
        var escapes = KastrelConnect.Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1,\"slot\":\"\\\"\\\\\\/\\b\\f\\n\\r\\t\\u0041\"}");
        Check("every escape", escapes != null && escapes.Slot == "\"\\/\b\f\n\r\tA");
        Check("spaces and values of every kind around it are fine",
            KastrelConnect.Parse(" {\t\"protocol\":1,\r\n\"host\":\"h\",\"port\":1,\"a\":[ ],\"b\":{ },\"c\":[1, [2], {\"d\":false}],\"n\":-1.5e3} ") != null);
        foreach (var broken in new[]
        {
            "{\"protocol\" 1}", "{\"protocol\":1 \"host\":\"h\"}", "{protocol:1}", "{\"a\":[1 2]}", "{\"a\":-}", "{\"a\":nope}",
            "{\"a\":\"\\x\"}", "{\"a\":\"\\u12\"}", "{\"a\":\"open", "{\"a\":[1,",
        })
            Check("refused: " + broken, KastrelConnect.Parse(broken) == null);

        // the file is found from anywhere below the profile
        var root = Path.Combine(Path.GetTempPath(), "kastrel-connect-test-" + Guid.NewGuid().ToString("N"));
        var profile = Path.Combine(root, "profile");
        var plugin = Path.Combine(profile, "BepInEx", "plugins", "Author-Mod");
        Directory.CreateDirectory(plugin);
        try
        {
            KastrelConnection found;
            Check("nothing found without the file", !KastrelConnect.TryGet(plugin, out found) && found == null);

            var file = Path.Combine(profile, KastrelConnect.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, good);
            Check("found from the plugin folder", KastrelConnect.TryGet(plugin, out found) && found.Port == 38281 && found.File == file);
            Check("found from the profile itself", KastrelConnect.TryGet(profile, out found));
            Check("not found above the profile", !KastrelConnect.TryGet(root, out found));

            File.WriteAllText(file, "not json");
            Check("a broken file means not started by Kastrel", !KastrelConnect.TryGet(plugin, out found) && found == null);

            Check("missing start folder", !KastrelConnect.TryGet(Path.Combine(root, "nope"), out found) && !KastrelConnect.TryGet((string)null, out found));
            Check("a start folder no system allows", !KastrelConnect.TryGet("bad\0path", out found) && found == null);
            Check("searched from the mod's own folder: these checks were not started by Kastrel", !KastrelConnect.TryGet(out found) && found == null);
        }
        finally
        {
            Directory.Delete(root, true);
        }

        // reachable only while something listens
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var live = KastrelConnect.Parse("{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + port + "}");
        Check("reachable while the proxy listens", live.IsReachable(1000));
        listener.Stop();
        Check("not reachable once it stopped", !live.IsReachable(1000));
        live.Port = -1;
        Check("nor at a port that cannot be", !live.IsReachable(1000));

        Console.WriteLine(failed == 0 ? "all checks passed" : failed + " checks failed");
        return failed == 0 ? 0 : 1;
    }
}
