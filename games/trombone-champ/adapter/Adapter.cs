// Connects Archipelago for Trombone Champ to the multiworld Kastrel set, without the mod's F1
// window. The first time the level select lists its songs (BaboonAPI has loaded the tracks by
// then) and the mod is not connected, it does what that window's connect button does with the data
// from Kastrel. Only once per game start: the mod never drops the connection on purpose, so a
// disconnect after that is the player's own choice.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.TromboneChamp
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("APTromboneChampMod", BepInDependency.DependencyFlags.HardDependency)]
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
            // a single player game: every game connects, whatever the role
            target = c;
            var songs = AccessTools.Method("LevelSelectController:populateSongNames");
            if (songs == null)
            {
                Logger.LogWarning("LevelSelectController.populateSongNames not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(songs, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Plugin { get { return Ref.Get(Ref.Type("APTromboneChampMod.ArchipelagoPlugin"), "Instance"); } }

        static object Handler { get { return Ref.Type("APTromboneChampMod.APHandler"); } }

        static void After()
        {
            // the list is filled on every scroll and by the mod itself: only the first time counts
            var t = target;
            if (t == null) return;
            target = null;
            // later, not in here: the mod fills this list again while it connects
            Later.Run(self.Logger, 1f, 20f, () => Ref.Alive(Plugin), () => Connect(t));
        }

        static void Connect(KastrelConnection t)
        {
            // the mod connects in one go, so there is no connecting state to wait for
            if ((int)Ref.Get(Handler, "APSlot") != -1)
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!t.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + t.Host + ":" + t.Port + " as " + t.Slot + ".");
            // ws:// spelled out: the mod hands host and port to CreateSession, which keeps an address
            // with a scheme and a port as it is; without a scheme it would try wss first, which
            // Kastrel's proxy does not speak
            Ref.Call(Handler, "ConnectToAP", t.Uri, t.Port, t.Slot, t.Password);
            if ((int)Ref.Get(Handler, "APSlot") == -1)
                self.Logger.LogWarning("The mod could not log in. Connect in the game as usual.");
        }
    }
}
