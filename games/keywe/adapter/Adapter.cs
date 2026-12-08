// Connects KeyWe Archipelago to the multiworld Kastrel set, without filling in the mod's login
// window. The mod turns a message window of the game into that login whenever one opens while it is
// not connected: on the start screen, and later if the connection was lost. Each time it has built
// the login, this does what the window's Connect button does with the data from Kastrel. Both
// players of a game connect, each from their own game, so the role does not matter here.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.KeyWe
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("keywe_ap_client", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Login = "KeyWe_AP_Client.LoginMenuHandler";
        const string Window = Login + "+MessageWindow_Patch";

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
            var built = AccessTools.Method(Window + ":Opened_Postfix");
            if (built == null)
            {
                Logger.LogWarning("The mod's login window was not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(built, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static bool Busy
        {
            get
            {
                var mod = Ref.Type("KeyWe_AP_Client.ArchipelagoHandler");
                return (bool)Ref.Get(mod, "IsConnected") || (bool)Ref.Get(mod, "IsConnecting");
            }
        }

        // __0 is the window the mod was called for: the patched method is static, so Harmony has
        // no instance to hand over, and the mod's own parameter is called __instance
        static void After(object __0)
        {
            if (target == null) return;
            // connected or connecting: the mod left the game's message as it was, there is no login
            if (Busy) return;
            var window = __0;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Alive(window), () => Connect(window));
        }

        static void Connect(object window)
        {
            if (Busy)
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
            // what the window's four fields would hold. ws:// spelled out: the mod hands the server
            // text to the client library as it is, with the port as a number beside it, and without
            // a scheme the library would try wss first, which Kastrel's proxy does not speak. The
            // library only adds the port where the text has none. The port field is a ushort.
            var login = Ref.Type(Login);
            Ref.Set(login, "_server", target.Uri);
            Ref.Set(login, "_port", (ushort)target.Port);
            Ref.Set(login, "_slotName", target.Slot);
            Ref.Set(login, "_password", target.Password);
            // the Connect button: the mod's prefix on the window's OnYupSelected. It saves the four
            // values, logs in and closes the window once that worked.
            Ref.Call(Ref.Type(Window), "Yup_Prefix", window);
        }
    }
}
