// Connects SoulstoneArchipelago, the Archipelago mod for Soulstone Survivors, to the multiworld
// Kastrel set, without the mod's F8 panel. On the mod's first frame, where its own auto connect
// runs, it does what the panel's connect button does with the data from Kastrel. The mod keeps
// that connection and retries it by itself, so this happens once a game.
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.SoulstoneSurvivors
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("soulstone.ap.bridge", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BasePlugin
    {
        static Adapter self;
        static KastrelConnection target;

        public override void Load()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Log.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            // the Update of the mod's runtime, which runs the mod's own auto connect on its first frame
            var later = Frame.Hook(new Harmony(MyPluginInfo.PLUGIN_GUID), Log, "SoulstoneAP.ApRuntime:Update");
            if (later == null) return;
            later.Run(0, 20, () => Runtime != null, Connect);
            Log.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Runtime { get { return Ref.Get(Ref.Type("SoulstoneAP.ApRuntime"), "Instance"); } }

        static void Connect()
        {
            var runtime = Runtime;
            // the button splits "host:port" at the colon and passes host and port on, so the host goes
            // without a scheme; the mod tries ws first for 127.0.0.1
            var address = target.Host + ":" + target.Port;
            // the mod's own auto connect may have started on this frame, to the address it saved: that
            // one stays only when it is Kastrel's, otherwise Connect below stops it and starts over
            if ((bool)Ref.Get(runtime, "IsRunning") && (string)Ref.Get(runtime, "ServerLabel") == address)
            {
                self.Log.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Log.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Log.LogInfo("Connecting to " + address + " as " + target.Slot + ".");
            // what the button saves first: the login takes slot and password from these entries, not
            // from the arguments of Connect
            var mod = Ref.Type("SoulstoneAP.Plugin");
            Ref.Get<ConfigEntry<string>>(mod, "Server").Value = address;
            Ref.Get<ConfigEntry<string>>(mod, "Slot").Value = target.Slot;
            Ref.Get<ConfigEntry<string>>(mod, "Password").Value = target.Password;
            var plugin = Ref.Get<BasePlugin>(mod, "Instance");
            if (plugin != null) plugin.Config.Save();
            Ref.Call(runtime, "Connect", target.Host, target.Port, target.Slot, target.Password);
        }
    }
}
