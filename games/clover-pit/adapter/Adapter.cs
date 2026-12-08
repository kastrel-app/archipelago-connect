// Connects the CloverPit Archipelago mod to the multiworld Kastrel set, without typing into the
// mod's connect panel. The mod puts that panel up when the main menu opens and again when the
// connection is lost; F8 opens and closes it. Each time the panel comes up and the mod is neither
// connected nor connecting, this fills in the data from Kastrel and does what the panel's Connect
// button does. The panel stays open, as after a click on the button; F8 closes it.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.CloverPit
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("cloverpit.archipelago", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        // the panel that is up now was looked at already; it gets one try, like one click
        static bool seen;

        void Awake()
        {
            self = this;
            seen = false;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            // where the mod draws its panel and handles the click on Connect
            var gui = AccessTools.Method("APConnectUI:OnGUI");
            if (gui == null)
            {
                Logger.LogWarning("APConnectUI.OnGUI not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(gui, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static void After(object __instance)
        {
            if (target == null) return;
            try
            {
                Connect(__instance);
            }
            catch (Exception e)
            {
                // this runs several times a frame: once is enough
                target = null;
                self.Logger.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
            }
        }

        static void Connect(object panel)
        {
            var state = Ref.Type("APState");
            if (!(bool)Ref.Get(state, "IsAPUIOpen"))
            {
                seen = false;
                return;
            }
            if (seen) return;
            seen = true;
            // also when the player opens the panel during a run to read the log: nothing to say then
            if ((bool)Ref.Get(state, "IsConnected") || (bool)Ref.Get(panel, "isConnecting")) return;
            if (!target.IsReachable(1000))
            {
                // the player connects by hand now, and stays where they connected
                target = null;
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // ws:// spelled out: the mod hands the host field to the client as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak
            Ref.Set(panel, "host", target.Uri);
            Ref.Set(panel, "slotName", target.Slot);
            Ref.Set(panel, "password", target.Password);
            Ref.Call(panel, "StartConnect");
        }
    }
}
