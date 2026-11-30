// Connects APLC (Lethal Company) to the multiworld Kastrel set, without typing /connect.
//
// Only the host connects; APLC hands the connection to the other players itself.
// - Right before the terminal starts, a save that already belongs to this slot is pointed at
//   Kastrel's proxy. APLC then reconnects that save on its own, as it always does.
// - Shortly after, a new save (or one still on day 0) gets connected like `/connect` would.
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
            if (!c.IsHost)
            {
                Logger.LogInfo("Joining another player's game. The host connects to the multiworld.");
                return;
            }
            target = c;
            var start = AccessTools.Method("Terminal:Start");
            if (start == null)
            {
                Logger.LogWarning("Terminal.Start not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(start,
                prefix: new HarmonyMethod(typeof(Adapter), nameof(Before)),
                postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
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
