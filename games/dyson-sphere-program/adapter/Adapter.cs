// Connects DSP_AP, the Archipelago mod for Dyson Sphere Program, to the multiworld Kastrel set,
// without the mod's box in the top left corner. The mod's connect button only works in a loaded
// game, not in the main menu with its demo behind it. So whenever a game was loaded and the mod is
// neither connected nor connecting, it does what that button does with the data from Kastrel. The
// mod keeps its connection when the player goes back to the main menu; a game loaded after that
// finds it connected already.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;
using UnityEngine;

namespace Kastrel.Connect.DSP
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("BloodStainedCrow.DSP.DSP_AP", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        static float next;
        static bool inGame;
        static int change;

        void Awake()
        {
            self = this;
            next = 0;
            inGame = false;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            var draw = AccessTools.Method("DSP_AP.PluginUI:DrawStatusUI");
            if (draw == null)
            {
                Logger.LogWarning("PluginUI.DrawStatusUI not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(draw, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static Type Client { get { return Ref.Type("DSP_AP.Archipelago.ArchipelagoClient"); } }

        /// <summary>What the mod's connect button asks for, and the game's data, which the mod writes received items to.</summary>
        static bool Loaded()
        {
            var game = Ref.Get(Ref.Type("GameMain"), "instance");
            return Ref.Alive(game) && !(bool)Ref.Get(game, "isMenuDemo") && Ref.Get(Ref.Type("GameMain"), "history") != null;
        }

        /// <summary>After the mod drew its connect button, which is several times a frame: twice a second is enough.</summary>
        static void After()
        {
            if (target == null || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 0.5f;
            bool now;
            try { now = Loaded(); }
            catch (Exception e)
            {
                target = null;
                self.Logger.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
                return;
            }
            if (now == inGame) return;
            inGame = now;
            // Loading a game and leaving it both count, and a wait from before the last change does
            // nothing. The mod itself cannot tell that it is connecting (it never sets
            // attemptingConnection), so two waits would make two connections.
            var mine = ++change;
            if (now) Later.Run(self.Logger, 1.5f, 20f, () => mine != change || Loaded(), () => { if (mine == change) Connect(); });
        }

        static void Connect()
        {
            var client = Ref.Get(Ref.Type("DSP_AP.Plugin"), "ArchipelagoClient");
            if ((bool)Ref.Get(Client, "Authenticated") || (bool)Ref.Get(client, "attemptingConnection"))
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
            // ws:// spelled out: the mod passes the text of its host field on as it is, and without
            // a scheme the client would try wss first, which Kastrel's proxy does not speak
            var data = Ref.Get(Client, "ServerData");
            Ref.Set(data, "Uri", target.Uri);
            Ref.Set(data, "SlotName", target.Slot);
            Ref.Set(data, "Password", target.Password);
            Ref.Call(client, "Connect");
        }
    }
}
