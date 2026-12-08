// Connects Bunject Archipelago, the Archipelago mod for Paquerette Down the Bunburrows, to the
// multiworld Kastrel set, without typing into its page of the Bunject window. The first time that
// page is drawn on the title screen and the mod is not connected, it fills in the page's fields
// with the data from Kastrel and does what the page's Connect button does. Connecting loads the
// Archipelago save, so it does this once per game start: a player who quits to the main menu (where
// the mod disconnects on purpose) wants to stay there, and connects again with the button.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.Bunject_Archipelago
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("sergedev.bunject.archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            var draw = AccessTools.Method("Bunject.Archipelago.UI.ArchipelagoMenu:DrawMenuOptions");
            if (draw == null)
            {
                Logger.LogWarning("ArchipelagoMenu.DrawMenuOptions not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(draw, postfix: new HarmonyMethod(typeof(Adapter), nameof(Drawn)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static Type Plugin { get { return Ref.Type("Bunject.Archipelago.ArchipelagoPlugin"); } }

        static void Drawn(object __instance)
        {
            var c = target;
            if (c == null) return;
            // once per game start, see above; the page is drawn several times each frame
            target = null;
            Later.Run(self.Logger, 1f, 20f, () => Ref.Get(Plugin, "Instance") != null, () => Connect(__instance, c));
        }

        static void Connect(object menu, KastrelConnection c)
        {
            if (Ref.Get(Ref.Get(Plugin, "Instance"), "ArchipelagoClient") != null)
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!c.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
            // ws:// spelled out: the mod hands the Host field to the client library as it is, and
            // without a scheme the client would try wss first, which Kastrel's proxy does not speak
            Ref.Set(menu, "Uri", c.Uri);
            Ref.Set(menu, "SlotName", c.Slot);
            Ref.Set(menu, "Password", c.Password);
            ((Action)Ref.Get(menu, "OnConnect"))();
        }
    }
}
