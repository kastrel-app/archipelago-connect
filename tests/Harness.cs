using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx.Logging;

namespace Kastrel.Connect.Tests
{
    /// <summary>
    /// Marks a stand-in for a type of the game itself or of Unity. The build cannot download the
    /// game, so these, unlike the mod's, are not checked against the real thing.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    public sealed class FromGameAttribute : Attribute
    {
    }

    static class Checks
    {
        public static int Failed;

        public static void Section(string title)
        {
            Console.WriteLine();
            Console.WriteLine("== " + title);
        }

        public static void Check(string name, bool ok, string detail = null)
        {
            Console.WriteLine((ok ? "ok   " : "FAIL ") + name + (ok || detail == null ? "" : "\n     " + detail));
            if (!ok) Failed++;
        }

        public static void Same<T>(string name, T expected, T actual)
        {
            Check(name, EqualityComparer<T>.Default.Equals(expected, actual), "expected " + expected + ", got " + actual);
        }

        public static void Same(string name, IEnumerable<string> expected, IEnumerable<string> actual)
        {
            var e = expected.ToList();
            var a = actual.ToList();
            Check(name, e.SequenceEqual(a), "expected [" + string.Join(" | ", e) + "], got [" + string.Join(" | ", a) + "]");
        }
    }

    /// <summary>What the stand-ins saw the adapter do, in order.</summary>
    static class World
    {
        public static readonly List<string> Calls = new List<string>();

        public static void Log(string what, params object[] args)
        {
            Calls.Add(what + "(" + string.Join(", ", args.Select(a => a == null ? "null" : a.ToString())) + ")");
        }

