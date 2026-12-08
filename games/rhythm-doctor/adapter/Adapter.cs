// Connects RhythmDoctor.Archipelago, the Archipelago mod for Rhythm Doctor, to the multiworld
// Kastrel set, without typing into its login box. The player picks "Archipelago" in the main menu
// as usual; once the mod has built its login screen and is neither connected nor connecting, the
// adapter does what that screen's Reconnect button does, with the data from Kastrel. The mod drops
// the connection on purpose whenever the main menu opens, so the next visit to the login screen
// connects again.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.RhythmDoctorAP
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("gg.archipelago.rhythmdoctor", BepInDependency.DependencyFlags.HardDependency)]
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
            var screen = AccessTools.Method("RhythmDoctor.Archipelago.Patches.Menu.ArchipelagoLoginPatch:ConstructArchipelagoMenuPatch");
            if (screen == null)
            {
                Logger.LogWarning("The mod's login screen not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(screen, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        // __0, not __instance: the mod's method calls its screen parameter __instance, which
        // Harmony would read as the instance of a static method, so null
        static void After(object __0)
        {
            if (target == null) return;
            var screen = __0;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Alive(screen), () => Connect(screen));
        }

        static void Connect(object screen)
        {
            // set while the mod connects and while it is connected; it clears it on every failure
            if (Ref.Get(Ref.Type("RhythmDoctor.Archipelago.Plugin"), "StoryClient") != null)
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
            // ws:// spelled out: the mod hands the first line of its login box to the client library
            // as it is, and without a scheme the library would try wss first, which Kastrel's proxy
            // does not speak
            var mode = Ref.Get(Ref.Type("RhythmDoctor.Archipelago.Client.Mode"), "Main");
            var login = Ref.New("RhythmDoctor.Archipelago.Client.LoginInformation", mode, target.Uri, target.Slot, target.Password);
            Ref.Set(Ref.Type("RhythmDoctor.Archipelago.Configuration"), "PriorLoginInformation", login);
            // the Reconnect button: it fills the login box from the data above and presses Connect.
            // null for its two ref parameters, which it only writes
            Ref.Call(Ref.Type("RhythmDoctor.Archipelago.Patches.Menu.ArchipelagoLoginPatch"), "OverrideLibraryButtonPatch", null, null, screen);
        }
    }
}
