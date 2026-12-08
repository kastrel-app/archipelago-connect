// Connects EasyDeliveryAP, the Archipelago mod for Easy Delivery Co., to the multiworld Kastrel
// set, without the mod's connect box. When a save is opened from the title screen, the mod itself
// connects to the address it stored in that save. At that moment, if the mod is neither connected
// nor connecting, the adapter does what the box's connect button does with the data from Kastrel,
// in place of the stored address. Not earlier: on the title screen the mod does not know yet which
// items the save already got, and a connection made there hands them all out again. The mod keeps
// its connection when the player goes back to the title screen; after a lost one, the next save
// opened is connected again.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.EasyDeliveryCo
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.aeromaze.easyDeliveryAP", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        const string Client = "EasyDeliveryAP.Archipelago.ArchipelagoClient";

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
            // every game connects by itself, so the role does not matter
            target = c;
            var opened = AccessTools.Method("EasyDeliveryAP.APData:SaveConnectionOrConnect");
            if (opened == null)
            {
                Logger.LogWarning("APData.SaveConnectionOrConnect not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(opened, prefix: new HarmonyMethod(typeof(Adapter), nameof(Before)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        /// <summary>False keeps the mod from connecting to the address in the save on top of ours.</summary>
        static bool Before()
        {
            try { return !Connect(); }
            catch (Exception e)
            {
                self.Logger.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
                return true;
            }
        }

        static bool Connect()
        {
            var client = Ref.Get(Ref.Type("EasyDeliveryAP.EasyDeliveryAP"), "ArchipelagoClient");
            // connected: the mod stores the connection in the save here, also right after every
            // login, and then not on Unity's thread. A session without a login is still connecting.
            if ((bool)Ref.Get(Ref.Type(Client), "Authenticated") || Ref.Get(client, "session") != null) return false;
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return false;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // ws:// spelled out: the mod hands the address to the client library as it is, and
            // without a scheme the library would try wss first, which Kastrel's proxy does not speak
            var data = Ref.Get(Ref.Type(Client), "ServerData");
            Ref.Set(data, "Uri", target.Uri);
            Ref.Set(data, "SlotName", target.Slot);
            Ref.Set(data, "Password", target.Password);
            Ref.Call(client, "Connect");
            return true;
        }
    }
}
