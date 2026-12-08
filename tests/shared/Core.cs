// What every test program uses, whatever the loader: the checks, what the stand-ins record, and a
// local port that listens. tests/ compiles this folder; the other test programs link it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;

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
