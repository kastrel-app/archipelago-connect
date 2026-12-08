// Connects the Archipelago client for Burglin' Gnomes to the multiworld Kastrel set, without the
// mod's F6 overlay. The overlay's connect button works from the first frame on, in any scene, so
// a moment after the game started and unless the mod is connected already, it does what that
// button does with the data from Kastrel. Every player's game connects by itself. The mod never
// drops the connection on its own, so once is enough.
using BepInEx;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.BurglinGnomes
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("yourname.burglingnomes.archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
            // the mod's Awake ran before this one and made its manager there; nothing to patch
            Later.Run(Logger, 1f, 20f, () => Manager != null, Connect);
        }

        static object Manager { get { return Ref.Get(Ref.Type("BurglinGnomesArchipelago.Plugin"), "Archipelago"); } }

        static void Connect()
        {
            var manager = Manager;
            // the mod connects in one blocking call, so there is no "connecting" in between
            if ((bool)Ref.Get(manager, "Connected"))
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
            // without a scheme the library would try wss first, which Kastrel's proxy does not
            // speak. With a port in the address the library leaves the number aside.
            // Only the call of the overlay's button, not its writing to the mod's config: what
            // the player typed there stays.
            Ref.Call(manager, "Connect", target.Uri, target.Port, target.Slot, target.Password);
        }
    }
}
