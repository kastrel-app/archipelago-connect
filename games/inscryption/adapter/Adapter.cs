// Connects ArchipelagoMod, the Archipelago mod for Inscryption, to the multiworld Kastrel set,
// without typing on the mod's connect screen. The mod shows that screen once the player picked a
// save file or named a new one. Whenever it opens and the mod is neither connected nor
// connecting, the adapter fills in the data from Kastrel and does what the connect button does.
// Picking the save stays with the player: the mod keeps one save per multiworld.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Inscryption
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("ballininc.inscryption.archipelagomod", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Screen = "Archipelago_Inscryption.Components.ArchipelagoUI";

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
            // the two ways onto the connect screen: a save was picked, or a new one got its name
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            foreach (var name in new[] { "OnSaveFileSelected", "OnFileNameConfirmed" })
            {
                var opened = AccessTools.Method(Screen + ":" + name);
                if (opened == null) Logger.LogWarning("ArchipelagoUI." + name + " not found. Connect in the game as usual.");
                else harmony.Patch(opened, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            }
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static void After(object __instance)
        {
            // no delay: the screen is up and filled in when the mod's method returns, and a moment
            // later the player could have gone back to the save files already
            Later.Run(self.Logger, 0f, 5f,
                () => Ref.Alive(__instance) && Ref.Alive(Ref.Get(__instance, "hostNameInputField")),
                () => Connect(__instance));
        }

        static void Connect(object screen)
        {
            var client = Ref.Type("Archipelago_Inscryption.Archipelago.ArchipelagoClient");
            if ((bool)Ref.Get(client, "IsConnected") || (bool)Ref.Get(client, "IsConnecting"))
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
            // ws:// spelled out: the mod hands address and port to the client library as they are,
            // and without a scheme the library would try wss first, which Kastrel's proxy does not
            // speak. The library keeps a port that is in the address; the button still parses the
            // port field as a number, so that gets the port too.
            Ref.Set(Ref.Get(screen, "hostNameInputField"), "text", target.Uri);
            Ref.Set(Ref.Get(screen, "portInputField"), "text", target.Port.ToString());
            Ref.Set(Ref.Get(screen, "slotNameInputField"), "text", target.Slot);
            Ref.Set(Ref.Get(screen, "passwordInputField"), "text", target.Password);
            Ref.Call(screen, "OnConnectButtonPressed");
        }
    }
}
