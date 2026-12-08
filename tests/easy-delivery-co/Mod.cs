// Stand-ins for the types of EasyDeliveryAP, the Archipelago mod for Easy Delivery Co., that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe easy-delivery-co EasyDeliveryAP.Archipelago.ArchipelagoClient`). Their
// bodies record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace EasyDeliveryAP
{
    public class EasyDeliveryAP : BepInEx.BaseUnityPlugin
    {
        public static Archipelago.ArchipelagoClient ArchipelagoClient;
    }

    public class APData
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SaveConnectionOrConnect()
        {
            World.Log("SaveConnectionOrConnect");
        }
    }
}

namespace EasyDeliveryAP.Archipelago
{
    public class ArchipelagoClient
    {
        public static bool Authenticated;
        public static ArchipelagoData ServerData;
        public global::Archipelago.MultiClient.Net.ArchipelagoSession session;

        public void Connect()
        {
            World.Use("ArchipelagoClient.Connect");
            World.Log("Connect", ServerData.Uri, ServerData.SlotName, ServerData.Password);
        }
    }

    public class ArchipelagoData
    {
        public string Uri;
        public string SlotName;
        public string Password;
    }
}
