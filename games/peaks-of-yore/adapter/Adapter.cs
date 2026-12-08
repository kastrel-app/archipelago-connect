// Connects Peaks of Archipelago, the Archipelago mod for Peaks of Yore, to the multiworld Kastrel
// set, without typing into its login screen. The mod shows that screen in the main menu as long as
// it has not connected yet; when it is built, the mod's own fields get Kastrel's data, and shortly
// after the adapter does what the screen's connect button does. The mod never drops a connection
// on purpose (it keeps it until the game closes), so there is nothing to connect again later.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.PeaksOfYore
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.c0der23.PeaksOfArchipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            var create = AccessTools.Method("PeaksOfArchipelago.UI.LoginUI:CreateLoginUI");
            if (create == null)
            {
                Logger.LogWarning("LoginUI.CreateLoginUI not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(create,
                prefix: new HarmonyMethod(typeof(Adapter), nameof(Before)),
                postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        /// <summary>
        /// Before the login screen is built: the mod fills its fields from what it saved of the last
        /// login, so Kastrel's data is saved first, the way the mod saves it after logging in.
        /// </summary>
        static void Before(out bool __state)
        {
            __state = false;
            if (target == null) return;
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            try
            {
                // ws:// spelled out: the mod hands the typed address to the client library as it
                // is, and without a scheme the library would try wss first, which the proxy does not speak
                Ref.Call(Ref.Get(Ref.Type("PeaksOfArchipelago.PeaksOfArchipelago"), "Instance"), "SaveUserCredentials", target.Slot, target.Uri, target.Password);
                __state = true;
            }
            catch (Exception e)
            {
                self.Logger.LogError("Could not fill in the login screen: " + Ref.Describe(e) + ". Connect in the game as usual.");
            }
        }

        static void After(object __instance, bool __state)
        {
            if (!__state) return;
            if (!Ref.Alive(Ref.Get(__instance, "panel")))
            {
                // the mod builds the screen again the next time the main menu loads
                self.Logger.LogInfo("No login screen in this menu. Waiting for the next one.");
                return;
            }
            Later.Run(self.Logger, 1.5f, 20f, () => true, () => Connect(__instance));
        }

        static void Connect(object login)
        {
            // the screen goes once the mod is connected; isConnecting while the button's login runs
            if (!Ref.Alive(Ref.Get(login, "panel")) || (bool)Ref.Get(login, "isConnecting"))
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
            Ref.Call(login, "OnConnectClickedAsync");
        }
    }
}
