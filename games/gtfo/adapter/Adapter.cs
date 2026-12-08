// Connects ArchipelagoCore, the Archipelago mod for GTFO (package Archipelago, with its code in
// ArchipelagoCore), to the multiworld Kastrel set, without the mod's Server Settings page. Once the
// rundown menu is set up, where the mod's "Connect to ARCHIPELAGO" button appears, it does what
// that button does with the data from Kastrel. The mod reconnects by itself when the connection
// drops, and only lets go of it when the player presses EXIT ARCHIPELAGO, so this happens once a
// game. Only the host connects: players who join a lobby get the multiworld through the host.
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.GTFO
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("RoboRyGuy.ArchipelagoCore", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BasePlugin
    {
        const string StateTracker = "ReTFO.ArchipelagoCore.Features.StateTracker";

        static Adapter self;
        static KastrelConnection target;

        public override void Load()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Log.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            if (!c.IsHost)
            {
                Log.LogInfo("Joining another player's game. The host connects to the multiworld.");
                return;
            }
            target = c;
            // the Update of the mod's TheArchive feature, which TheArchive calls every frame and
            // where the mod runs the rest of its own connect
            var later = Frame.Hook(new Harmony(MyPluginInfo.PLUGIN_GUID), Log, StateTracker + ":Update");
            if (later == null) return;
            // the rundown menu comes after the game's loading and the mod's MID generation, which
            // can take minutes on a slow computer
            later.Run(0, 600, MenuReady, Connect);
            Log.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Tracker { get { return Ref.Call(Ref.Type(StateTracker), "Get"); } }

        /// <summary>
        /// The mod sets up its replicator when the rundown menu is set up, right after it turned the
        /// menu's connect button into its own; before that its connect would reach a menu not there yet.
        /// </summary>
        static bool MenuReady()
        {
            var tracker = Tracker;
            return tracker != null && Ref.Get(Ref.Type(StateTracker), "Config") != null && Ref.Get(tracker, "m_stateReplicator") != null;
        }

        static void Connect()
        {
            var tracker = Tracker;
            // what the button's Connect checks first: anything but a clean state is a connection on
            // its way or made (or the lobby of another player)
            if (!(bool)Ref.Get(Ref.Get(tracker, "CurrentState"), "IsCleanState"))
            {
                self.Log.LogInfo("The mod is connected already.");
                return;
            }
            var config = Ref.Get(Ref.Type(StateTracker), "Config");
            if ((bool)Ref.Get(config, "UseDebugMode"))
            {
                self.Log.LogInfo("The mod is set to its debug mode, which does not connect. Nothing to do.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Log.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Log.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // the button connects with the mod's settings, address and port apart: the mod hands the
            // address to the client library as it is, which only adds the port when it has none.
            // ws:// spelled out, because without a scheme the client tries wss first, which Kastrel's
            // proxy does not speak
            Ref.Set(config, "ServerAddress", target.Uri);
            Ref.Set(config, "Port", (ushort)target.Port);
            Ref.Set(config, "Username", target.Slot);
            // the login sends the password only when Use Password is on; a saved password stays
            var password = !string.IsNullOrEmpty(target.Password);
            Ref.Set(config, "HasPassword", password);
            if (password) Ref.Set(config, "Password", target.Password);
            Ref.Call(tracker, "Connect");
        }
    }
}
