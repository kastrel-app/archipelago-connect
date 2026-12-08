// Connects the Archipelago mod for Bomb Rush Cyberfunk to the multiworld Kastrel set, without
// typing into the mod's menu. The mod connects per save: the Archipelago button next to a save
// opens a menu with name, address and password for that save. Whenever that menu opens and the
// mod is not connected, the adapter does what the menu's check mark does, for the same save, with
// the data from Kastrel. The mod itself disconnects when the player quits to the main menu; the
// next click on a save's Archipelago button connects again.
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.BRC
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("trpg.brc.archipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            // no look at the role: the game is single-player, every game connects
            target = c;
            var menu = AccessTools.Method("Archipelago.BRC.UIManager:ShowMenu");
            if (menu == null)
            {
                Logger.LogWarning("UIManager.ShowMenu not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(menu, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Mod { get { return Ref.Get(Ref.Type("Archipelago.BRC.Core"), "Instance"); } }

        /// <summary>After a click on a save's Archipelago button: the mod opened its menu, or refused to.</summary>
        static void After(object APButton)
        {
            if (target == null) return;
            // a moment later, so the menu is drawn before the login holds the game up
            Later.Run(self.Logger, 0.1f, 5f, () => Ref.Alive(Mod), () => Connect(APButton));
        }

        static void Connect(object button)
        {
            var mod = Mod;
            var multiworld = Ref.Get(mod, "Multiworld");
            if ((bool)Ref.Get(multiworld, "Authenticated"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            // a save made without Archipelago: the mod opens no menu for it, there is no check mark
            if (Ref.Get(button, "CurrentState").ToString() == "Vanilla") return;
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // The check mark's call: the save the menu is open for, name, address, password.
            // ws:// spelled out: the mod hands the address to the client as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak.
            var slot = Ref.Get(Ref.Get(mod, "UIManager"), "connectingSlot");
            if (!(bool)Ref.Call(multiworld, "Connect", slot, target.Slot, target.Uri, target.Password))
                self.Logger.LogWarning("The mod could not connect. Its menu shows the reason.");
        }
    }
}
