// Connects SkulAPMod, the Archipelago mod for Skul: The Hero Slayer, to the multiworld Kastrel set,
// without typing in the mod's connection window. The mod opens that window when the player starts
// the game from the title screen and holds the start back until it is connected. Whenever that
// happens and the mod is not connected, the adapter does what the window's connect button does
// with the data from Kastrel; the mod then lets the start go on by itself. When the connection
// drops, the mod goes back to the title screen, and the next start is connected again.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Skul
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("Jeffdev.SkulAPMod", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Mod = "SkulAPMod.SkulAPMod";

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
            target = c;
            // the mod calls this on every start from the title screen, right before it holds the
            // start back for want of a connection
            var opened = AccessTools.Method(Mod + ":CreateUI");
            if (opened == null)
            {
                Logger.LogWarning("SkulAPMod.CreateUI not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(opened, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Client { get { return Ref.Get(Ref.Type(Mod), "APClient"); } }

        static void After()
        {
            // a moment later, not at once: the mod notes the held back start only after this
            // method, and starts it when the connection is made. Connected before that, the start
            // would go on even when the mod asks for a restart with a new slot.
            Later.Run(self.Logger, 0.5f, 10f, () => Client != null, Connect);
        }

        static void Connect()
        {
            var client = Client;
            // the mod connects on the spot, so there is no state in between
            if ((bool)Ref.Get(client, "IsConnected"))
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
            // The button parses the port field as a number and hands it with the address field, as
            // it is, to the client library. ws:// spelled out: without a scheme the library would try
            // wss first, which Kastrel's proxy does not speak. The library only adds the port to an
            // address that has none, so the whole URI goes through as it is.
            Ref.Call(client, "Connect", target.Uri, target.Port, target.Slot, target.Password);
            // the mod catches its own errors and only shows them in its window
            if (!(bool)Ref.Get(client, "IsConnected"))
                self.Logger.LogWarning("The mod did not connect. Connect in the game as usual.");
        }
    }
}
