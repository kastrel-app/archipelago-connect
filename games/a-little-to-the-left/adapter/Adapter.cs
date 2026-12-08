// Connects the Archipelago mod for A Little to the Left to the multiworld Kastrel set, without the
// mod's Archipelago dialog. The mod connects by itself at the end of its Load, to the address it
// saved; this runs right after that, in the adapter's own Load, and does what the dialog's connect
// button does with the data from Kastrel. The mod keeps that connection and retries it by itself,
// so this happens once a game and needs nothing that runs every frame.
using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.ALTTL
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("droha.alttl.archipelago", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BasePlugin
    {
        public override void Load()
        {
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Log.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            try
            {
                var mod = Ref.Type("ALTTLArchipelago.Plugin");
                // the mod's own connect at launch may be on its way already: it stays only when it goes
                // to Kastrel's address, otherwise ConnectNow below drops it and starts over
                if ((bool)Ref.Get(mod, "IsConnected")
                    || (bool)Ref.Get(mod, "IsConnecting") && (string)Ref.Get(mod, "HostSetting") == c.Host && (int)Ref.Get(mod, "PortSetting") == c.Port)
                {
                    Log.LogInfo("The mod is connected already.");
                    return;
                }
                if (!c.IsReachable(1000))
                {
                    Log.LogWarning("Kastrel is not running. Connect in the game as usual.");
                    return;
                }
                Log.LogInfo("Connecting to " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
                // the button splits the address at its last colon and passes host and port on: the
                // mod first opens a plain TCP connection to the host, so it goes without a scheme
                Ref.Call(mod, "ApplySettings", c.Host, c.Port, c.Slot, c.Password);
                Ref.Call(mod, "ConnectNow");
            }
            catch (Exception e)
            {
                Log.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
            }
        }
    }
}
