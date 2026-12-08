// Connects the Archipelago client for Crashout Crew to the multiworld Kastrel set, without the
// fields at the top of the options menu. Whenever the title screen starts and the mod is neither
// connected nor connecting, it does what the connect button there does with the data from
// Kastrel. Every player's game connects, also when joining a friend, so the role does not matter.
// When the mod loses the connection it goes back to the title screen, and that connects again.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.CrashoutCrew
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("crashout_crew_ap_client", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Patches = "CrashoutCrew_APClient.Patches.";

        static Adapter self;
        static KastrelConnection target;

        // the mod added its connect button to the game's settings
        bool button;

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
            // the mod's own patches: its settings being added, and its part of the title screen starting
            var settings = AccessTools.Method(Patches + "Options_Patches:AddGameSettings");
            var title = AccessTools.Method(Patches + "Title_Patches:Start");
            if (settings == null || title == null)
            {
                Logger.LogWarning("The mod's title screen and settings were not found. Connect in the game as usual.");
                return;
            }
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            harmony.Patch(settings, postfix: new HarmonyMethod(typeof(Adapter), nameof(Added)));
            harmony.Patch(title, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Handler { get { return Ref.Get(Ref.Type("CrashoutCrew_APClient.ArchipelagoHandler"), "Instance"); } }

        static void Added()
        {
            if (self != null) self.button = true;
        }

        static void After()
        {
            if (target == null) return;
            // The mod's part runs before the game's own Title.Start, so wait for that to be over.
            // The connect button is there once the game added its settings; the mod's answer to a
            // login changes that button and the one on the title screen, so both have to exist.
            Later.Run(self.Logger, 1.5f, 30f, () => self.button && Ref.Alive(Handler), Connect);
        }

        static void Connect()
        {
            var handler = Handler;
            if ((bool)Ref.Get(handler, "IsConnected") || !(bool)Ref.Get(handler, "connectionFinished"))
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
            if (!(bool)Ref.Call(handler, "CreateSession", target.Uri, target.Slot, target.Password))
            {
                // the mod now counts as connecting for good and its button does nothing; undo that
                Ref.Call(handler, "Reset");
                self.Logger.LogWarning("The mod could not open a session. Connect in the game as usual.");
                return;
            }
            var title = Ref.Type(Patches + "Title_Patches");
            Ref.Call(handler, "add_OnConnected", Delegate.CreateDelegate(typeof(Action<string, string>), title, "HandleConnected"));
            Ref.Call(handler, "add_OnConnectionFailed", Delegate.CreateDelegate(typeof(Action<string>), title, "HandleConnectionFailed"));
            Ref.Call(handler, "Connect");
        }
    }
}
