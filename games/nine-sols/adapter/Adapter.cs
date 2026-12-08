// Connects the Archipelago Randomizer for Nine Sols to the multiworld Kastrel set, without typing
// into the mod's connection window. The mod connects when a save slot is picked in the start menu,
// in two ways. A new save: it shows its window and waits for the connect button; the adapter fills
// in the data from Kastrel and does what that button does. A save that exists: it connects by
// itself with the address kept in that save; the adapter points the save at Kastrel first. Back in
// the start menu the mod disconnects on purpose, so both happen again with the next save picked.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.NineSols
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("ArchipelagoRandomizer", BepInDependency.DependencyFlags.HardDependency)]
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
            // single player: every game connects, whatever the role
            target = c;
            var ask = AccessTools.Method("ArchipelagoRandomizer.ConnectionAndPopups:GetConnectionInfoFromUser");
            var resume = AccessTools.Method("ArchipelagoRandomizer.ConnectionAndPopups:ResumePreviousConnection");
            if (ask == null || resume == null)
            {
                Logger.LogWarning("The mod's connection window was not found. Connect in the game as usual.");
                return;
            }
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            harmony.Patch(ask, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            harmony.Patch(resume, prefix: new HarmonyMethod(typeof(Adapter), nameof(Before)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static Type Mod { get { return Ref.Type("ArchipelagoRandomizer.ConnectionAndPopups"); } }

        /// <summary>The mod's window with the connect button is up: it is neither connected nor connecting.</summary>
        static bool Asking { get { return Ref.Get(Mod, "currentPopup").ToString() == "InputConnectionInfo"; } }

        /// <summary>A new save: the mod opened its window and waits for the connect button.</summary>
        static void After()
        {
            if (target == null) return;
            // a moment later, not from in here: the mod is still inside its patch of the game's
            // loading a save, and the connect button makes it call that again
            Later.Run(self.Logger, 0.25f, 10f, () => Asking, Connect);
        }

        static void Connect()
        {
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // host:port without ws://: the button splits this text at every colon and reads the
            // second part as the port number, so a scheme cannot get through
            Ref.Set(Mod, "InputPopup_Server", target.Host + ":" + target.Port);
            Ref.Set(Mod, "InputPopup_Slot", target.Slot);
            Ref.Set(Mod, "InputPopup_Password", target.Password);
            Ref.Call(Mod, "ConnectButtonClicked");
        }

        /// <summary>A save that exists: the mod is about to connect with what that save holds.</summary>
        static void Before(object apSaveData)
        {
            if (target == null) return;
            try
            {
                if (!target.IsReachable(1000))
                {
                    self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                    return;
                }
                var data = Ref.Get(apSaveData, "apConnectionData");
                // the host alone, as the connect button would store it: the mod keeps it in the
                // save and shows it as host:port in its windows, which split it at the colon again.
                // The room the save was made in stays, so the mod still warns about another one
                Ref.Set(data, "hostname", target.Host);
                Ref.Set(data, "port", target.Port);
                Ref.Set(data, "slotName", target.Slot);
                Ref.Set(data, "password", target.Password);
                self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            }
            catch (Exception e)
            {
                self.Logger.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
            }
        }
    }
}
