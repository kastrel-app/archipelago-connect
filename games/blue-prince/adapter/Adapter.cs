// Connects BluePrinceArchipelago, the Archipelago mod for Blue Prince, to the multiworld Kastrel
// set, without the mod's console. The console's connect button works from the first frame the
// console is drawn, in the main menu or in a run, for a new seed or a continued one: what cannot be
// done yet the mod queues until the day starts. So on the console's first frame this does what the
// button does with the data from Kastrel. The mod never drops the connection on purpose, so this
// happens once a game.
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.BluePrince
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.Yascob.BluePrinceArchipelago", BepInDependency.DependencyFlags.HardDependency)]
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
            // the mod's console, drawn on every GUI event by its ModInstance; the connect button is in there
            var later = Frame.Hook(new Harmony(MyPluginInfo.PLUGIN_GUID), Log, "BluePrinceArchipelago.Archipelago.ArchipelagoConsole:OnGUI");
            if (later == null) return;
            later.Run(0, 20, () => Client != null, Connect);
            Log.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        static object Client { get { return Ref.Get(Ref.Type("BluePrinceArchipelago.Plugin"), "ArchipelagoClient"); } }

        static void Connect()
        {
            var client = Client;
            var type = Ref.Type("BluePrinceArchipelago.Archipelago.ArchipelagoClient");
            // the mod connects on the main thread and waits there for the login, so between two frames
            // it is never connecting, only connected or not
            if ((bool)Ref.Get(type, "Authenticated"))
            {
                self.Log.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Log.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Log.LogInfo("Connecting to " + target.Uri + " as " + target.Slot + ".");
            // the console's text fields write straight into the mod's server data; the address goes
            // unchanged to ArchipelagoSessionFactory.CreateSession(string), which keeps a ws:// scheme
            // and the port in it, so the library does not try wss first
            var data = Ref.Get(type, "ServerData");
            Ref.Set(data, "Uri", target.Uri);
            Ref.Set(data, "SlotName", target.Slot);
            Ref.Set(data, "Password", target.Password);
            // then the button saves them and connects
            var details = Ref.New("BluePrinceArchipelago.Models.ConnectionData");
            Ref.Set(details, "Uri", target.Uri);
            Ref.Set(details, "SlotName", target.Slot);
            Ref.Set(details, "Password", target.Password);
            Ref.Call(Ref.Type("BluePrinceArchipelago.Utils.State"), "UpdateServerDetails", details);
            Ref.Call(client, "Connect");
        }
    }
}
