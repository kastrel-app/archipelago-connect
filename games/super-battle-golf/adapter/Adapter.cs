// Connects SBG Archipelago, the Archipelago mod for Super Battle Golf, to the multiworld Kastrel
// set, without the apConnect console command. The mod can connect as soon as it is loaded, so once
// its client is there and it is neither connected nor connecting, the adapter runs what the
// command runs with the data from Kastrel. The mod keeps its connection for the whole game and only
// drops it when the player types apDisconnect, so this happens once. Every player's game connects,
// not only the host's: in co-op everyone in the lobby connects to the same slot.
using BepInEx;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.SBG
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.sbg.archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
            // the mod makes its client in its Awake, which ran before this one; nothing to patch
            Later.Run(Logger, 1.5f, 20f, () => Client != null, Connect);
        }

        static object Client { get { return Ref.Get(Ref.Type("SbgArchipelago.Plugin"), "Client"); } }

        static void Connect()
        {
            if (Ref.Get(Client, "State").ToString() != "Disconnected")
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
            // ws:// spelled out: the mod hands the address to the client as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak
            Ref.Call(Ref.Type("SbgArchipelago.Commands.ApCommands"), "ApConnect", target.Uri, target.Slot, target.Password);
        }
    }
}
