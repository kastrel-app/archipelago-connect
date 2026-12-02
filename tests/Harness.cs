using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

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

        /// <summary>What <paramref name="action"/> threw, or null.</summary>
        public static Exception Thrown(Action action)
        {
            try { action(); return null; }
            catch (TargetInvocationException e) when (e.InnerException != null) { return e.InnerException; }
            catch (Exception e) { return e; }
        }
    }

    /// <summary>What the stand-ins saw the adapter do, in order, and how the game misbehaves.</summary>
    static class World
    {
        public static readonly List<string> Calls = new List<string>();

        /// <summary>The name of a stand-in member that throws when used, as a broken game or mod would.</summary>
        public static string Broken;

        /// <summary>Where a stand-in keeps a value without a field of its own, which the real type would not have.</summary>
        public static class Static<T>
        {
            public static T Value;
        }

        public static void Log(string what, params object[] args)
        {
            Calls.Add(what + "(" + string.Join(", ", args.Select(a => a == null ? "null" : a.ToString())) + ")");
        }

        /// <summary>Called by a stand-in member: throws when the test broke that member.</summary>
        public static void Use(string member)
        {
            if (Broken == member) throw new InvalidOperationException(member + " is broken");
        }

        /// <summary>Calls a game method the way Unity does, whether public or not (e.g. a MonoBehaviour's Start).</summary>
        public static void Unity(object instance, string method)
        {
            var m = instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new MissingMethodException(instance.GetType().FullName + "." + method);
            try { m.Invoke(instance, null); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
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
    /// One adapter started the way BepInEx starts it in a new game: Kastrel's connection file in
    /// the profile (or none), then the plugin's Awake. Harmony is the real one, so the patches it
    /// installs run when a test calls the stand-in's method. Unity is the stand-in in tests/unity:
    /// UnityPlayer.Play lets time pass, which runs what the adapter waits for. A Unity object
    /// cannot be made without Unity, so the plugin object is created empty with only its log set,
    /// which is all the adapters use of it.
    /// </summary>
    sealed class AdapterRun
    {
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        readonly Type type;
        readonly string id;
        public readonly List<string> Log = new List<string>();

        /// <summary>The profile the adapter sits in, as far as it looks: the tests' own folder.</summary>
        static string State { get { return Path.Combine(AppContext.BaseDirectory, "_state"); } }

        public AdapterRun(Type adapter, string connectionJson)
        {
            type = adapter;
            id = adapter.GetCustomAttribute<BepInPlugin>().GUID;
            Stop();

            // a new game: nothing patched, no objects, nothing of an earlier start in the adapter
            World.Calls.Clear();
            World.Broken = null;
            UnityPlayer.Reset();
            SetStatic("target", null);
            SetStatic("self", null);

            if (connectionJson != null)
            {
                var file = Path.Combine(State, "kastrel-local", "archipelago-connect.json");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, connectionJson);
            }

            var plugin = RuntimeHelpers.GetUninitializedObject(adapter);
            var log = new ManualLogSource(adapter.FullName);
            log.LogEvent += (_, e) => Log.Add(e.Level + ": " + e.Data);
            var logger = typeof(BaseUnityPlugin).GetField("<Logger>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException("BaseUnityPlugin has no Logger field");
            logger.SetValue(plugin, log);
            World.Unity(plugin, "Awake");
        }

        /// <summary>The game ended: the patches go, and Kastrel's file with them.</summary>
        public static void Stop()
        {
            foreach (var owner in Harmony.GetAllPatchedMethods().ToList().SelectMany(m => Harmony.GetPatchInfo(m).Owners).Distinct().ToList())
                Harmony.UnpatchID(owner);
            if (Directory.Exists(State)) Directory.Delete(State, true);
        }

        /// <summary>A connection file as Kastrel writes it.</summary>
        public static string Connection(int port, string role = "host", string serverHost = null, int serverPort = 0)
        {
            var server = serverHost == null ? "" : ",\"serverHost\":\"" + serverHost + "\",\"serverPort\":" + serverPort;
            return "{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + port + ",\"slot\":\"Mag\",\"password\":\"secret\",\"game\":\"Test\",\"role\":\"" + role + "\"" + server + "}";
        }

        /// <summary>The methods the adapter patched, as "Type:Method", with what it put on them.</summary>
        public IEnumerable<string> Patched
        {
            get
            {
                return Harmony.GetAllPatchedMethods()
                    .Select(m => (m, info: Harmony.GetPatchInfo(m)))
                    .Where(p => p.info.Owners.Contains(id))
                    .Select(p => p.m.DeclaringType.FullName + ":" + p.m.Name + " " + string.Join(", ",
                        p.info.Prefixes.Select(x => "prefix " + x.PatchMethod.Name).Concat(p.info.Postfixes.Select(x => "postfix " + x.PatchMethod.Name))))
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToList();
            }
        }

        void SetStatic(string name, object value)
        {
            var f = type.GetField(name, Statics) ?? throw new MissingFieldException(type.FullName + "." + name);
            f.SetValue(null, value);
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
