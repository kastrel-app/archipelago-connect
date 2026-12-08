using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MelonLoader;

namespace Kastrel.Connect.Tests
{
    /// <summary>
    /// One adapter of the MelonLoader kits started the way MelonLoader starts it in a new game:
    /// Kastrel's connection file in the profile (or none), then the melon made with its
    /// constructor, its log and Harmony set (MelonBase.Register), and the callbacks in MelonLoader's
    /// order. The mod's melon, when a test gives one, comes first in every callback, as the
    /// adapter's MelonAdditionalDependencies makes it. MelonLoader is the stand-in in
    /// tests/melonloader, Harmony the real one. Time passes with <see cref="Play"/>: frame by frame
    /// on the adapter's own clock (Later.Now), calling OnUpdate.
    /// </summary>
    sealed class MelonRun
    {
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>A frame is 1/20 s here, as in the stand-in Unity.</summary>
        const double Frame = 0.05;

        /// <summary>The adapters' own clocks, to put back when a run ends.</summary>
        static readonly Dictionary<FieldInfo, object> clocks = new Dictionary<FieldInfo, object>();

        readonly MelonMod adapter, mod;
        readonly string id;
        double now;

        /// <summary>What the adapter logged, as "Msg: text", "Warning: text", "Error: text".</summary>
        public List<string> Log { get { return Lines(adapter); } }

        /// <summary>The profile the adapter sits in, as far as it looks: the tests' own folder.</summary>
        static string State { get { return Path.Combine(AppContext.BaseDirectory, "_state"); } }

        /// <param name="adapterType">The adapter's melon.</param>
        /// <param name="connectionJson">Kastrel's file, or null for a game Kastrel did not start.</param>
        /// <param name="mod">The mod's melon (its stand-in), or null when the test does not need it.</param>
        public MelonRun(Type adapterType, string connectionJson, MelonMod mod = null)
        {
            Stop();
            World.Calls.Clear();
            World.Broken = null;
            // a new game: nothing of an earlier start in the adapter
            foreach (var f in adapterType.GetFields(Statics).Where(f => !f.IsLiteral && !f.IsInitOnly))
                f.SetValue(null, f.FieldType.IsValueType ? Activator.CreateInstance(f.FieldType) : null);

            if (connectionJson != null)
            {
                var file = Path.Combine(State, "kastrel-local", "archipelago-connect.json");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, connectionJson);
            }

            // MelonLoader only loads an assembly that names its melon, and makes that with its constructor
            var info = adapterType.Assembly.GetCustomAttribute<MelonInfoAttribute>()
                ?? throw new InvalidOperationException(adapterType.Assembly.GetName().Name + " has no MelonInfo");
            if (info.SystemType != adapterType) throw new InvalidOperationException("MelonInfo names " + info.SystemType + ", not " + adapterType);
            id = adapterType.Assembly.FullName + ":" + info.Name;
            var clock = adapterType.Assembly.GetType("Kastrel.Connect.Kit.Later", true).GetField("Now", Statics);
            if (!clocks.ContainsKey(clock)) clocks[clock] = clock.GetValue(null);
            clock.SetValue(null, (Func<double>)(() => now));

            this.mod = mod;
            if (mod != null) Register(mod, mod.GetType().FullName);
            adapter = (MelonMod)Activator.CreateInstance(adapterType);
            Register(adapter, id);
            if (adapterType.Assembly.GetCustomAttribute<HarmonyDontPatchAllAttribute>() == null) adapter.HarmonyInstance.PatchAll(adapterType.Assembly);

            // Register: each melon's early start; then the game starts; then Unity's first Start
            Each(m => m.OnEarlyInitializeMelon());
            Each(m => m.OnInitializeMelon());
            Each(m => m.OnLateInitializeMelon());
        }

        static void Register(MelonMod melon, string harmonyId)
        {
            typeof(MelonBase).GetProperty(nameof(MelonBase.LoggerInstance)).SetValue(melon, new MelonLogger.Instance(melon.GetType().Name));
            typeof(MelonBase).GetProperty(nameof(MelonBase.HarmonyInstance)).SetValue(melon, new Harmony(harmonyId));
        }

        static List<string> Lines(MelonBase melon)
        {
            return melon.LoggerInstance.Lines;
        }

        void Each(Action<MelonMod> callback)
        {
            if (mod != null) callback(mod);
            callback(adapter);
        }

        /// <summary>A scene was loaded, then initialized, as MelonLoader reports it to every melon.</summary>
        public void Scene(string name, int buildIndex = 1)
        {
            Each(m => m.OnSceneWasLoaded(buildIndex, name));
            Each(m => m.OnSceneWasInitialized(buildIndex, name));
        }

        /// <summary>Lets <paramref name="seconds"/> pass, frame by frame.</summary>
        public void Play(double seconds)
        {
            var end = now + seconds - 1e-9;
            while (now < end)
            {
                now += Frame;
                Each(m => m.OnUpdate());
            }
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
                        p.info.Prefixes.Where(x => x.owner == id).Select(x => "prefix " + x.PatchMethod.Name)
                            .Concat(p.info.Postfixes.Where(x => x.owner == id).Select(x => "postfix " + x.PatchMethod.Name))))
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToList();
            }
        }

        /// <summary>The game ended: the patches go, Kastrel's file with them, and the adapters get their own clocks back.</summary>
        public static void Stop()
        {
            AdapterRun.Stop();
            foreach (var c in clocks) c.Key.SetValue(null, c.Value);
        }
    }
}
