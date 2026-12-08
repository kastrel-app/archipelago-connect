// Every frame, for the adapters of IL2CPP games. Compiled into every adapter of the kit
// bepinex-il2cpp (internal, so adapters never clash).
using System;
using BepInEx.Logging;
using HarmonyLib;

namespace Kastrel.Connect.Kit
{
    /// <summary>
    /// Drives a <see cref="Later"/> from a method of the mod that runs every frame on the game's main
    /// thread, such as the Update of one of its MonoBehaviours. An IL2CPP plugin cannot have a
    /// MonoBehaviour of its own without the game's interop assemblies, so the adapter borrows one of
    /// the mod's: a postfix on it ticks the Later. Hook it in Load, before the first frame.
    /// </summary>
    internal static class Frame
    {
        static Later later;

        /// <summary>
        /// Puts a postfix on <paramref name="method"/> ("Namespace.Type:Method") and returns the Later it
        /// ticks. Null, with an error in the log, when the mod has no such method or it cannot be patched.
        /// </summary>
        public static Later Hook(Harmony harmony, ManualLogSource log, string method)
        {
            try
            {
                var target = AccessTools.Method(method);
                if (target == null)
                {
                    log.LogError(method + " not found. Connect in the game as usual.");
                    return null;
                }
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(Frame), nameof(Tick)));
            }
            catch (Exception e)
            {
                log.LogError("Could not hook " + method + ": " + Ref.Describe(e) + ". Connect in the game as usual.");
                return null;
            }
            return later = new Later(s => log.LogWarning(s), s => log.LogError(s));
        }

        static void Tick()
        {
            if (later != null) later.Tick();
        }
    }
}
