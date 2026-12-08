// Connects the Archipelago mod for ULTRAKILL to the multiworld Kastrel set, without the PLAYER
// SETTINGS page in the plugin options. Whenever the mod has built its part of the main menu and
// is not connected, it does what that page's CONNECT button does with the data from Kastrel, and
// leaves alone what the button refuses: a save file in test mode, or one played without
// Archipelago. The mod keeps its connection through the levels and drops it when the player
// picks another save file. That loads the main menu again, so the new one is connected from there.
using System.Collections;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;
using UnityEngine;

namespace Kastrel.Connect.ULTRAKILL
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("trpg.archipelagoultrakill", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod calls this from its scene callback, only in the main menu
            var menu = AccessTools.Method("ArchipelagoULTRAKILL.UIManager:CreateMenuUI");
            if (menu == null)
            {
                Logger.LogWarning("UIManager.CreateMenuUI not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(menu, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Core { get { return Ref.Type("ArchipelagoULTRAKILL.Core"); } }

        static void After()
        {
            if (target == null) return;
            // connecting needs the mod's object and its logo in the menu, whose colour shows the result
            Later.Run(self.Logger, 1.5f, 20f,
                () => Ref.Alive(Ref.Get(Core, "mw")) && Ref.Alive(Ref.Get(Ref.Type("ArchipelagoULTRAKILL.UIManager"), "menuIcon")),
                Connect);
        }

        static void Connect()
        {
            var mod = Ref.Type("ArchipelagoULTRAKILL.Multiworld");
            if ((bool)Ref.Get(mod, "Authenticated"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }

            // what the button refuses, in its order
            if (true.Equals(Ref.Get(Core, "TestMode")))
            {
                self.Logger.LogInfo("This save file is in the mod's test mode. Nothing to do.");
                return;
            }
            if ((string)Ref.Get(Ref.Type("SceneHelper"), "CurrentScene") != "Main Menu")
            {
                self.Logger.LogInfo("Not in the main menu any more. It connects the next time the main menu opens.");
                return;
            }
            var hint = (bool)Ref.Get(Ref.Get(Ref.Type("ArchipelagoULTRAKILL.Config.PlayerConfig"), "hintMode"), "value");
            var randomized = (bool)Ref.Call(Core, "DataExists");
            var saver = Ref.Type("GameProgressSaver");
            if (!randomized && !hint && ((bool)Ref.Call(saver, "GetTutorial") || (bool)Ref.Call(saver, "GetIntro")))
            {
                self.Logger.LogWarning("This save file was played without Archipelago. Select a new save file and it connects.");
                return;
            }
            if (randomized && hint)
            {
                self.Logger.LogWarning("Hint mode is on, but this save file has randomizer data. Connect in the game as usual.");
                return;
            }

            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            var data = Ref.Get(Core, "data");
            Ref.Set(data, "slot_name", target.Slot);
            // ws:// spelled out: the mod hands the address to the client as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak
            Ref.Set(data, "host_name", target.Uri);
            Ref.Set(data, "password", string.IsNullOrEmpty(target.Password) ? null : target.Password);
            if (hint)
            {
                Ref.Call(mod, "ConnectBK");
                return;
            }
            // the button starts this coroutine by its name, which comes to the same
            var mw = (MonoBehaviour)Ref.Get(Core, "mw");
            mw.StartCoroutine((IEnumerator)Ref.Call(mw, "Connect"));
        }
    }
}
