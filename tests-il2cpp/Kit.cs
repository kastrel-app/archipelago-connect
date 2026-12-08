// What every adapter of this kit carries along besides Ref, Later and the reader of Kastrel's file
// (tests/shared/Kit.cs): the frame hook (kits/bepinex-il2cpp/Frame.cs). Each adapter has its own
// internal copy, so each copy is checked. And this program's stand-ins as the build reads them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using Kastrel.Connect.Build;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the frame checks hook, the way an adapter hooks a method of the mod.</summary>
    public class FrameTarget
    {
        public int Frames;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Update() { Frames++; }
    }

    static class FrameChecks
    {
        public static void Hook(Assembly adapter)
        {
            var name = adapter.GetName().Name;
            Section(name + ": every frame");
            var frame = adapter.GetType("Kastrel.Connect.Kit.Frame", true);
            var laterType = adapter.GetType("Kastrel.Connect.Kit.Later", true);
            var harmony = new Harmony("kastrel.tests.frame." + name);
            var log = new List<string>();
            var source = new ManualLogSource("frame");
            source.LogEvent += (_, e) => log.Add(e.Level + ": " + e.Data);
            object Hook(string method) { return frame.GetMethod("Hook", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, new object[] { harmony, source, method }); }
            void Run(object later, double delay, Action action) { laterType.GetMethod("Run").Invoke(later, new object[] { delay, 5.0, (Func<bool>)(() => true), action }); }
            var update = typeof(FrameTarget).GetMethod(nameof(FrameTarget.Update));
            var target = new FrameTarget();
            Frames.Reset();
            Frames.Drive(adapter);
            try
            {
                var later = Hook("Kastrel.Connect.Tests.FrameTarget:Update");
                Check("Hook returns a Later", later != null && later.GetType() == laterType && log.Count == 0, string.Join(" | ", log));
                Same("and puts a postfix on the method", new[] { "Frame.Tick" },
                    Harmony.GetPatchInfo(update).Postfixes.Where(p => p.owner == harmony.Id).Select(p => p.PatchMethod.DeclaringType.Name + "." + p.PatchMethod.Name));
                int ran = 0, during = 0;
                Run(later, 1, () => { ran++; during = target.Frames; });
                Frames.Play(0.5, target.Update);
                Check("every call of the method is a frame of the Later", ran == 0 && target.Frames == 9, "ran " + ran + ", frames " + target.Frames);
                Frames.Play(0.5, target.Update);
                Check("which runs what waits, after the method itself", ran == 1 && during == 17, "ran " + ran + " at frame " + during);

                foreach (var (method, says) in new[]
                {
                    ("Kastrel.Connect.Tests.FrameTarget:Nope", "Error: Kastrel.Connect.Tests.FrameTarget:Nope not found. Connect in the game as usual."),
                    ("No.Such.Type:Update", "Error: No.Such.Type:Update not found. Connect in the game as usual."),
                    // what Harmony cannot even look up throws, and is caught the same way
                    ("no method", "Error: Could not hook no method: ArgumentException: "),
                })
                {
                    log.Clear();
                    object got = null;
                    var e = Thrown(() => got = Hook(method));
                    Check("nothing to hook (" + method + "): null and an error in the log, never an exception",
                        e == null && got == null && log.Count == 1 && log[0].StartsWith(says, StringComparison.Ordinal) && log[0].EndsWith(". Connect in the game as usual.", StringComparison.Ordinal),
                        e?.ToString() ?? string.Join(" | ", log));
                }
                Same("none of them is patched", new[] { "Kastrel.Connect.Tests.FrameTarget.Update" },
                    harmony.GetPatchedMethods().Select(m => m.DeclaringType.FullName + "." + m.Name));

                ran = 0;
                Run(later, 0, () => ran++);
                Frames.Play(0, target.Update);
                Same("and the Later of the hook that worked still runs", 1, ran);
            }
            finally
            {
                harmony.UnpatchSelf();
            }
        }
    }

    /// <summary>This program's stand-ins as the build reads them (tools/Builder/Signatures.cs).</summary>
    static class StandInChecks
    {
        public static void All()
        {
            Section("the stand-ins as the build reads them");
            var all = Signatures.Read(new[] { typeof(StandInChecks).Assembly.Location });
            var unity = all.Types.Values.Where(t => t.Name.StartsWith("UnityEngine.", StringComparison.Ordinal)).ToList();
            Check("Unity's types are the game's", unity.Count >= 4 && unity.All(t => t.FromGame), string.Join(", ", unity.Where(t => !t.FromGame).Select(t => t.Name)));

            bool Injected(Signatures.TypeInfo t)
            {
                for (var b = t.Base; b != null; b = all.Types.TryGetValue(b, out var info) ? info.Base : null)
                    if (b == "UnityEngine.MonoBehaviour") return true;
                return false;
            }
            var mods = all.Types.Values.Where(t => Signatures.IsStandIn(t) && !t.FromGame).ToList();
            var injected = mods.Where(Injected).ToList();
            Same("a mod's MonoBehaviour keeps the constructor taking the native pointer, which the build compares with the mod's", new string[0],
                injected.Where(t => !t.Members.Any(m => m.StartsWith("method System.Void .ctor(System.IntPtr ", StringComparison.Ordinal))).Select(t => t.Name));
        }
    }
}
