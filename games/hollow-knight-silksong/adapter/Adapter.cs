// Connects the Silksong Archipelago Randomizer to the multiworld Kastrel set, without the mod's
// F3 window. A moment after the game started, when the mod is neither connected nor connecting,
// it fills that window's fields with the data from Kastrel and does what its Connect button does.
// The mod opens the window by itself five seconds after the start and stops the game until it is
// connected, so this comes before that. The mod never disconnects on purpose while the game runs,
// and after a lost connection it connects again by itself with the same data.
using BepInEx;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Silksong
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("moriko.silksong.randomizer", BepInDependency.DependencyFlags.HardDependency)]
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
            // single-player: every game connects, whatever the role says
            target = c;
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
            Later.Run(Logger, 1f, 20f, () => Ref.Alive(Plugin), Connect);
        }

        static object Plugin { get { return Ref.Get(Ref.Type("SilksongRandomizer.RandomizerPlugin"), "Instance"); } }

        static bool Connected
        {
            get
            {
                // the mod makes this object with the first connection or five seconds after the start
                var archipelago = Ref.Get(Ref.Type("SilksongRandomizer.Archipelago"), "Instance");
                return archipelago != null && (bool)Ref.Get(archipelago, "Connected");
            }
        }

        static void Connect()
        {
            var plugin = Plugin;
            if (Connected || (bool)Ref.Get(plugin, "isConnecting"))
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
            // The Connect button reads the window's four fields. The mod trims the host and hands it
            // to the client with the port as a number beside it. ws:// spelled out: without a scheme
            // the client would try wss first, which Kastrel's proxy does not speak. The client only
            // adds the port to an address that has none, so the whole URI goes through as it is.
            Ref.Set(plugin, "connectionHost", target.Uri);
            Ref.Set(plugin, "connectionPort", target.Port.ToString());
            Ref.Set(plugin, "connectionSlot", target.Slot);
            Ref.Set(plugin, "connectionPassword", target.Password);
            Ref.Call(plugin, "TryConnectFromGui");
            // the button does nothing but set a message when a field is not to the mod's liking (no slot)
            if (!(bool)Ref.Get(plugin, "isConnecting"))
                self.Logger.LogWarning("The mod did not connect: " + Ref.Get(plugin, "connectionStatus") + " Connect in the game as usual.");
        }
    }
}
