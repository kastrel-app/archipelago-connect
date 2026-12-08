// Connects WoLArchipelago, the Archipelago mod for Wizard of Legend, to the multiworld Kastrel set,
// without the mod's F1 connection window. Whenever the title screen opens (the mod's own patch on
// it runs) and the mod is neither connected nor connecting, it does what that window's connect
// button does with the data from Kastrel. Like the button, a first login takes the player straight
// into the game. The game is single player for the mod, so every game connects. The mod never
// drops the connection on its own; checking at every title screen tries again after a failed login.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.WizardOfLegend
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.skelrin.wolarchipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod's postfix on the title screen's Start, which renames its first entry to
            // "CONNECT TO ARCHIPELAGO"
            var start = AccessTools.Method("WoLArchipelago.Patches.TitleScreenPatches+TitleScreenStartPatch:Postfix");
            if (start == null)
            {
                Logger.LogWarning("The mod's title screen patch not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(start, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Manager { get { return Ref.Get(Ref.Type("WoLArchipelago.Plugin"), "AP"); } }

        static object Window { get { return Ref.Get(Ref.Type("WoLArchipelago.ArchipelagoUI"), "Instance"); } }

        static void After()
        {
            if (target == null) return;
            Later.Run(self.Logger, 1.5f, 20f, () => Manager != null && Ref.Alive(Window), Connect);
        }

        static void Connect()
        {
            var manager = Manager;
            // the mod has no flag for connecting: "Connecting..." is set by Connect, "Offline" while
            // its worker logs in, "Connection Lost!" until its own reconnect a few seconds later
            var status = (string)Ref.Get(manager, "StatusMessage");
            if ((bool)Ref.Get(manager, "IsConnected") || status == "Connecting..." || status == "Offline" || status == "Connection Lost!")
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
            // host and port apart, as the window has them: the mod builds "ws://host:port" itself
            // (wss only for archipelago.gg), so a scheme or port in the host would break the address.
            // Only the button's call, not its SaveConnection: what the player typed stays in the config.
            var again = (bool)Ref.Get(Window, "_hasConnectedOnce");
            Ref.Call(manager, "Connect", target.Host, target.Port, target.Slot, target.Password, again);
        }
    }
}
