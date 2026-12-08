// Connects the Archipelago mod for Content Warning to the multiworld Kastrel set, without the
// mod's panel in the main menu. The panel's fields write address, port, slot and password into
// the mod's settings, and its connect button connects with what is there. So whenever the mod has
// built that panel and is neither connected nor connecting, the adapter puts the data from Kastrel
// into the settings and calls what the button calls. Every player's game connects, not only the
// host's: each one gets its items and upgrades over its own connection.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.ContentWarning
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("automagic.cw-archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod builds its panel three seconds after the main menu opened, every time
            var panel = AccessTools.Method("ContentWarningArchipelago.UI.APConnectionPanelUI:Awake");
            if (panel == null)
            {
                Logger.LogWarning("APConnectionPanelUI.Awake not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(panel, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Plugin { get { return Ref.Type("ContentWarningArchipelago.Plugin"); } }

        static void After(object __instance)
        {
            if (target == null) return;
            var panel = __instance;
            // the mod makes its client in its Start, long before any menu; then this runs at once
            Later.Run(self.Logger, 0f, 20f, () => Ref.Get(Plugin, "connection") != null, () => Connect(panel));
        }

        static void Connect(object panel)
        {
            if ((bool)Ref.Get(Ref.Get(Plugin, "connection"), "connected") || (bool)Ref.Get(Plugin, "isConnecting"))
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
            var config = Ref.Get(Plugin, "APConfig");
            // The panel splits "address:port" at the last colon, and the client library adds the
            // port to the address again. A scheme in front survives both, and it has to be there:
            // without one the library tries wss first, which Kastrel's proxy does not speak.
            Ref.Set(Ref.Get(config, "address"), "Value", "ws://" + target.Host);
            Ref.Set(Ref.Get(config, "port"), "Value", target.Port);
            Ref.Set(Ref.Get(config, "slot"), "Value", target.Slot);
            Ref.Set(Ref.Get(config, "password"), "Value", target.Password);
            // the panel filled its fields before this; show what is used now
            if (Ref.Alive(panel)) Ref.Call(panel, "PopulateFromConfig");
            Ref.Call(Plugin, "Connect");
        }
    }
}
