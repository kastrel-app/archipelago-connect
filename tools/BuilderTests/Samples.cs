// Types for the Builder's readers to read: every shape a member signature can take.
#pragma warning disable CS0067, CS0169, CS0414, CS0649
using System;
using System.Collections.Generic;

namespace Sample
{
    [AttributeUsage(AttributeTargets.All)]
    public sealed class FromGameAttribute : Attribute
    {
    }

    public class Base
    {
        public int BaseField;
        public static string StaticProp { get; set; }
    }

    public unsafe class Derived : Base
    {
        public Derived() { }
        public Derived(int x) { }
        public void M() { }
        public static string Take(int[] a, int[,] b, ref string c, List<string> d, int* e, delegate*<int, void> f, Dictionary<int, int>.Enumerator g) { return ""; }
        public static T Id<T>(T x) { return x; }
        public int P { get { return 1; } }
        public int WriteOnly { set { } }
        public int PrivateGet { private get; set; }
        public event Action E;
        public volatile int V;
        int hidden;
        internal void Internal() { }

        public class Inner
        {
        }
    }

    public class Box<T>
    {
        public T Value;
    }

    public class Listy : List<int>
    {
    }

    public class Singleton<T>
    {
        public static T Instance;
    }

    public class Manager : Singleton<Manager>
    {
    }

    [FromGame]
    public class Game
    {
        public void Play() { }
    }

    [Obsolete("only here to be read")]
    public class Old
    {
    }

    class Hidden
    {
        public void Seen() { }
    }
}

namespace RepoAP
{
    /// <summary>Not like the stand-in in tests/repo: the build has to notice.</summary>
    public class Plugin
    {
        public static int connection;
    }
}
