// Connects the Archipelago mod for Pikuniku to the multiworld Kastrel set, without typing into its
// connection panel. When the player picks Adventure on the title screen and the mod is not
// connected, the mod shows that panel in place of the save slots. Whenever it does, the adapter
// does what the panel's Connect button does with the data from Kastrel; the mod then goes on to
// the save slots by itself. The mod disconnects on purpose when the player backs out on the title
// screen or returns to it, so the next Adventure is connected again. The game is single player
// (its co-op is on one computer), so every game connects.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Pikuniku
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("PikunikuAPMod", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod's prefix on the title menu's panel switch, which sends the player to the
            // connection panel when Adventure is picked and the mod is not connected
            var redirect = AccessTools.Method("PikunikuAPMod.GameHandler+UI_PauseMenu_SwitchToPanel_Patch:Prefix");
            if (redirect == null)
            {
                Logger.LogWarning("The mod's panel switch patch not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(redirect, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Panel { get { return Ref.Get(Ref.Type("PikunikuAPMod.APConnectionPanel"), "Instance"); } }

        static object Handler { get { return Ref.Get(Ref.Type("PikunikuAPMod.PikunikuAPMod"), "ArchipelagoHandler"); } }

        static void After(object nextPanel)
        {
            // only when the mod sent the player to its panel, not on every other switch of the menu
            if (nextPanel == null || !ReferenceEquals(nextPanel, Panel)) return;
            // a moment later, not at once: this runs before the menu switches to the panel, and a
            // connection made now would switch on to the save slots in the middle of that
            Later.Run(self.Logger, 1f, 20f, () => Ref.Alive(Handler), Connect);
        }

        static void Connect()
        {
            var handler = Handler;
            // the mod logs in on the spot, so there is no state in between
            if ((bool)Ref.Get(handler, "IsConnected"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!Ref.Alive(Panel))
            {
                self.Logger.LogInfo("The connection panel is gone. Connect in the game as usual.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // The button parses the port field as a number and hands it with the host field, as it
            // is, to the client library. ws:// spelled out: without a scheme the library would try
            // wss first, which Kastrel's proxy does not speak. With a port in the address the
            // library leaves the number aside.
            // Only the button's calls, not the file it writes: the server the player typed last
            // stays remembered for games without Kastrel.
            Ref.Call(handler, "CreateSession", target.Uri, target.Port, target.Slot, target.Password);
            Ref.Call(handler, "Connect");
            // the mod shows a failed login only in its panel
            if (!(bool)Ref.Get(handler, "IsConnected"))
                self.Logger.LogWarning("The mod did not connect. Connect in the game as usual.");
        }
    }
}
