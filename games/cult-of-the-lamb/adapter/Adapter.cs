// Connects the Archipelago mod for Cult of the Lamb to the multiworld Kastrel set, without the
// mod's panel in the pause menu. The mod only connects with a save loaded, and it closes its
// session whenever the main menu opens. So from the start of the game, and again after every
// return to the main menu, the adapter waits for a loaded save and then does what the panel's
// connect button does with the data from Kastrel. The panel's fields get the same data, so its
// own buttons lead to Kastrel too ("Connect anyway" on a save the mod asks about).
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;
using UnityEngine;

namespace Kastrel.Connect.CultOfTheLamb
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("io.github.iancichy.archipelago-cultofthelamb", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        static bool waiting;
        static float since;

        void Awake()
        {
            self = this;
            waiting = false;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            // the mod's own callback for the main menu, where it closes its session
            var menu = AccessTools.Method("Archipelago.CultOfTheLamb.Patches.MenuDisconnectPatch:Postfix");
            if (menu == null)
                Logger.LogWarning("MenuDisconnectPatch.Postfix not found. After a return to the main menu, connect in the game as usual.");
            else
                new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(menu, postfix: new HarmonyMethod(typeof(Adapter), nameof(Wait)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
            Wait();
        }

        static object Plugin { get { return Ref.Get(Ref.Type("Archipelago.CultOfTheLamb.ArchipelagoPlugin"), "Instance"); } }

        /// <summary>The mod's client, or null while the mod is not up.</summary>
        static object Client
        {
            get
            {
                var plugin = Plugin;
                return plugin == null ? null : Ref.Get(plugin, "Client");
            }
        }

        static void Wait()
        {
            if (target == null || waiting) return;
            waiting = true;
            since = -1f;
            // no end to this wait: the player may stay in the main menu as long as they like
            Later.Run(self.Logger, 0f, float.PositiveInfinity, Ready, Connect);
        }

        /// <summary>
        /// A save has been loaded for two seconds, by the mod's own test: without one the mod
        /// closes a session right after the login. The two seconds let the scene finish loading.
        /// </summary>
        static bool Ready()
        {
            if (Client == null || !(bool)Ref.Get(Ref.Type("Archipelago.CultOfTheLamb.SaveSlot"), "IsLoaded"))
            {
                since = -1f;
                return false;
            }
            if (since < 0f) since = Time.realtimeSinceStartup;
            return Time.realtimeSinceStartup - since >= 2f;
        }

        static void Connect()
        {
            waiting = false;
            var client = Client;
            if ((bool)Ref.Get(client, "IsConnected") || (bool)Ref.Get(client, "Connecting"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // ws:// spelled out, and no port in it: the mod joins server and port with a colon and
            // hands that to the client, which without a scheme would try wss first, and Kastrel's
            // proxy does not speak that
            var server = "ws://" + target.Host;
            // what the player would have typed: the panel shows it, and its own buttons connect with it
            var panel = Ref.Get(Plugin, "connectPanel");
            Ref.Set(panel, "server", server);
            Ref.Set(panel, "port", target.Port.ToString());
            Ref.Set(panel, "slot", target.Slot);
            Ref.Set(panel, "password", target.Password);
            Ref.Call(Ref.Type("Archipelago.CultOfTheLamb.Console.ArchipelagoConsoleCommand"), "Connect", server, target.Port, target.Slot, target.Password);
        }
    }
}
