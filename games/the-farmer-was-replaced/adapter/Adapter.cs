// Connects the Archipelago mod for The Farmer Was Replaced to the multiworld Kastrel set, without
// its settings window. The mod drops the connection on purpose whenever a save is loaded, so the
// player can only connect once a save is up. After every load of an Archipelago save, when the mod
// is neither connected nor connecting, it does what the window's Submit button does with the data
// from Kastrel.
using System.Threading;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.TFWR
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("TFWRArchipelago", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;

        // saves loaded so far, and the last one a connection was planned for
        static int loads;
        static int planned;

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
            planned = Volatile.Read(ref loads);
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            harmony.Patch(AccessTools.Method("com.seadoggie.TFWRArchipelago.Service.GameService:Load"),
                postfix: new HarmonyMethod(typeof(Adapter), nameof(Loaded)));
            harmony.Patch(AccessTools.Method("com.seadoggie.TFWRArchipelago.UI.ArchipelagoSettingsGUI:OnGUI"),
                postfix: new HarmonyMethod(typeof(Adapter), nameof(Tick)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        // The mod loads saves on a worker thread (GameManager.Load), so only count here.
        static void Loaded()
        {
            Interlocked.Increment(ref loads);
        }

        // The settings window's OnGUI runs on Unity's thread every frame: plan the connection there.
        static void Tick(object __instance)
        {
            var n = Volatile.Read(ref loads);
            if (target == null || n == planned) return;
            planned = n;
            Later.Run(self.Logger, 1.5f, 20f, () => Ref.Alive(__instance), () => Connect(__instance, n));
        }

        static void Connect(object gui, int n)
        {
            if (n != Volatile.Read(ref loads))
            {
                self.Logger.LogInfo("Another save was loaded meanwhile. Connecting after that one.");
                return;
            }
            var plugin = Ref.Get(Ref.Type("com.seadoggie.TFWRArchipelago.Plugin"), "Instance");
            if (!(bool)Ref.Get(plugin, "Enabled"))
            {
                self.Logger.LogInfo("This save is not an Archipelago save. Nothing to connect.");
                return;
            }
            var state = Ref.Get(gui, "_state").ToString();
            if (state == "Connected" || state == "Connecting")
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
            // ws:// spelled out: the mod hands the address to CreateSession as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak. The port
            // is kept as a number too, the mod parses it before connecting.
            Ref.Set(gui, "_archUrl", target.Uri);
            Ref.Set(gui, "_archPort", target.Port.ToString());
            Ref.Set(gui, "_archUsername", target.Slot);
            Ref.Set(gui, "_archPassword", target.Password);
            Ref.Call(gui, "SaveChanges");
        }
    }
}
