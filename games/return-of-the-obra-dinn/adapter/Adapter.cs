// Connects ObraDinnArchipelago, the Archipelago mod for Return of the Obra Dinn, to the multiworld
// Kastrel set, without typing on the mod's "New Connection" page. Kastrel takes the place of the
// Obra Dinn Client the mod normally connects to on this computer. Whenever that page opens and the
// mod is neither connected nor connecting, the adapter fills in the data from Kastrel and connects
// the way the page's connect button does. Picking an existing save stays with the player: the mod
// keeps one save per connection and loads or starts it as soon as the login succeeds.
using System.Collections;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.ObraDinn
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("ObraDinnArchipelago", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Components = "ObraDinnArchipelago.Components.";

        static Adapter self;
        static KastrelConnection target;
        static object saves;

        void Awake()
        {
            self = this;
            saves = null;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            // the list of saves opens first; its "New Connection" button opens the connect page
            var list = AccessTools.Method(Components + "ConnectionsPanel:OnEnable");
            var page = AccessTools.Method(Components + "NewConnectionPanel:OnEnable");
            if (list == null || page == null)
            {
                Logger.LogWarning("The mod's connect page not found. Connect in the game as usual.");
                return;
            }
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            harmony.Patch(list, postfix: new HarmonyMethod(typeof(Adapter), nameof(Listed)));
            harmony.Patch(page, postfix: new HarmonyMethod(typeof(Adapter), nameof(Opened)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static void Listed(object __instance)
        {
            saves = __instance;
        }

        static void Opened(object __instance)
        {
            // no delay: the page is filled in with the mod's defaults when OnEnable returns, and a
            // moment later the player could have left it with Escape already
            Later.Run(self.Logger, 0f, 5f,
                () => Ref.Alive(__instance) && Ref.Alive(Ref.Get(__instance, "_addressInput")) && Ref.Alive(saves),
                () => Connect(__instance));
        }

        static void Connect(object page)
        {
            var client = Ref.Type("ObraDinnArchipelago.Archipelago.ArchipelagoClient");
            if ((bool)Ref.Get(client, "IsConnected") || (bool)Ref.Get(client, "IsConnecting"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            // the page shows what the button would parse: it splits the address at ':' and reads
            // the second part as the port number
            Ref.Set(Ref.Get(page, "_addressInput"), "text", target.Host + ":" + target.Port);
            Ref.Set(Ref.Get(page, "_slotInput"), "text", target.Slot);
            Ref.Set(Ref.Get(page, "_passwordInput"), "text", target.Password);
            if (HasSave())
            {
                // the button asks before it starts a second save for the same slot and password,
                // so the adapter does not start one either; Connect on the page still works
                self.Logger.LogInfo("A save for " + target.Slot + " exists already. Pick it, or press Connect for a new one.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // host and port apart, as the button passes them after splitting the address, and not
            // target.Uri: the mod builds ws://host:port/ itself, so the connection is plain ws
            Ref.Call(client, "ConnectAsync", target.Host, target.Port, target.Slot, target.Password);
        }

        /// <summary>The button's own check: a save in the list with the same slot and password.</summary>
        static bool HasSave()
        {
            var list = (IDictionary)Ref.Get(saves, "dataList");
            foreach (var file in list.Values)
            {
                var data = Ref.Get(file, "Data");
                if ((string)Ref.Get(data, "slotName") == target.Slot && (string)Ref.Get(data, "password") == target.Password) return true;
            }
            return false;
        }
    }
}
