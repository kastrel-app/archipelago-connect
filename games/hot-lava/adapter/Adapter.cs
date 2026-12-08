// Connects the Hot Lava Archipelago plugin to the multiworld Kastrel set, without its Archipelago
// menu. When the mod builds that menu (in the main menu's hamburger menu or in a pause menu) and is
// neither connected nor connecting, it does what the menu's connect button does with the data from
// Kastrel. The mod only disconnects when the player presses Disconnect, so once it is connected the
// adapter leaves it alone for the rest of the game.
using System;
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.HotLava
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("HotLavaArchipelagoPlugin", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        static Task pending;
        static volatile bool done;

        void Awake()
        {
            self = this;
            pending = null;
            done = false;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            var found = false;
            // the mod builds its Archipelago menu in the main menu and in every pause menu
            foreach (var name in new[] { "InstallArchipelagoButton", "InstallModsButton" })
            {
                var build = AccessTools.Method("HotLavaArchipelagoPlugin.UI.ModsMenuFactory:" + name);
                if (build == null) continue;
                harmony.Patch(build, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
                found = true;
            }
            if (!found)
            {
                Logger.LogWarning("The mod's Archipelago menu not found. Connect in the game as usual.");
                return;
            }
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static Type Multiworld { get { return Ref.Type("HotLavaArchipelagoPlugin.Archipelago.Multiworld"); } }

        static void After()
        {
            if (target == null || done) return;
            // the mod's settings are bound at the end of its Awake
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Get(Ref.Type("HotLavaArchipelagoPlugin.Plugin"), "ConfigArchipelagoHost") != null, Connect);
        }

        static void Connect()
        {
            var multiworld = Multiworld;
            if ((bool)Ref.Get(multiworld, "Connected"))
            {
                done = true;
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (pending != null && !pending.IsCompleted)
            {
                self.Logger.LogInfo("The mod is still connecting.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // the button hands the typed host to the client library as it is, with the port as a
            // number. The library keeps a ws:// address with a port as it is; a bare host would make
            // it try wss first, which Kastrel's proxy does not speak. An empty password goes as null,
            // like the button's.
            var args = new object[] { target.Uri, target.Port, target.Slot, string.IsNullOrEmpty(target.Password) ? null : target.Password };
            var log = self.Logger;
            // on a worker thread, like the button
            pending = Task.Run(async () =>
            {
                try
                {
                    await (Task)Ref.Call(multiworld, "ConnectDirect", args);
                    if ((bool)Ref.Get(multiworld, "Connected")) done = true;
                }
                catch (Exception e)
                {
                    log.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
                }
            });
        }
    }
}
