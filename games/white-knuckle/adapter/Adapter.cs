// Connects the White Knuckle Archipelago mod to the multiworld Kastrel set, without its "connect"
// command in the console. Whenever a run has loaded and the mod is neither connected nor connecting,
// it does what that command does with the data from Kastrel. The mod keeps its connection across
// runs and the main menu, so a later run only connects again after the connection was lost.
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.WhiteKnuckle
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.wuckle.concsumer.name", BepInDependency.DependencyFlags.HardDependency)]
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
            target = c;
            // The game's run manager, which the mod patches too. The mod has to connect in a run: for
            // a seed it has not seen yet it restarts the run through this manager. The mod's own
            // patch methods on it are tiny (one is empty), so the runtime may inline them and a
            // patch of ours on them would never run.
            var awake = AccessTools.Method("CL_GameManager:Awake");
            if (awake == null)
            {
                Logger.LogWarning("CL_GameManager.Awake not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(awake, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Client { get { return Ref.Type("WKRando.ArchipelagoClient"); } }

        static void After()
        {
            if (target == null) return;
            // Loaded: the mod's own flag, set while the run loads in and cleared when it ends
            Later.Run(self.Logger, 1.5f, 60f, () => (bool)Ref.Get(Ref.Type("WKRando.Plugin"), "Loaded"), Connect);
        }

        static void Connect()
        {
            if ((bool)Ref.Get(Client, "Connected") || (bool)Ref.Get(Client, "Connecting"))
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
            // ws:// spelled out: the mod hands the address to the client library as it is, and
            // without a scheme the library would try wss first, which Kastrel's proxy does not speak
            var task = (Task)Ref.Call(Client, "Connect", target.Uri, target.Slot, target.Password);
            // the mod's connect is async, so what goes wrong in it ends up in the task
            if (task.IsFaulted) throw task.Exception.GetBaseException();
        }
    }
}
