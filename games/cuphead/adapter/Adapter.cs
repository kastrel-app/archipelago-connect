// Connects CupheadArchipelago, the Archipelago mod for Cuphead, to the multiworld Kastrel set,
// without typing the address into the mod's setup menu. The mod has no connect button: starting a
// save slot with Archipelago on connects, with the address, port and player kept in that slot's AP
// data. Whenever the mod is about to connect that way, this puts Kastrel's address and slot in.
// The mod disconnects when the player goes back to the title screen; the next start of a slot
// connects through Kastrel again.
using System;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Cuphead
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.JKLeckr.CupheadArchipelago", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Client = "CupheadArchipelago.AP.APClient";

        static Adapter self;
        static KastrelConnection target;

        // the slot's own address and port while the mod makes its session, to put back afterwards
        static object slot;
        static string address;
        static int port;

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
            slot = null;
            var client = AccessTools.TypeByName(Client);
            // the overload that reads the slot's AP data; the one the menu calls only hands it on
            var start = client == null ? null : AccessTools.GetDeclaredMethods(client)
                .FirstOrDefault(m => m.Name == "CreateAndStartArchipelagoSession" && m.GetParameters().Length == 2);
            var made = client == null ? null : AccessTools.Method(client, "SetupArchipelagoSession");
            if (start == null || made == null)
            {
                Logger.LogWarning("APClient.CreateAndStartArchipelagoSession not found. Connect in the game as usual.");
                return;
            }
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            harmony.Patch(start, prefix: new HarmonyMethod(typeof(Adapter), nameof(Before)));
            harmony.Patch(made, prefix: new HarmonyMethod(typeof(Adapter), nameof(Made)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + " when a save slot with Archipelago on starts.");
        }

        // Runs on the mod's worker thread, right before it reads the slot's AP data.
        static void Before(int index)
        {
            if (target == null) return;
            try
            {
                Restore();
                Connect(index);
            }
            catch (Exception e)
            {
                self.Logger.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
            }
        }

        static void Connect(int index)
        {
            if ((bool)Ref.Get(Ref.Type(Client), "IsTryingSessionConnect"))
            {
                self.Logger.LogInfo("The mod is connecting already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            var data = ((Array)Ref.Get(Ref.Type("CupheadArchipelago.AP.Data.APData"), "SData")).GetValue(index);
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            var typed = (string)Ref.Get(data, "address");
            var typedPort = (int)Ref.Get(data, "port");
            // ws:// spelled out: the mod hands address and port to the client library as they are,
            // which adds the port only when the address has none and, without a scheme, tries wss
            // first, which Kastrel's proxy does not speak
            Ref.Set(data, "address", target.Uri);
            Ref.Set(data, "port", target.Port);
            address = typed;
            port = typedPort;
            slot = data;
            // the mod names its own checks and deaths after the player, so that is Kastrel's slot
            Ref.Set(data, "player", target.Slot);
            // an empty password from Kastrel would only wipe the one the player typed for this slot
            if (target.Password.Length > 0) Ref.Set(data, "password", target.Password);
        }

        // The mod made its session with the address. The slot gets back the one the player typed,
        // so the save never remembers Kastrel's port.
        static void Made()
        {
            Restore();
        }

        static void Restore()
        {
            if (slot == null) return;
            var data = slot;
            slot = null;
            Ref.Set(data, "address", address);
            Ref.Set(data, "port", port);
        }
    }
}
