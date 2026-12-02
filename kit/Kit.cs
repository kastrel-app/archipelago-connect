// Helpers shared by the adapters. Compiled into every adapter (internal, so adapters never clash).
//
// Adapters reach the game and the Archipelago mod by name only. They then build without the game's
// or the mod's DLLs, and the check in tools/MemberCheck tells when a mod update renamed something.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace Kastrel.Connect.Kit
{
    /// <summary>Reflection by name: `Ref.Get(Ref.Type("Game.Thing"), "Instance")`.</summary>
    internal static class Ref
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
        static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        /// <summary>A type from any loaded assembly. Throws when there is none.</summary>
        public static Type Type(string fullName)
        {
            Type t;
            if (types.TryGetValue(fullName, out t)) return t;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { t = asm.GetType(fullName, false); }
                catch (Exception) { t = null; }
                if (t != null) return types[fullName] = t;
            }
            throw new MissingMemberException("Type " + fullName + " not found");
        }

        /// <summary>A field or property; <paramref name="target"/> is an object, or a Type for statics.</summary>
        public static object Get(object target, string member)
        {
            var type = TypeOf(target);
            var obj = target is Type ? null : target;
            var p = type.GetProperty(member, All);
            if (p != null) return Unwrap(() => p.GetValue(obj, null));
            var f = type.GetField(member, All);
            if (f != null) return f.GetValue(obj);
            throw new MissingMemberException(type.FullName + "." + member + " not found");
        }

        public static T Get<T>(object target, string member)
        {
            return (T)Get(target, member);
        }

        public static void Set(object target, string member, object value)
        {
            var type = TypeOf(target);
            var obj = target is Type ? null : target;
            var p = type.GetProperty(member, All);
            if (p != null && p.CanWrite) { Unwrap(() => { p.SetValue(obj, value, null); return null; }); return; }
            var f = type.GetField(member, All);
            if (f != null) { f.SetValue(obj, value); return; }
            throw new MissingMemberException(type.FullName + "." + member + " not found or read-only");
        }

        public static object Call(object target, string method, params object[] args)
        {
            return CallGeneric(target, method, null, args);
        }

        /// <summary>Calls a generic method, e.g. `ES3.Load&lt;int&gt;(key, file, 0)`.</summary>
        public static object CallGeneric(object target, string method, Type[] typeArgs, params object[] args)
        {
            var type = TypeOf(target);
            var obj = target is Type ? null : target;
            args = args ?? new object[0];
            foreach (var m in type.GetMethods(All).Where(m => m.Name == method))
            {
                var candidate = m;
                if (typeArgs != null)
                {
                    if (!m.IsGenericMethodDefinition || m.GetGenericArguments().Length != typeArgs.Length) continue;
                    try { candidate = m.MakeGenericMethod(typeArgs); }
                    catch (ArgumentException) { continue; }
                }
                else if (m.IsGenericMethodDefinition) continue;
                if (!Fits(candidate.GetParameters(), args)) continue;
                var c = candidate;
                return Unwrap(() => c.Invoke(obj, args));
            }
            throw new MissingMemberException(type.FullName + "." + method + " with " + args.Length + " arguments not found");
        }

        public static object New(string typeName, params object[] args)
        {
            var type = Type(typeName);
            foreach (var c in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (!Fits(c.GetParameters(), args)) continue;
                var ctor = c;
                return Unwrap(() => ctor.Invoke(args));
            }
            throw new MissingMemberException(typeName + " has no constructor for " + args.Length + " arguments");
        }

        static bool Fits(ParameterInfo[] ps, object[] args)
        {
            if (ps.Length != args.Length) return false;
            for (int i = 0; i < ps.Length; i++)
            {
                var pt = ps[i].ParameterType;
                if (args[i] == null ? pt.IsValueType : !pt.IsInstanceOfType(args[i])) return false;
            }
            return true;
        }

        static Type TypeOf(object target)
        {
            if (target == null) throw new NullReferenceException("target is null");
            return target as Type ?? target.GetType();
        }

        static object Unwrap(Func<object> f)
        {
            try { return f(); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                throw e.InnerException;
            }
        }

        /// <summary>Unity objects compare to null by their own rules; plain `== null` on object misses destroyed ones.</summary>
        public static bool Alive(object o)
        {
            var u = o as UnityEngine.Object;
            // ReferenceEquals: Unity's own != would call a destroyed object null and send it down the other branch
            return !ReferenceEquals(u, null) ? (bool)u : o != null;
        }

        public static string Describe(Exception e)
        {
            while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            return e.GetType().Name + ": " + e.Message;
        }
    }

    /// <summary>Runs an action after a delay once a condition holds, on an object of its own that survives scene changes.</summary>
    internal sealed class Later : MonoBehaviour
    {
        static Later host;

        public static void Run(ManualLogSource log, float delay, float timeout, Func<bool> ready, Action action)
        {
            if (host == null)
            {
                var go = new GameObject("KastrelConnect");
                go.hideFlags = HideFlags.HideAndDontSave;
                DontDestroyOnLoad(go);
                host = go.AddComponent<Later>();
            }
            host.StartCoroutine(Routine(log, delay, timeout, ready, action));
        }

        static IEnumerator Routine(ManualLogSource log, float delay, float timeout, Func<bool> ready, Action action)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            var until = Time.realtimeSinceStartup + timeout;
            string last = null;
            while (true)
            {
                bool ok;
                try { ok = ready(); }
                catch (Exception e) { ok = false; last = Ref.Describe(e); }
                if (ok) break;
                if (Time.realtimeSinceStartup > until)
                {
                    log.LogWarning("Gave up waiting for the game" + (last == null ? "" : " (" + last + ")") + ". Connect in the game as usual.");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            try { action(); }
            catch (Exception e) { log.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual."); }
        }
    }
}
