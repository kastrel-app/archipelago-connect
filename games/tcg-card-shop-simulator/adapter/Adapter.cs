// Connects TCG_AP_Client, the Archipelago mod for TCG Card Shop Simulator, to the multiworld Kastrel
// set, without typing into its window on the title screen. Whenever the title screen opens and the
// mod's connect button could be pressed, it does what that button does with the data from Kastrel.
// The mod drops the connection when the player quits to the title screen, so it connects again there.
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.TCG
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("TCG_AP_Client", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        static Task<bool> pending;

        void Awake()
        {
            self = this;
            pending = null;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            // the mod calls this only from its scene callback, when the title screen has loaded
            var title = AccessTools.Method("ApClient.Util:SetTitleInteractable");
            if (title == null)
            {
                Logger.LogWarning("Util.SetTitleInteractable not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(title, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Plugin { get { return Ref.Type("ApClient.Plugin"); } }

        static object Menu { get { return Ref.Type("ApClient.UI.ConnectionMenu"); } }

        static void After()
        {
            if (target == null) return;
            // a little later: the title screen finishes building, and a connection the mod is still
            // closing after quitting to the title screen is gone
            Later.Run(self.Logger, 2f, 20f, () => Ref.Alive(Ref.Get(Plugin, "ArchipelagoHandler")) && Ref.Alive(Ref.Get(Menu, "_instance")), Connect);
        }

        static void Connect()
        {
            // the button is off once the mod is connected, or when it refuses to connect at all
            if ((pending != null && !pending.IsCompleted) || (bool)Ref.Get(Ref.Get(Plugin, "ArchipelagoHandler"), "IsConnected")
                || !(bool)Ref.Call(Menu, "ButtonInteractable"))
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
            // ws:// spelled out: the mod hands the typed address to CreateSession as it is, and
            // without a scheme the client would try wss first, which Kastrel's proxy does not speak
            var task = (Task<bool>)Ref.Call(Plugin, "ConnectAsync", target.Uri, target.Password ?? "", target.Slot);
            pending = task;
            Later.Run(self.Logger, 0f, 60f, () => task.IsCompleted, () => Done(task));
        }

        // what the connect button does once the mod is done
        static void Done(Task<bool> task)
        {
            if (task.IsFaulted)
            {
                self.Logger.LogError("Could not connect: " + Ref.Describe(task.Exception.GetBaseException()) + ". Connect in the game as usual.");
                return;
            }
            if (task.Result)
            {
                Ref.Call(Menu, "SetState", "Connected", false);
                self.Logger.LogInfo("Connected.");
                return;
            }
            if (!((string)Ref.Get(Menu, "state")).Contains("AP Requires Mod")) Ref.Call(Menu, "SetState", "Connection Failed", true);
            self.Logger.LogWarning("The connection failed. Connect in the game as usual.");
        }
    }
}
