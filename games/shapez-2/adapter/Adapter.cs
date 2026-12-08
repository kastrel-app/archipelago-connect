// Connects 2hapezipelago, the Archipelago mod for shapez 2, to the multiworld Kastrel set, without
// editing its settings file. The mod has no connect menu: once, while the game starts, it connects
// with the entry of its ConnectionList that ActiveSlot picks. The adapter loads right after it, so
// when the mod is not connected then, the adapter puts the data from Kastrel into those settings
// for a moment, calls what the mod calls, and puts the player's settings back unsaved. Every game
// connects: the mod has no host or lobby. It never drops the connection on purpose.
using System;
using BepInEx;
using BepInEx.Configuration;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Shapez2
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("BlastSlimey.2hapezipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod made its settings and tried its own connection in its Awake, before this one
            Later.Run(Logger, 0f, 20f, () => Ref.Get(Mod("ConfigHandler"), "ConnectionsList") != null, Connect);
        }

        // the mod's types are in no namespace, where the game has types of its own: look in the mod only
        static Type Mod(string name)
        {
            return Ref.Type("_2hapezipelago.Plugin").Assembly.GetType(name, true);
        }

        static void Connect()
        {
            var handler = Mod("ConnectionHandler");
            if (Ref.Get(handler, "Success") != null)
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
            var config = Mod("ConfigHandler");
            var list = (ConfigEntry<string>)Ref.Get(config, "ConnectionsList");
            var active = (ConfigEntry<int>)Ref.Get(config, "ActiveSlot");
            var file = list.ConfigFile;
            var save = file.SaveOnConfigSet;
            var oldList = list.Value;
            var oldActive = active.Value;
            file.SaveOnConfigSet = false;
            try
            {
                // One entry is "slot,,,address,,,password", always all three: the mod reads the
                // password without checking it is there. It hands the address to the client as it
                // is, so ws:// is spelled out; without a scheme the client would try wss first,
                // which Kastrel's proxy does not speak.
                list.Value = target.Slot + ",,," + target.Uri + ",,," + target.Password;
                active.Value = 0;
                Ref.Call(handler, "Connect", self.Logger);
            }
            finally
            {
                // the player's own entries, as they were, and nothing written to the file
                list.Value = oldList;
                active.Value = oldActive;
                file.SaveOnConfigSet = save;
            }
            // the mod does not log why a login failed
            if (Ref.Get(handler, "Success") == null)
                self.Logger.LogWarning("The mod could not log in. Connect in the game as usual.");
        }
    }
}