        /// <summary>A port nothing listens on right now (Kastrel is not running).</summary>
        public static int ClosedPort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            var port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }
    }

    /// <summary>
    /// One adapter outside the game: its compiled code with the connection Kastrel would have
    /// written and a log to read. A Unity object cannot be made without Unity, so the plugin
    /// object is created empty with only its log set, which is all the adapters use of it.
    /// What runs only inside Unity (Awake, the coroutines in Later) is left to the game test.
    /// </summary>
    sealed class AdapterRun
    {
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        readonly Type type;
        public readonly List<string> Log = new List<string>();

        public AdapterRun(Type adapter, string connectionJson)
        {
            type = adapter;
            World.Calls.Clear();
            object connection = null;
            if (connectionJson != null)
            {
                var parse = adapter.Assembly.GetType("Kastrel.Connect.KastrelConnect", true).GetMethod("Parse", Statics);
                connection = parse.Invoke(null, new object[] { connectionJson });
                if (connection == null) throw new ArgumentException("not a valid connection file: " + connectionJson);
            }
            SetStatic("target", connection);
            var plugin = RuntimeHelpers.GetUninitializedObject(adapter);
            var log = new ManualLogSource(adapter.FullName);
            log.LogEvent += (_, e) => Log.Add(e.Level + ": " + e.Data);
            var logger = typeof(BepInEx.BaseUnityPlugin).GetField("<Logger>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException("BaseUnityPlugin has no Logger field");
            logger.SetValue(plugin, log);
            SetStatic("self", plugin);
        }

        /// <summary>A connection file as Kastrel writes it.</summary>
        public static string Connection(int port, string role = "host", string serverHost = null, int serverPort = 0)
        {
            var server = serverHost == null ? "" : ",\"serverHost\":\"" + serverHost + "\",\"serverPort\":" + serverPort;
            return "{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + port + ",\"slot\":\"Mag\",\"password\":\"secret\",\"game\":\"Test\",\"role\":\"" + role + "\"" + server + "}";
        }

        void SetStatic(string name, object value)
        {
            var f = type.GetField(name, Statics) ?? throw new MissingFieldException(type.FullName + "." + name);
            f.SetValue(null, value);
        }

        MethodInfo Method(string name)
        {
            return type.GetMethod(name, Statics) ?? throw new MissingMethodException(type.FullName + "." + name);
        }

        /// <summary>Calls one of the adapter's static methods.</summary>
        public object Call(string method, params object[] args)
        {
            try { return Method(method).Invoke(null, args); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
        }

        /// <summary>
        /// Calls <paramref name="original"/> on <paramref name="instance"/> as it runs with the
        /// adapter's <paramref name="prefix"/> patched in by Harmony. Harmony cannot run here (it
        /// needs Unity's own attributes), so its documented binding is done here instead, strictly:
        /// each prefix parameter is `__instance` or has the name and type of a parameter of the
        /// original, `ref` ones write back, and a prefix returning false skips the original.
        /// A prefix parameter Harmony could not bind fails the test.
        /// </summary>
        public void CallPatched(object instance, string original, string prefix, params object[] args)
        {
            var target = instance.GetType().GetMethod(original, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new MissingMethodException(instance.GetType().FullName + "." + original);
            var originalParams = target.GetParameters();
            var p = Method(prefix);
            var values = new object[p.GetParameters().Length];
            foreach (var pp in p.GetParameters())
            {
                var i = pp.Position;
                if (pp.Name == "__instance")
                {
                    if (!pp.ParameterType.IsAssignableFrom(instance.GetType())) throw new InvalidOperationException(prefix + ": __instance cannot take a " + instance.GetType());
                    values[i] = instance;
                    continue;
                }
                var match = originalParams.FirstOrDefault(o => o.Name == pp.Name)
                    ?? throw new InvalidOperationException("Harmony cannot bind " + prefix + "(" + pp.Name + "): " + target.Name + " has no parameter of that name");
                var wanted = pp.ParameterType.IsByRef ? pp.ParameterType.GetElementType() : pp.ParameterType;
                if (wanted != match.ParameterType) throw new InvalidOperationException("Harmony cannot bind " + prefix + "(" + pp.Name + "): " + wanted + " is not " + match.ParameterType);
                values[i] = args[match.Position];
            }
            object result;
            try { result = p.Invoke(null, values); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
            foreach (var pp in p.GetParameters().Where(x => x.ParameterType.IsByRef))
                args[originalParams.First(o => o.Name == pp.Name).Position] = values[pp.Position];
            if (result is bool run && !run) return;
            try { target.Invoke(instance, args); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
        }

        /// <summary>
        /// The methods the adapter patches, as it names them for Harmony ("Type:Method"), read from
        /// its compiled code. Each has to be found among the loaded types, as Harmony would.
        /// </summary>
        public IEnumerable<string> PatchTargets()
        {
            using var stream = File.OpenRead(type.Assembly.Location);
            using var pe = new PEReader(stream);
            var md = pe.GetMetadataReader();
            var pattern = new Regex(@"^[A-Za-z_][\w.]*:[A-Za-z_]\w*$");
            var found = new List<string>();
            var h = MetadataTokens.UserStringHandle(1);
            while (!h.IsNil)
            {
                var s = md.GetUserString(h);
                if (pattern.IsMatch(s)) found.Add(s);
                h = md.GetNextHandle(h);
            }
            return found.Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
        }

        /// <summary>Whether "Type:Method" names a method of a loaded type (or one of its base types).</summary>
        public static bool Resolves(string target)
        {
            var sep = target.IndexOf(':');
            var typeName = target.Substring(0, sep);
            var method = target.Substring(sep + 1);
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(typeName, false);
                for (; t != null; t = t.BaseType)
                    if (t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Any(m => m.Name == method))
                        return true;
            }
            return false;
        }

        /// <summary>A stand-in in the tests' assembly, loaded so that the adapter's lookups by name find it.</summary>
        public static void Load(Type standIn)
        {
            RuntimeHelpers.RunClassConstructor(standIn.TypeHandle);
        }
    }

    /// <summary>The proxy Kastrel runs: something listening on a local port while the test needs it.</summary>
    sealed class Proxy : IDisposable
    {
        readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        public readonly int Port;

        public Proxy()
        {
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public void Dispose()
        {
            listener.Stop();
        }
    }
}
