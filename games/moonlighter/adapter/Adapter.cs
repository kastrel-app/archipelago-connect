// Connects the Moonlighter Archipelago Mod to the multiworld Kastrel set, without its connection
// window. Whenever the mod opens that window (by itself when the main menu comes up, or with F1)
// and the mod is neither connected nor connecting, it does what the window's Connect button does
// with the data from Kastrel. The mod never disconnects by itself, so after the first time this
// only connects again when a connection failed or was lost.
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Moonlighter
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("FeluciaPS.MoonlighterAPMod", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        /// <summary>The mod's own task of the last connect started here; the mod keeps no "connecting" of its own.</summary>
        static Task attempt;

        void Awake()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            // Moonlighter is played alone: every game connects, whatever the role says
            target = c;
            var show = AccessTools.Method("MoonlighterAPMod.Mod.ConnectionUI:Show");
            if (show == null)
            {
                Logger.LogWarning("ConnectionUI.Show not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(show, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Client { get { return Ref.Get(Ref.Type("MoonlighterAPMod.MoonlighterAPMod"), "client"); } }

        static void After()
        {
            if (target == null) return;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Alive(Client), Connect);
        }

        static void Connect()
        {
            var client = Client;
            if ((bool)Ref.Get(client, "IsClientConnected"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (attempt != null && !attempt.IsCompleted)
            {
                self.Logger.LogInfo("The mod is still connecting.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // The button's own call, without the window's fields: those stay what the player typed,
            // and so does the file the mod saves them to after a login.
            // ws:// spelled out: the mod hands the host on to the client library as it is, and
            // without a scheme the library would try wss first, which Kastrel's proxy does not speak.
            // With a port in the address the library ignores the number, which the mod only logs.
            attempt = (Task)Ref.Call(client, "Connect", target.Uri, target.Port, target.Slot, target.Password);
        }
    }
}
