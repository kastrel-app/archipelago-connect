// Connects the Archipelago mod for I Am Your Beast to the multiworld Kastrel set, without its
// connect window. The window only draws on the start screen; the first time it does and the mod is
// not connected, it does what the window's connect button does with the data from Kastrel. The mod
// never drops the connection on purpose (only the player's own Disconnect button does), so this
// happens once per game.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.IAmYourBeast
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.petiboy7.iayb.archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            var window = AccessTools.Method("IAmYourBeastArchipelago.Helpers.UIHelpers:OnGUI");
            if (window == null)
            {
                Logger.LogWarning("The mod's connect window not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(window, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Manager { get { return Ref.Type("IAmYourBeastArchipelago.Archipelago.ArchipelagoManager"); } }

        static void After(object __instance)
        {
            // OnGUI runs several times a frame: only its first call counts
            if (target == null) return;
            var t = target;
            var window = __instance;
            target = null;
            Later.Run(self.Logger, 1f, 20f, () => Ref.Alive(window), () => Connect(window, t));
        }

        static void Connect(object window, KastrelConnection t)
        {
            if ((bool)Ref.Get(Manager, "IsConnected"))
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
            // ws:// spelled out: the mod hands the typed address to the client library as it is, and
            // without a scheme the library would try wss first, which Kastrel's proxy does not speak
            Ref.Set(window, "host", t.Uri);
            Ref.Set(window, "slotName", t.Slot);
            Ref.Set(window, "password", t.Password);
            Ref.Call(window, "AttemptConnect");
            // the mod connects on the spot and keeps its errors to its window
            if (!(bool)Ref.Get(Manager, "IsConnected"))
                self.Logger.LogWarning("The mod could not connect. Its window says why. Connect there as usual.");
        }
    }
}
