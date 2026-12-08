// Connects Bendy and the Archipelago Machine, the Archipelago mod for Bendy and the Ink Machine,
// to the multiworld Kastrel set, without the mod's connection box in the top left corner. The mod
// draws that box from the first frame on, so a moment after the game started, when the mod is
// neither connected nor connecting, the adapter fills in the data from Kastrel and does what the
// box's Connect button does. The mod never disconnects on purpose, so once is enough, and
// nothing has to be patched.
using BepInEx;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Bendy
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("lorecrafter.bendyandtheinkmachine.archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            // single-player: every game connects, whatever the role
            target = c;
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
            Later.Run(Logger, 1f, 20f, () => Client != null, Connect);
        }

        /// <summary>The mod's client, made in its plugin's Awake.</summary>
        static object Client { get { return Ref.Get(Ref.Type("BendyAndTheArchipelagoMachine.BendyAndTheArchipelagoMachine"), "ArchipelagoClient"); } }

        static void Connect()
        {
            var client = Client;
            var type = Ref.Type("BendyAndTheArchipelagoMachine.Archipelago.Client");
            if ((bool)Ref.Get(type, "authenticated") || (bool)Ref.Get(client, "attemptingConnection"))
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
            // the box's three text fields. ws:// spelled out: the mod hands the host field to the
            // client library as it is, and without a scheme the library would try wss first,
            // which Kastrel's proxy does not speak
            var data = Ref.Get(type, "serverData");
            Ref.Set(data, "Uri", target.Uri);
            Ref.Set(data, "SlotName", target.Slot);
            Ref.Set(data, "Password", target.Password);
            Ref.Call(client, "Connect");
        }
    }
}
