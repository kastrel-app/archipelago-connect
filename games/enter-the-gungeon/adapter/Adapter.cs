// Connects ArchipelaGun, the Archipelago mod for Enter the Gungeon, to the multiworld Kastrel set,
// without typing "connect" into the Archipelagun's menu. The mod's own flow is: a run starts, the
// Archipelagun spawns, the player picks it up and fires it to open the menu. So whenever the
// Archipelagun is picked up and the mod is neither connected nor connecting, it does what the
// menu's connect command does with the data from Kastrel. Connecting earlier (main menu, Breach)
// would start the mod's item and Paradox setup without a player, which fails.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.EnterTheGungeon
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("maoboulve.etg.archipelagogungeon", BepInDependency.DependencyFlags.HardDependency)]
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
            // co-op is two players in one game, so the role does not matter: this game connects
            target = c;
            var pickup = AccessTools.Method("ArchiGungeon.GungeonEventHandlers.GungeonPlayerEventListener:OnArchipelagunPickup");
            if (pickup == null)
            {
                Logger.LogWarning("GungeonPlayerEventListener.OnArchipelagunPickup not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(pickup, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static System.Type Plugin { get { return Ref.Type("ArchiGungeon.ArchipelaGunPlugin"); } }

        static System.Type Session { get { return Ref.Type("ArchiGungeon.ArchipelagoServer.SessionHandler"); } }

        static void After()
        {
            // a moment later, so the mod finishes its own pickup first; the login blocks until done
            Later.Run(self.Logger, 1f, 20f, () => (bool)Ref.Get(Plugin, "isInit"), Connect);
        }

        static void Connect()
        {
            // the mod's own test before it connects; Connected is true while the socket is still
            // connecting as well
            var session = Ref.Get(Session, "Session");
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
            // ws:// spelled out: the client library keeps a ws:// address as it is and adds the port
            // only when there is none, while a bare host would be tried with wss first, which
            // Kastrel's proxy does not speak. The port still goes along as text, the mod parses it.
            Ref.Call(Session, "ArchipelagoConnect", target.Uri, target.Port.ToString(), target.Slot, target.Password);
        }
    }
}
