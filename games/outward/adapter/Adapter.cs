// Connects Outward Archipelago to the multiworld Kastrel set, without editing the mod's config
// file. The mod has no connect menu: when the game starts its connector reads address, port, slot
// and password from the config, and from its first frame on it connects with them by itself,
// again after every failure and every lost connection. So the adapter, which loads right after
// the mod and before that first frame, puts the data from Kastrel where the connector keeps what
// it read. The config file stays as the player left it.
using BepInEx;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Outward
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.daemonarium.apoutward", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod made its connector in its own Awake, so without a delay this runs right here,
            // before the connector's first Update starts the first attempt
            Later.Run(Logger, 0f, 20f, () => Ref.Alive(Connector), Connect);
        }

        static object Connector { get { return Ref.Get(Ref.Type("OutwardArchipelago.Archipelago.ArchipelagoConnector"), "Instance"); } }

        static void Connect()
        {
            var connector = Connector;
            if ((bool)Ref.Get(connector, "IsConnected"))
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
            // The mod has no connect call to make: its next attempt, the first one or the one after
            // a failure, takes what is set here. It hands host and port to the client as they are,
            // which puts them together itself. ws:// spelled out, because without a scheme the
            // client would try wss first, which Kastrel's proxy does not speak.
            Ref.Set(connector, "Host", "ws://" + target.Host);
            Ref.Set(connector, "Port", target.Port);
            Ref.Set(connector, "SlotName", target.Slot);
            Ref.Set(connector, "Password", target.Password);
        }
    }
}
