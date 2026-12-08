// Connects WOLAP, the Archipelago mod for West of Loathing, to the multiworld Kastrel set, without
// typing in the mod's Archipelago Settings box on the title screen. When the mod has built that box,
// and whenever it shows it again on the title screen while not connected, the adapter does what the
// box's Connect button does with the data from Kastrel, unless the mod is connected or connecting.
// The mod drops the connection on purpose when a save without Archipelago is loaded; back on the
// title screen it is connected again. A player who pressed Disconnect stays disconnected.
using System.Collections;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;
using UnityEngine;

namespace Kastrel.Connect.WestOfLoathing
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("lucasvdm.westofloathing.aprandomizer", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Ui = "WOLAP.UIManager";

        static Adapter self;
        static KastrelConnection target;

        void Awake()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            // single-player: every game connects, whatever the role says
            target = c;
            var built = AccessTools.Method(Ui + ":CreateAPConnectionBox");
            var shown = AccessTools.Method(Ui + ":EnableEditingAPSettings");
            if (built == null || shown == null)
            {
                Logger.LogWarning("UIManager.CreateAPConnectionBox or EnableEditingAPSettings not found. Connect in the game as usual.");
                return;
            }
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            // the mod builds the box once, on the title screen, when its assets are loaded
            harmony.Patch(built, postfix: new HarmonyMethod(typeof(Adapter), nameof(Built)));
            // and calls this when the box comes back on the title screen while not connected,
            // and after its own Disconnect button
            harmony.Patch(shown, postfix: new HarmonyMethod(typeof(Adapter), nameof(Shown)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Plugin { get { return Ref.Type("WOLAP.WolapPlugin"); } }

        static void Built()
        {
            if (target == null) return;
            Later.Run(self.Logger, 0.5f, 20f, () => Ref.Get(Plugin, "Archipelago") != null && Ref.Alive(Ref.Get(Plugin, "UIManager")), Connect);
        }

        static void Shown()
        {
            if (target == null) return;
            // the Disconnect button calls this while its routine runs: the player wants to be disconnected
            if ((bool)Ref.Get(Ref.Type(Ui), "ConnectionInProgress")) return;
            Built();
        }

        static void Connect()
        {
            var client = Ref.Get(Plugin, "Archipelago");
            if ((bool)Ref.Get(client, "IsConnected") || (bool)Ref.Get(Ref.Type(Ui), "ConnectionInProgress"))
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
            // What the Connect button does, without its input fields (it only reads them): the mod
            // hands the host text and the port as a number to the client library as they are.
            // ws:// spelled out: without a scheme the library would try wss first, which Kastrel's
            // proxy does not speak. It only adds the port to an address that has none.
            Ref.Call(client, "CreateSession", target.Uri, target.Port);
            var ui = (MonoBehaviour)Ref.Get(Plugin, "UIManager");
            ui.StartCoroutine((IEnumerator)Ref.Call(ui, "ConnectRoutine", target.Slot, target.Password));
        }
    }
}
