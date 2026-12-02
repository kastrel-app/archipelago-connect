// What every adapter carries along: the kit (kit/Kit.cs) and the reader of Kastrel's file
// (lib/KastrelConnect.cs). Each adapter has its own internal copy of both, so each copy is checked.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the kit's tests reach by name, the way adapters reach a mod.</summary>
    public class KitBase
    {
        protected static string Inherited = "from the base";
    }

    public class KitTarget : KitBase
    {
        public static int Count = 7;
        public string Text = "field";
        public string Prop { get; set; } = "property";
        public string ReadOnly { get { return "read only"; } }
        public string Broken { get { throw new InvalidOperationException("broken getter"); } set { throw new InvalidOperationException("broken setter"); } }

        public KitTarget() { }
        public KitTarget(string text) { Text = text; }
        KitTarget(int number) { Text = "private " + number; }
        public KitTarget(bool fail) { throw new InvalidOperationException("broken constructor"); }

        public string Echo(string s) { return "string " + (s ?? "null"); }
        public string Echo(int i) { return "int " + i; }
        public void Fail() { throw new InvalidOperationException("the mod failed"); }
        public static T Make<T>() where T : struct { return default(T); }
        public static string Name<T>(T value) { return typeof(T).Name + " " + value; }
    }

    public class KitBehaviour : UnityEngine.MonoBehaviour
    {
    }

    static class Shared
    {
        public static void Run()
        {
            var adapters = Directory.GetFiles(AppContext.BaseDirectory, "Kastrel.*.dll")
                .Select(f => Assembly.Load(AssemblyName.GetAssemblyName(f)))
                .OrderBy(a => a.GetName().Name, StringComparer.Ordinal)
                .ToList();
            Check("every adapter is here", adapters.Count >= 2, string.Join(", ", adapters));
            foreach (var adapter in adapters)
            {
                Kit(adapter);
                ConnectFile(adapter);
            }
        }

        static void Kit(Assembly adapter)
        {
            var name = adapter.GetName().Name;
            Section(name + ": the kit");
            var r = adapter.GetType("Kastrel.Connect.Kit.Ref", true);
            object Call(string method, params object[] args)
            {
                var m = r.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(x => x.Name == method && !x.IsGenericMethodDefinition);
                return m.Invoke(null, args);
            }
            Exception Fails(string method, params object[] args) { return Thrown(() => Call(method, args)); }
            var t = new KitTarget();
            const string T = "Kastrel.Connect.Tests.KitTarget";

            Same("Type finds a type in any loaded assembly", typeof(KitTarget), Call("Type", T));
            Same("and again from what it found before", typeof(KitTarget), Call("Type", T));
            var e = Fails("Type", "No.Such.Type");
            Check("a missing type is a MissingMemberException", e is MissingMemberException && e.Message == "Type No.Such.Type not found", e?.ToString());
            Check("so is a name no type can have", Fails("Type", "Bad[Name") is MissingMemberException);

            Same("Get reads a field", "field", Call("Get", t, "Text"));
            Same("a property", "property", Call("Get", t, "Prop"));
            Same("a static of a type", 7, Call("Get", typeof(KitTarget), "Count"));
            Same("one of the base type", "from the base", Call("Get", typeof(KitTarget), "Inherited"));
            Same("Get<T> casts", "field", r.GetMethods().Single(m => m.Name == "Get" && m.IsGenericMethodDefinition).MakeGenericMethod(typeof(string)).Invoke(null, new object[] { t, "Text" }));
            e = Fails("Get", t, "Broken");
            Check("a getter that throws throws its own exception", e is InvalidOperationException && e.Message == "broken getter", e?.ToString());
            e = Fails("Get", t, "Nope");
            Check("a missing member names type and member", e is MissingMemberException && e.Message == T + ".Nope not found", e?.ToString());
            e = Fails("Get", null, "Text");
            Check("null says so", e is NullReferenceException && e.Message == "target is null", e?.ToString());

            Call("Set", t, "Prop", "set");
            Call("Set", t, "Text", "set too");
            Call("Set", typeof(KitTarget), "Count", 8);
            Check("Set writes properties, fields and statics", t.Prop == "set" && t.Text == "set too" && KitTarget.Count == 8);
            KitTarget.Count = 7;
            e = Fails("Set", t, "ReadOnly", "x");
            Check("a read-only property is refused", e is MissingMemberException && e.Message == T + ".ReadOnly not found or read-only", e?.ToString());
            e = Fails("Set", t, "Broken", "x");
            Check("a setter that throws throws its own exception", e is InvalidOperationException && e.Message == "broken setter", e?.ToString());

            Same("Call picks the overload that fits the arguments", "string x", Call("Call", t, "Echo", new object[] { "x" }));
            Same("by type", "int 3", Call("Call", t, "Echo", new object[] { 3 }));
            Same("null fits a class, not a number", "string null", Call("Call", t, "Echo", new object[] { null }));
            e = Fails("Call", t, "Echo", new object[] { "a", "b" });
            Check("no overload that fits", e is MissingMemberException && e.Message == T + ".Echo with 2 arguments not found", e?.ToString());
            e = Fails("Call", t, "Fail", new object[0]);
            Check("what the method throws comes out as it is", e is InvalidOperationException && e.Message == "the mod failed", e?.ToString());
            Check("generic methods need their types", Fails("Call", typeof(KitTarget), "Make", new object[0]) is MissingMemberException);

            Same("CallGeneric makes the method for the types", "Int32 5", Call("CallGeneric", typeof(KitTarget), "Name", new[] { typeof(int) }, new object[] { 5 }));
            Same("without arguments", 0, Call("CallGeneric", typeof(KitTarget), "Make", new[] { typeof(int) }, null));
            Check("types the method does not allow", Fails("CallGeneric", typeof(KitTarget), "Make", new[] { typeof(string) }, new object[0]) is MissingMemberException);
            Check("a wrong number of types", Fails("CallGeneric", typeof(KitTarget), "Name", new[] { typeof(int), typeof(int) }, new object[] { 5 }) is MissingMemberException);
            Check("non-generic methods are not taken for generic ones", Fails("CallGeneric", t, "Echo", new[] { typeof(int) }, new object[] { 5 }) is MissingMemberException);

            Same("New uses the constructor that fits", "made", ((KitTarget)Call("New", T, new object[] { "made" })).Text);
            Same("private ones too", "private 4", ((KitTarget)Call("New", T, new object[] { 4 })).Text);
            e = Fails("New", T, new object[] { "a", "b" });
            Check("none that fits", e is MissingMemberException && e.Message == T + " has no constructor for 2 arguments", e?.ToString());
            e = Fails("New", T, new object[] { true });
            Check("a constructor that throws throws its own exception", e is InvalidOperationException && e.Message == "broken constructor", e?.ToString());

            var behaviour = new KitBehaviour();
            Check("Alive: something", (bool)Call("Alive", new object()));
            Check("nothing is not alive", !(bool)Call("Alive", new object[] { null }));
            Check("a Unity object is alive", (bool)Call("Alive", behaviour));
            UnityEngine.Object.Destroy(behaviour);
            Check("until it is destroyed", !(bool)Call("Alive", behaviour));

            var nested = new TargetInvocationException(new TargetInvocationException(new InvalidOperationException("inner")));
            Same("Describe names what really went wrong", "InvalidOperationException: inner", Call("Describe", nested));
        }

        static void ConnectFile(Assembly adapter)
        {
            var name = adapter.GetName().Name;
            Section(name + ": Kastrel's connection file");
            var kc = adapter.GetType("Kastrel.Connect.KastrelConnect", true);
            var type = adapter.GetType("Kastrel.Connect.KastrelConnection", true);
            var parse = kc.GetMethod("Parse", BindingFlags.Static | BindingFlags.Public);
            var tryGet = kc.GetMethod("TryGet", new[] { typeof(string), type.MakeByRefType() });
            object Parse(string json) { return parse.Invoke(null, new object[] { json }); }
            object V(object c, string member)
            {
                var f = type.GetField(member);
                return f != null ? f.GetValue(c) : type.GetProperty(member).GetValue(c);
            }
            bool TryGet(string dir, out object found)
            {
                var args = new object[] { dir, null };
                var ok = (bool)tryGet.Invoke(null, args);
                found = args[1];
                return ok;
            }
            bool Refused(string json) { return Parse(json) == null; }

            var good = "{\"protocol\": 1, \"host\": \"127.0.0.1\", \"port\": 38281, \"slot\": \"Player \\\"One\\\" \\u00e9\", \"game\": \"Lethal Company\", \"role\": \"host\"}";
            var c = Parse(good);
            Check("reads a complete file", c != null && (string)V(c, "Host") == "127.0.0.1" && (int)V(c, "Port") == 38281 && (string)V(c, "Game") == "Lethal Company" && (bool)V(c, "IsHost"));
            Same("unescapes strings", "Player \"One\" \u00e9", (string)V(c, "Slot"));
            Same("password is empty when left out", "", (string)V(c, "Password"));
            Same("uri", "ws://127.0.0.1:38281", (string)V(c, "Uri"));
            Check("no real server unless given", (string)V(c, "ServerHost") == "" && (int)V(c, "ServerPort") == 0);

            var server = Parse("{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":1,\"serverHost\":\"archipelago.gg\",\"serverPort\":38281}");
            Check("real server", (string)V(server, "ServerHost") == "archipelago.gg" && (int)V(server, "ServerPort") == 38281);
            Same("a real server without port is dropped", "", (string)V(Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1,\"serverHost\":\"x\",\"serverPort\":0}"), "ServerHost"));
            Same("join role", false, (bool)V(Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1,\"role\":\"join\"}"), "IsHost"));
            Same("every escape", "\"\\/\b\f\n\r\tA", (string)V(Parse("{\"protocol\":1,\"host\":\"h\",\"port\":1,\"slot\":\"\\\"\\\\\\/\\b\\f\\n\\r\\t\\u0041\"}"), "Slot"));
            Check("byte order mark, spaces and unknown values are fine",
                Parse("\uFEFF {\t\"protocol\":1,\r\n\"host\":\"h\",\"port\":1,\"extra\":{\"a\":[1, 2,{\"b\":null}],\"c\":[ ],\"d\":{ }},\"flag\":true,\"off\":false,\"n\":-1.5e3} ") != null);

            Check("newer protocol is refused", Refused(good.Replace("\"protocol\": 1", "\"protocol\": 2")));
            Check("missing protocol is refused", Refused("{\"host\":\"h\",\"port\":1}"));
            Check("missing host is refused", Refused("{\"protocol\":1,\"port\":1}"));
            Check("bad port is refused", Refused("{\"protocol\":1,\"host\":\"h\",\"port\":70000}") && Refused("{\"protocol\":1,\"host\":\"h\",\"port\":0}"));
            Check("fractional port is refused", Refused("{\"protocol\":1,\"host\":\"h\",\"port\":1.5}"));
            Check("a port beyond any number is refused", Refused("{\"protocol\":1,\"host\":\"h\",\"port\":1e20}"));
            Check("port as text is refused", Refused("{\"protocol\":1,\"host\":\"h\",\"port\":\"1\"}"));
            Check("host as a number is refused", Refused("{\"protocol\":1,\"host\":5,\"port\":1}"));
            Check("broken json is refused", Refused("{\"protocol\":1,\"host\":\"h\",\"port\":1"));
            Check("trailing text is refused", Refused("{\"protocol\":1,\"host\":\"h\",\"port\":1} x"));
            Check("an array is refused", Refused("[1]"));
            Check("an empty object is refused", Refused("{}"));
            Check("empty text is refused", Refused("") && Refused(null));
            foreach (var broken in new[]
            {
                "{\"protocol\" 1}", "{\"protocol\":1 \"host\":\"h\"}", "{protocol:1}", "{\"a\":[1 2]}", "{\"a\":-}", "{\"a\":nope}",
                "{\"a\":\"\\x\"}", "{\"a\":\"\\u12\"}", "{\"a\":\"open", "{\"a\":[1,",
            })
                Check("refused: " + broken, Refused(broken));

            // the file is found from anywhere below the profile
            var root = Path.Combine(Path.GetTempPath(), "kastrel-connect-test-" + Guid.NewGuid().ToString("N"));
            var profile = Path.Combine(root, "profile");
            var plugin = Path.Combine(profile, "BepInEx", "plugins", "Author-Mod");
            Directory.CreateDirectory(plugin);
            try
            {
                object found;
                Check("nothing found without the file", !TryGet(plugin, out found) && found == null);
                var file = Path.Combine(profile, (string)kc.GetField("RelativePath").GetValue(null));
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, good);
                Check("found from the plugin folder", TryGet(plugin, out found) && (int)V(found, "Port") == 38281 && (string)V(found, "File") == file);
                Check("found from the profile itself", TryGet(profile, out found));
                Check("not found above the profile", !TryGet(root, out found));
                File.WriteAllText(file, "not json");
                Check("a broken file means not started by Kastrel", !TryGet(plugin, out found) && found == null);
                Check("missing start folder", !TryGet(Path.Combine(root, "nope"), out found) && !TryGet(null, out found) && !TryGet("", out found));
                Check("a start folder no system allows", !TryGet("bad\0path", out found) && found == null);
            }
            finally
            {
                Directory.Delete(root, true);
            }

            // reachable only while something listens
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var live = Parse("{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + port + "}");
            var reachable = type.GetMethod("IsReachable");
            Check("reachable while the proxy listens", (bool)reachable.Invoke(live, new object[] { 1000 }));
            listener.Stop();
            Check("not reachable once it stopped", !(bool)reachable.Invoke(live, new object[] { 1000 }));
            type.GetField("Port").SetValue(live, -1);
            Check("nor at a port that cannot be", !(bool)reachable.Invoke(live, new object[] { 1000 }));
        }
    }
}
