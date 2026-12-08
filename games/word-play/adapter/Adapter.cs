// Connects the Archipelago mod for Word Play to the multiworld Kastrel set, without typing in the
// mod's Archipelago panel on the title screen. The mod builds that panel whenever the title
// screen loads and it is not connected. Then the adapter fills in the panel's fields with the
// data from Kastrel and does what its Connect button does. The mod keeps its connection until
// the game closes, so once connected there is nothing more to do. The game has one player, so
// every game connects.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.WordPlay
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("TechnicalityCreations.WPArchipelagoMod", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        // where the mod puts its fields and reads them back when Connect is pressed
        const string Panel = "Canvas - Main/Title Screen/Archipelago Panel/Options/";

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
            // the mod's scene callback, which builds the panel on the title screen
            var title = AccessTools.Method("WPArchipelagoMod.Mod:SetUpTitleScreenUI");
            if (title == null)
            {
                Logger.LogWarning("Mod.SetUpTitleScreenUI not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(title, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Mod { get { return Ref.Type("WPArchipelagoMod.Mod"); } }

        // the mod sets its session before connecting and drops it again when that fails
        static bool Connected { get { return Ref.Get(Mod, "Session") != null; } }

        static object Field(string name)
        {
            var go = Ref.Call(Ref.Type("UnityEngine.GameObject"), "Find", Panel + name);
            return Ref.Alive(go) ? Ref.Call(go, "GetComponent", Ref.Type("TMPro.TMP_InputField")) : null;
        }

        static void After(object __instance)
        {
            if (target == null) return;
            // the mod ignores the first two scene changes and builds nothing in the game itself
            if ((int)Ref.Get(__instance, "attempt") <= 2 || Ref.Get(Mod, "CurrentScene").ToString() != "Title") return;
            Later.Run(self.Logger, 0.5f, 5f, () => Connected || Ref.Alive(Field("Host")), Connect);
        }

        static void Connect()
        {
            if (Connected)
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
            // The mod hands Host + ":" + Port to the client library as it is. So the scheme goes in
            // front of the host and the port into its own field, which makes ws://host:port again.
            // Without a scheme the library would try wss first, which Kastrel's proxy does not speak.
            Ref.Set(Field("Host"), "text", "ws://" + target.Host);
            Ref.Set(Field("Port"), "text", target.Port.ToString());
            Ref.Set(Field("Password"), "text", target.Password);
            Ref.Set(Field("Slot"), "text", target.Slot);
            Ref.Call(Mod, "ConnectToMultiworld");
        }
    }
}
