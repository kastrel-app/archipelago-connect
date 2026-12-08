// Connects the Valheim Archipelago Randomizer to the multiworld Kastrel set, without typing in the
// mod's window in the main menu. Whenever the main menu opens and the mod is neither connected nor
// connecting, it fills that window's fields with the data from Kastrel and does what its connect
// button does. Every player's game connects, not only the host's: each one sends its own checks.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Valheim
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.samupo.randomizer", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;

        // whether the mod's window saw the main menu last time, to act only when it opens
        bool inMenu;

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
            // the mod's window is made in the mod's Awake and looks for the main menu twice a second
            var update = AccessTools.Method("ArchipelagoUI:Update");
            if (update == null)
            {
                Logger.LogWarning("ArchipelagoUI.Update not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(update, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static bool InMenu(object ui)
        {
            return Ref.Alive(ui) && (bool)Ref.Get(ui, "_inMainMenu");
        }

        static void After(object __instance)
        {
            if (target == null) return;
            var ui = __instance;
            var now = InMenu(ui);
            var opened = now && !self.inMenu;
            self.inMenu = now;
            if (!opened) return;
            Later.Run(self.Logger, 1f, 20f, () => InMenu(ui), () => Connect(ui));
        }

        static void Connect(object ui)
        {
            // the window's status says "Connected" only after a login, and its Update replaces it
            // as soon as the mod notices the connection is gone
            if ((bool)Ref.Get(ui, "_connecting") || (string)Ref.Get(ui, "_status") == "Connected")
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
            // The mod hands host and port on as they are, and the client library only puts the port
            // after a host without one. ws:// has to be in front: without a scheme the library tries
            // wss first, which Kastrel's proxy does not speak.
            Ref.Set(ui, "_host", "ws://" + target.Host);
            Ref.Set(ui, "_port", target.Port);
            Ref.Set(ui, "_slot", target.Slot);
            Ref.Set(ui, "_password", target.Password);
            // the window's "Randomized?" switch, off by default: without it the mod sends no checks
            Ref.Set(ui, "_randomized", true);
            Ref.Call(ui, "SaveInputs");
            Ref.Call(ui, "StartConnect");
        }
    }
}
