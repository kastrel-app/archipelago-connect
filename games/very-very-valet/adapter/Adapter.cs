// Connects Parkipelago, the Archipelago mod for Very Very Valet, to the multiworld Kastrel set,
// without typing into the mod's connect screen. The mod turns the game's save select screen into
// that screen; when it shows and the mod is neither connected nor connecting, the adapter does what
// its "Connect!" button does with the data from Kastrel: a session to the address, the login, and
// once logged in the save slot and on into the game. Couch co-op runs in one game, so every game
// connects. The mod never drops the connection on purpose.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.VeryVeryValet
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("very_very_valet_ap_client", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        static Action entered;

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
            var show = AccessTools.Method("VeryVeryValetAPClient.Hooks.ScreenUI_SaveSelect_Patches:OnScreenShow");
            if (show == null)
            {
                Logger.LogWarning("The mod's connect screen not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(show, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Handler { get { return Ref.Get(Ref.Type("VeryVeryValetAPClient.PluginMain"), "ArchipelagoHandler"); } }

        // by position: the mod's own parameter is called __instance, which Harmony would take for
        // the instance of the static method it belongs to
        static void After(object __0, bool __1)
        {
            if (target == null || !__1) return;
            var screen = __0;
            Later.Run(self.Logger, 1f, 20f, () => Ref.Alive(Handler), () => Connect(screen));
        }

        static void Connect(object screen)
        {
            var handler = Handler;
            // Server is set when a session is made, connectionFinished once the login has an answer
            if ((bool)Ref.Get(handler, "IsConnected")
                || (Ref.Get(handler, "Server") != null && !(bool)Ref.Get(handler, "connectionFinished")))
            {
                self.Logger.LogInfo("The mod is connected or connecting already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // ws:// spelled out: the mod hands the typed address to the client library as it is,
            // and without a scheme the library would try wss first, which Kastrel's proxy does not
            // speak. Unlike the button the adapter does not save the address for the screen's next
            // showing: the proxy's port changes, and the player's own server stays in the field.
            Ref.Call(handler, "CreateSession", target.Uri, target.Slot, target.Password);
            // one at a time: the one of an attempt whose login failed would go on a second time
            if (entered != null) Ref.Call(handler, "remove_OnConnected", entered);
            Action mine = null;
            mine = () =>
            {
                Ref.Call(handler, "remove_OnConnected", mine);
                Try(() => Enter(screen));
            };
            entered = mine;
            Ref.Call(handler, "add_OnConnected", mine);
            Ref.Call(handler, "Connect");
        }

        // what the button does once logged in: the mod's save slot, then on into the game
        static void Enter(object screen)
        {
            Ref.Call(Ref.Type("PlayerSave"), "SetActiveSlot", 1, (Action)(() => Try(() => FinishSelect(screen))));
        }

        static void FinishSelect(object screen)
        {
            // the mod calls _finishSelect(0); the decompiled call does not show whether the game
            // has that as a method or as a delegate field, so either is taken
            var field = AccessTools.Field(screen.GetType(), "_finishSelect");
            if (field != null) ((Delegate)field.GetValue(screen)).DynamicInvoke(0);
            else Ref.Call(screen, "_finishSelect", 0);
        }

        static void Try(Action action)
        {
            try { action(); }
            catch (Exception e) { self.Logger.LogError("Connected, but could not go on: " + Ref.Describe(e) + ". Connect in the game as usual."); }
        }
    }
}
