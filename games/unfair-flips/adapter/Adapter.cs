// Connects the Archipelago mod for Unfair Flips to the multiworld Kastrel set, without the mod's
// F1 connection window. That window's connect button is only safe once the game's coin is up,
// because the mod reaches for the coin and the panels as soon as the login succeeds. So when the
// coin starts (the mod's own patch on it runs) and the mod is neither connected nor connecting,
// it does what that button does with the data from Kastrel. The game is single player. The mod
// never drops the connection on its own, so once is enough.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.UnfairFlips
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("UnfairFlipsAPMod", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod's postfix on the coin's Start, which runs once the game scene is up
            var start = AccessTools.Method("UnfairFlipsAPMod.GameHandler+CoinFlip_Patch:Start_Postfix");
            if (start == null)
            {
                Logger.LogWarning("The mod's coin patch not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(start, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Handler { get { return Ref.Get(Ref.Type("UnfairFlipsAPMod.UnfairFlipsAPMod"), "ArchipelagoHandler"); } }

        static void After()
        {
            Later.Run(self.Logger, 1f, 20f, () => Ref.Alive(Handler), Connect);
        }

        static void Connect()
        {
            var handler = Handler;
            if ((bool)Ref.Get(handler, "IsConnected") || (bool)Ref.Get(handler, "IsConnecting"))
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
            // speak. With a port in the address the library leaves the number aside.
            // Only the button's calls, not the window's fields: what the player typed there stays.
            Ref.Call(handler, "CreateSession", target.Uri, target.Port, target.Slot, target.Password);
            Ref.Call(handler, "Connect");
        }
    }
}
