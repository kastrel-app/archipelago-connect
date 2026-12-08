// Connects the Archipelago mod for Smushi Come Home to the multiworld Kastrel set, without typing
// into the mod's connection screen. The mod shows that screen when the player presses start in the
// main menu and is not connected; right after it was built, the adapter does what its connect
// button does with the data from Kastrel. The mod then opens the save of that slot itself. When the
// connection is lost, the next press of start builds the screen again, and it connects again.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Smushi
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("SmushiAPClient", BepInDependency.DependencyFlags.HardDependency)]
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
            var menu = AccessTools.Method("Smushi_AP_Client.LoginHandler:CreateMenu");
            if (menu == null)
            {
                Logger.LogWarning("LoginHandler.CreateMenu not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(menu, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Login { get { return Ref.Get(Ref.Type("Smushi_AP_Client.PluginMain"), "LoginHandler"); } }

        static object Handler { get { return Ref.Type("Smushi_AP_Client.ArchipelagoHandler"); } }

        static void After()
        {
            if (target == null) return;
            // a moment later, so the menu is done before the mod loads the save on success
            Later.Run(self.Logger, 0.5f, 10f, () => Ref.Alive(Login), Connect);
        }

        static void Connect()
        {
            if ((bool)Ref.Get(Handler, "IsConnected") || (bool)Ref.Get(Handler, "IsConnecting"))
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
            var login = Login;
            // The mod hands Server and int.Parse(Port) to CreateSession(hostname, port). The client
            // library keeps a ws:// address as it is and adds the port only when the address has
            // none, so ws://127.0.0.1:port goes through unchanged. Without a scheme it would try wss
            // first, which Kastrel's proxy does not speak.
            Ref.Set(login, "Server", target.Uri);
            Ref.Set(login, "Port", target.Port.ToString());
            Ref.Set(login, "Slot", target.Slot);
            Ref.Set(login, "Password", target.Password);
            Ref.Call(login, "Connect");
        }
    }
}
