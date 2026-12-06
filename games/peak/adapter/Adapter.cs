// Connects PEAKPELAGO, the Archipelago mod for PEAK, to the multiworld Kastrel set, without the
// mod's page in the pause menu. Whenever the main menu opens and the mod is neither connected nor
// connecting, it does what that page's connect button does with the data from Kastrel. The mod
// itself disconnects when the player quits to the main menu, so the next lobby is connected again
// from there.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.PEAK
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.mickemoose.peak.ap", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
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
            if (!c.IsHost)
            {
                Logger.LogInfo("Joining another player's game. The host connects to the multiworld.");
                return;
            }
            target = c;
            var start = AccessTools.Method("MainMenu:Start");
            if (start == null)
            {
                Logger.LogWarning("MainMenu.Start not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(start, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Plugin { get { return Ref.Get(Ref.Type("Peak.AP.PeakArchipelagoPlugin"), "_instance"); } }

        static void After()
        {
            if (target == null) return;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Alive(Plugin), Connect);
        }

        static void Connect()
        {
            var plugin = Plugin;
            if ((string)Ref.Get(plugin, "Status") == "Connected" || (bool)Ref.Get(plugin, "_isConnecting"))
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
            // ws:// spelled out: the mod passes an address with a colon on as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak
            Ref.Call(plugin, "SetConnectionDetails", target.Uri, target.Port.ToString(), target.Slot, target.Password);
            Ref.Call(plugin, "Connect");
        }
    }
}
