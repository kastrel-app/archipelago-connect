using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace Kastrel.Connect.Tests
{
    /// <summary>
    /// One adapter started the way BepInEx 6 starts it in an IL2CPP game: Kastrel's connection file
    /// in the profile (or none), then the plugin's Load. Harmony is the real one, so the patches it
    /// installs run when a test calls the stand-in's method. The plugin object is made the way
    /// BasePlugin's constructor would leave it, without the loader that constructor needs: its log
    /// and its config, which is all a plugin has of BasePlugin.
    /// </summary>
    sealed class AdapterRun
    {
        readonly string id;
        public readonly List<string> Log = new List<string>();

        /// <summary>The profile the adapter sits in, as far as it looks: the tests' own folder.</summary>
        static string State { get { return Path.Combine(AppContext.BaseDirectory, "_state"); } }

        /// <summary>Where the plugins' config files go, as BepInEx/config in the game.</summary>
        static string Config { get { return Path.Combine(AppContext.BaseDirectory, "config"); } }

        /// <param name="first">What BepInEx loads before the adapter, which depends on it: the mod.</param>
        public AdapterRun(Type adapter, string connectionJson, Action first = null)
        {
            id = adapter.GetCustomAttribute<BepInPlugin>().GUID;
            Stop();

            // a new game: nothing patched, no time passed, nothing of an earlier start in the adapter
            World.Calls.Clear();
            World.Broken = null;
            Frames.Reset();
            Fresh(adapter);
            Frames.Drive(adapter.Assembly);

            if (connectionJson != null)
            {
                var file = Path.Combine(State, "kastrel-local", "archipelago-connect.json");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, connectionJson);
            }

            if (first != null) first();
            Plugin(adapter, Log).Load();
        }

        /// <summary>
        /// A plugin as the chain loader makes it, with its log (into <paramref name="log"/> if given)
        /// and its config file. For the adapter, and for the stand-in of a mod's plugin.
        /// </summary>
        public static BasePlugin Plugin(Type type, List<string> log = null)
        {
            var plugin = (BasePlugin)RuntimeHelpers.GetUninitializedObject(type);
            var source = new ManualLogSource(type.FullName);
            if (log != null) source.LogEvent += (_, e) => log.Add(e.Level + ": " + e.Data);
            var guid = type.GetCustomAttribute<BepInPlugin>()?.GUID ?? type.FullName;
            Set(plugin, "<Log>k__BackingField", source);
            Set(plugin, "<Config>k__BackingField", new ConfigFile(Path.Combine(Config, guid + ".cfg"), false));
            return plugin;
        }

        /// <summary>A type as in a new game: its static fields at their defaults (for the adapter, and for a stand-in that keeps statics).</summary>
        public static void Fresh(Type type)
        {
            foreach (var f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(f => !f.IsInitOnly && !f.IsLiteral))
                f.SetValue(null, null);
        }

        public static T Plugin<T>() where T : BasePlugin
        {
            return (T)Plugin(typeof(T));
        }

        static void Set(BasePlugin plugin, string field, object value)
        {
            var f = typeof(BasePlugin).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException("BasePlugin has no " + field);
            f.SetValue(plugin, value);
        }

        /// <summary>A config file of the plugin with that GUID as BepInEx keeps it, or null when none was saved.</summary>
        public static string ConfigText(string guid)
        {
            var file = Path.Combine(Config, guid + ".cfg");
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }

        /// <summary>Writes the config file of the plugin with that GUID, as a game started before left it.</summary>
        public static void SaveConfig(string guid, string text)
        {
            Directory.CreateDirectory(Config);
            File.WriteAllText(Path.Combine(Config, guid + ".cfg"), text);
        }

        /// <summary>The game ended: the patches go, and Kastrel's file and the config files with them.</summary>
        public static void Stop()
        {
            foreach (var owner in Harmony.GetAllPatchedMethods().ToList().SelectMany(m => Harmony.GetPatchInfo(m).Owners).Distinct().ToList())
                Harmony.UnpatchID(owner);
            if (Directory.Exists(State)) Directory.Delete(State, true);
            if (Directory.Exists(Config)) Directory.Delete(Config, true);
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
                        p.info.Prefixes.Select(x => "prefix " + x.PatchMethod.DeclaringType.Name + "." + x.PatchMethod.Name)
                            .Concat(p.info.Postfixes.Select(x => "postfix " + x.PatchMethod.DeclaringType.Name + "." + x.PatchMethod.Name))))
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToList();
            }
        }
    }

    /// <summary>
    /// Time in the game. The kit has no clock of Unity's: its Later asks Later.Now, which the tests
    /// set to <see cref="Now"/> here for every adapter they start, and it runs when the adapter's
    /// hooked method of the mod runs. Play lets time pass frame by frame and calls that method once
    /// a frame, the way the game would.
    /// </summary>
    static class Frames
    {
        /// <summary>Seconds per frame: 16 frames a second, a step that adds up without rounding.</summary>
        public const double Step = 1.0 / 16;
        static int frame;

        /// <summary>The time of the next frame.</summary>
        public static double Now { get { return frame * Step; } }

        public static void Reset()
        {
            frame = 0;
        }

        /// <summary>Points the Later of <paramref name="adapter"/>'s kit at this clock.</summary>
        public static void Drive(Assembly adapter)
        {
            adapter.GetType("Kastrel.Connect.Kit.Later", true).GetField("Now", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, (Func<double>)(() => Now));
        }

        /// <summary>
        /// A frame now, then one every <see cref="Step"/> until <paramref name="seconds"/> passed
        /// (Play(0) is one frame); each calls <paramref name="update"/>, the hooked method of the mod.
        /// </summary>
        public static void Play(double seconds, Action update)
        {
            var last = frame + (int)Math.Round(seconds / Step);
            for (; frame <= last; frame++) update();
        }
    }
}
