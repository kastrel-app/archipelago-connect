// Connects the Archipelago mod for Garfield Kart: Furious Racing to the multiworld Kastrel set,
// without typing into the mod's panel on the title screen. Whenever the mod shows that panel,
// which it does while it is not connected, the adapter fills it with the data from Kastrel and
// does what its CONNECT button does. The mod never disconnects on purpose; when the connection is
// lost and the player declines to reconnect, it sends the game back to the title screen, shows
// the panel again, and the adapter connects again from there.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.GarfieldKart
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("Jeffdev.GarfieldKartAPMod", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        // true while the adapter itself makes the panel show its fields again
        static bool filling;

        void Awake()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            // the mod locks the game's multiplayer modes, so every game connects, whatever the role
            target = c;
            var show = AccessTools.Method("GarfieldKartAPMod.Helpers.ApConnectionPanel:Show");
            if (show == null)
            {
                Logger.LogWarning("ApConnectionPanel.Show not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(show, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Panel { get { return Ref.Get(Ref.Type("GarfieldKartAPMod.Helpers.ApConnectionPanel"), "instance"); } }

        static void After(bool show)
        {
            // the mod hides the panel when it is connected; shown, the player could press CONNECT
            if (target == null || !show || filling) return;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Alive(Panel), Connect);
        }

        static void Connect()
        {
            var panel = Panel;
            if ((bool)Ref.Get(panel, "CanLeaveTitle") || (bool)Ref.Get(panel, "connecting"))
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
            // The mod keeps host and port apart: the port has to be a number of its own, and the
            // host goes to the client library as typed. ws:// spelled out, because without a scheme
            // the client would try wss first, which Kastrel's proxy does not speak. The library adds
            // the port to a host that has none, so the host stays without it and the mod's texts
            // ("Reconnect to host:port") read right.
            var connection = Ref.Type("GarfieldKartAPMod.Helpers.ArchipelagoConnection");
            Ref.Set(connection, "Host", "ws://" + target.Host);
            Ref.Set(connection, "Port", target.Port.ToString());
            Ref.Set(connection, "Slot", target.Slot);
            Ref.Set(connection, "Password", target.Password);
            // the button reads the panel's fields, and the panel fills them from these when it is shown
            filling = true;
            try { Ref.Call(panel, "Refresh"); }
            finally { filling = false; }
            Ref.Call(panel, "OnConnectPressed");
        }
    }
}
