// Connects Against the Storm for Archipelago to the multiworld Kastrel set, without typing
// ap.connect into the game's console. That console only opens on the world map and in a
// settlement, and the mod has no hook for the world map opening. So the adapter connects where
// the mod itself first needs the connection:
// - on the world map, when the mod first asks whether a biome is unlocked (the embark screen and
//   the custom game window do that), so recipes and biome keys are there before a settlement is
//   made;
// - shortly after a settlement started or was loaded, where the mod reminds a player without a
//   connection to connect.
// The mod never disconnects on its own. A connection that broke it forgets; the next settlement
// connects again.
using System;
using System.Collections;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.ATS
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("Ryguy9999.ATS.ATSForAP", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Service = "Ryguy9999.ATS.ATSForAP.ArchipelagoService";

        static Adapter self;
        static KastrelConnection target;
        /// <summary>The world map had its try; the next one is when a settlement starts.</summary>
        static bool tried;
        static bool peeking;
        static string remembered;

        void Awake()
        {
            self = this;
            tried = false;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            var biome = AccessTools.Method(Service + ":HasReceivedBiome");
            var settlement = AccessTools.Method(Service + ":EnterGame");
            var connect = AccessTools.Method(Service + ":InitializeAPConnection", new[] { typeof(string), typeof(string), typeof(string) });
            if (biome == null || settlement == null || connect == null)
            {
                Logger.LogWarning("The mod's HasReceivedBiome, EnterGame or InitializeAPConnection not found. Connect in the game as usual.");
                return;
            }
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            harmony.Patch(biome, prefix: new HarmonyMethod(typeof(Adapter), nameof(OnWorldMap)));
            harmony.Patch(settlement, postfix: new HarmonyMethod(typeof(Adapter), nameof(InSettlement)));
            harmony.Patch(connect, prefix: new HarmonyMethod(typeof(Adapter), nameof(Peek)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        /// <summary>The mod's connect command logs through its plugin object.</summary>
        static bool Up()
        {
            return Ref.Alive(Ref.Get(Ref.Type("Ryguy9999.ATS.ATSForAP.Plugin"), "Instance"));
        }

        /// <summary>
        /// Before the mod looks a biome up. In a settlement it only does that while connected, so
        /// without a connection this is the world map. It asks many times; one try is enough.
        /// </summary>
        static void OnWorldMap()
        {
            if (target == null || tried) return;
            tried = true;
            // without a delay this runs right here, so the mod looks the biome up connected
            Later.Run(self.Logger, 0f, 20f, Up, Connect);
        }

        /// <summary>After the mod set a settlement up: a moment later, like a player who follows its reminder to connect.</summary>
        static void InSettlement()
        {
            if (target == null) return;
            tried = false;
            Later.Run(self.Logger, 1f, 20f, Up, Connect);
        }

        /// <summary>
        /// The slot the game profile remembers, "" for none, null if that cannot be seen. The mod
        /// keeps it where only its ap.c command reads it, so that command is run up to the point
        /// where it would connect, and stopped there.
        /// </summary>
        static string Remembered(Type mod)
        {
            remembered = null;
            peeking = true;
            try { Ref.Call(mod, "InitializeAPConnectionShortcut"); }
            catch (Exception) { }
            finally { peeking = false; }
            return remembered;
        }

        static bool Peek(string player)
        {
            if (!peeking) return true;
            remembered = player ?? "";
            return false;
        }

        static void Connect()
        {
            var mod = Ref.Type(Service);
            if (Ref.Get(mod, "session") != null)
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            // ap.connect refuses a game profile that remembers another address or slot. The
            // address is always Kastrel's proxy here, so only the slot counts
            var slot = Remembered(mod);
            if (!string.IsNullOrEmpty(slot) && slot != target.Slot)
            {
                self.Logger.LogWarning("This game profile belongs to the slot " + slot + ", not " + target.Slot + ". Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // What ap.connect calls after its check (ap.connectForce), or ap.connect itself if
            // the remembered slot could not be seen. ws:// spelled out: the mod hands the address
            // to the client library as it is, and without a scheme that would try wss first,
            // which Kastrel's proxy does not speak
            var command = (IEnumerator)Ref.Call(mod, slot == null ? "AttemptInitializeAPConnection" : "InitializeAPConnection", target.Uri, target.Slot, target.Password);
            try
            {
                // a console command in steps: nothing happens until it is run to its end
                while (command.MoveNext()) { }
            }
            catch (Exception)
            {
                // a login that failed leaves its session behind, which the mod would take for a connection
                Ref.Call(mod, "DisconnectFromGame");
                throw;
            }
            if (Ref.Get(mod, "session") == null)
                self.Logger.LogWarning("The mod refused: this game profile remembers another address or slot. Connect in the game as usual.");
        }
    }
}
