// Connects APLC (Lethal Company) to the multiworld Kastrel set, without typing /connect.
//
// The host connects; APLC then sends the host's connection to every other player, and each of
// them connects to the same slot.
// - Right before the terminal starts, a save that already belongs to this slot is pointed at
//   Kastrel's proxy. APLC then reconnects that save on its own, as it always does.
// - Shortly after, a new save (or one still on day 0) gets connected like `/connect` would.
// - The host's connection is Kastrel's proxy on the host's computer, of no use to anyone else.
//   On the host the address handed on becomes the real server (for players without Kastrel);
//   a player with Kastrel takes their own proxy instead of whatever arrives.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.APLC
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("APLC", BepInDependency.DependencyFlags.HardDependency)]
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
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            var start = AccessTools.Method("Terminal:Start");
            if (start == null)
                Logger.LogWarning("Terminal.Start not found. Connect in the game as usual.");
            else
                harmony.Patch(start,
                    prefix: new HarmonyMethod(typeof(Adapter), nameof(Before)),
                    postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Patch(harmony, "APLC.APLCNetworking:SendConnectionServerRpc", nameof(HandOn));
            Patch(harmony, "APLC.APLCNetworking:SendConnectionClientRpc", nameof(Receive));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + " (" + c.Role + ").");
        }

        void Patch(Harmony harmony, string method, string prefix)
        {
            var m = AccessTools.Method(method);
            if (m == null) Logger.LogWarning(method + " not found; other players may not get a working connection.");
            else harmony.Patch(m, prefix: new HarmonyMethod(typeof(Adapter), prefix));
        }

        static bool IsServer(object networking)
        {
            try { return (bool)Ref.Get(networking, "IsServer"); }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// On the host, before the connection goes out to everyone: Kastrel's proxy only exists on
        /// this computer, so the others get the real server (without the password; the proxy adds
        /// that for this computer only).
        /// </summary>
        static void HandOn(object __instance, ref string url, ref int port)
        {
            if (target == null || target.ServerHost.Length == 0 || !IsServer(__instance)) return;
            if (url != target.Host || port != target.Port) return;
            url = target.ServerHost;
            port = target.ServerPort;
            self.Logger.LogInfo("Other players get the connection to " + url + ":" + port + ".");
        }

        /// <summary>On another player's computer: connect through this computer's own proxy.</summary>
        static void Receive(object __instance, ref string url, ref int port, ref string password)
        {
            if (target == null || IsServer(__instance)) return;
            self.Logger.LogInfo("The host sent " + url + ":" + port + "; connecting through Kastrel at " + target.Host + ":" + target.Port + " instead.");
            url = target.Host;
            port = target.Port;
            password = target.Password;
        }

        static string Save()
        {
            return Ref.Get<string>(Ref.Get(Ref.Type("GameNetworkManager"), "Instance"), "currentSaveFileName");
        }

        static T Load<T>(string key, string save, T fallback)
        {
            return (T)Ref.CallGeneric(Ref.Type("ES3"), "Load", new[] { typeof(T) }, key, save, fallback);
        }

        static void Store<T>(string key, T value, string save)
        {
            Ref.CallGeneric(Ref.Type("ES3"), "Save", new[] { typeof(T) }, key, value, save);
        }

        /// <summary>Before Terminal.Start, so before APLC reads the save.</summary>
        static void Before()
        {
            if (target == null) return;
            try
            {
                var save = Save();
                if (Load(SlotKey, save, "") != target.Slot) return;
                if (Load("ArchipelagoURL", save, "") == target.Host && Load("ArchipelagoPort", save, 0) == target.Port) return;
                Store("ArchipelagoURL", target.Host, save);
                Store("ArchipelagoPort", target.Port, save);
                Store("ArchipelagoPassword", target.Password, save);
                self.Logger.LogInfo("This save now connects through " + target.Host + ":" + target.Port + ".");
            }
            catch (Exception e)
            {
                self.Logger.LogError("Could not prepare the save: " + Ref.Describe(e));
            }
        }

        const string SlotKey = "ArchipelagoSlot";

        static void After()
        {
            if (target == null) return;
            Later.Run(self.Logger, 2f, 20f,
                () => Ref.Alive(Ref.Get(Ref.Type("APLC.APLCNetworking"), "Instance")),
                Connect);
        }

        static void Connect()
        {
            if (Ref.Get(Ref.Type("APLC.MultiworldHandler"), "Instance") != null) return; // APLC connected the save itself
            if (!(bool)Ref.Get(Ref.Get(Ref.Type("StartOfRound"), "Instance"), "IsServer")) return;
            var save = Save();
            var fresh = !(bool)Ref.Call(Ref.Type("ES3"), "FileExists", save)
                || Load("Stats_DaysSpent", save, 0) == 0
                || Load(SlotKey, save, "") == target.Slot;
            if (!fresh)
            {
                self.Logger.LogInfo("This save belongs to another slot. Connect in the game as usual.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            Ref.Call(Ref.Type("APLC.ChatHandler"), "SetConnectionInfo", target.Host, target.Port, target.Slot, target.Password);
            var info = Ref.New("APLC.ConnectionInfo", target.Host, target.Port, target.Slot, target.Password);
            Ref.New("APLC.MwState", info);
            Ref.Call(Ref.Get(Ref.Type("APLC.APLCNetworking"), "Instance"), "SendConnection", info);
        }
    }
}
