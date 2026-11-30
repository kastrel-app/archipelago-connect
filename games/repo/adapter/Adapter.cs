// Connects the Archipelago Randomizer for R.E.P.O. to the multiworld Kastrel set, without the
// connect menu. When the main menu opens and the mod is not connected yet, it does what the
// menu's connect button does with the data from Kastrel.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.REPO
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("Automagic.ArchipelagoREPO", BepInDependency.DependencyFlags.HardDependency)]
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
            var start = AccessTools.Method("MainMenuOpen:Start");
            if (start == null)
            {
                Logger.LogWarning("MainMenuOpen.Start not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(start, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Plugin { get { return Ref.Type("RepoAP.Plugin"); } }

        static void After()
        {
            if (target == null) return;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Get(Plugin, "connection") != null, Connect);
        }

        static void Connect()
        {
            var connection = Ref.Get(Plugin, "connection");
            if ((bool)Ref.Get(connection, "connected")) return;
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            Ref.Set(Plugin, "apAddress", target.Host);
            Ref.Set(Plugin, "apPort", target.Port.ToString());
            Ref.Set(Plugin, "apPassword", target.Password);
            Ref.Set(Plugin, "apSlot", target.Slot);
            Ref.Call(connection, "TryConnect", target.Host, target.Port, target.Password, target.Slot);
            Ref.Call(Ref.Type("RepoAP.MenuBuilder"), "BuildConnectingPopUp");
        }
    }
}
