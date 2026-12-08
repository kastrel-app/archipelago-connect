// Connects the Archipelago mod for Risk of Rain 2 to the multiworld Kastrel set, without the
// connect panel in the lobby. The mod builds that panel only for the host of a lobby and in
// single player. Whenever it did and the mod is not connected, the adapter does what the panel's
// "Connect To AP" button does with the data from Kastrel. The mod itself disconnects when a run
// ends, so the next lobby is connected again from there.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.RiskOfRain2
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.Ijwu.Archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            var button = AccessTools.Method("Archipelago.RiskOfRain2.UI.ArchipelagoConnectButtonController:CreateButton");
            if (button == null)
            {
                Logger.LogWarning("ArchipelagoConnectButtonController.CreateButton not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(button, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static System.Type Mod { get { return Ref.Type("Archipelago.RiskOfRain2.ArchipelagoPlugin"); } }

        static object Client { get { return Ref.Get(Ref.Get(Mod, "Instance"), "AP"); } }

        static void After(object __instance)
        {
            if (target == null) return;
            // once the panel stands, and not while the mod makes attempts of its own after a lost connection
            Later.Run(self.Logger, 1.5f, 20f,
                () => Ref.Alive(Ref.Get(__instance, "ConnectPanel")) && !(bool)Ref.Get(Client, "reconnecting"),
                Connect);
        }

        static void Connect()
        {
            // the same button disconnects once the mod is connected
            var session = Ref.Get(Client, "session");
            if (session != null && (bool)Ref.Get(Ref.Get(session, "Socket"), "Connected"))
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
            // ws:// spelled out: the mod joins address and port with a colon and passes that on as it
            // is, and without a scheme the client would try wss first, which Kastrel's proxy does not speak
            Ref.Set(Mod, "apServerUri", "ws://" + target.Host);
            Ref.Set(Mod, "apServerPort", target.Port);
            Ref.Set(Mod, "apSlotName", target.Slot);
            Ref.Set(Mod, "apPassword", target.Password);
            Ref.Call(Ref.Get(Mod, "Instance"), "OnClick_ConnectToArchipelagoWithButton");
        }
    }
}
