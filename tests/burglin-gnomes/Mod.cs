// Stand-ins for the types of the Archipelago client for Burglin' Gnomes that its adapter uses,
// with the mod's own names and signatures (checked against the newest version by the build; see
// `describe burglin-gnomes BurglinGnomesArchipelago.ArchipelagoManager`). Their bodies record
// what the adapter did.
using Kastrel.Connect.Tests;

namespace BurglinGnomesArchipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        internal static ArchipelagoManager Archipelago;
    }

    public class ArchipelagoManager
    {
        public bool Connected { get; private set; }

        public void Connect(string address, int port, string slotName, string password)
        {
            World.Use("ArchipelagoManager.Connect");
            World.Log("Connect", address, port, slotName, password);
            Connected = true;
        }
    }
}
