// Connects {{mod}} to the multiworld Kastrel set.
// List every mod member used through Ref in adapter.json "requires", the hooked method too.
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace {{namespace}}
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("TODO: the mod's BepInPlugin GUID", BepInDependency.DependencyFlags.HardDependency)]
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
            // TODO: a method of the mod that runs every frame, such as the Update of one of its MonoBehaviours
            var later = Frame.Hook(new Harmony(MyPluginInfo.PLUGIN_GUID), Log, "TODO.Type:Update");
            if (later == null) return;
            later.Run(1, 20, () => true, Connect);
            Log.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static void Connect()
        {
            if (!target.IsReachable(1000))
            {
                self.Log.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            // TODO: do what the mod's connect button does with target.Host, target.Port, target.Slot, target.Password
        }
    }
}
