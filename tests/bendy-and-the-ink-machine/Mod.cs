// Stand-ins for the types of Bendy and the Archipelago Machine, the Archipelago mod for Bendy and
// the Ink Machine, that its adapter uses, with the mod's own names and signatures (checked against
// the newest version by the build; see
// `describe bendy-and-the-ink-machine BendyAndTheArchipelagoMachine.Archipelago.Client`). Their
// bodies record what the adapter did. The adapter touches no type of the game.
using BendyAndTheArchipelagoMachine.Archipelago;
using Kastrel.Connect.Tests;

namespace BendyAndTheArchipelagoMachine
{
    public class BendyAndTheArchipelagoMachine : BepInEx.BaseUnityPlugin
    {
        public static Client ArchipelagoClient;
    }
}

namespace BendyAndTheArchipelagoMachine.Archipelago
{
    public class Client
    {
        public static bool authenticated;
        // private in the mod too; the tests set it by name
#pragma warning disable 0649
        private bool attemptingConnection;
#pragma warning restore 0649
        public static ArchipelagoData serverData;

        public void Connect()
        {
            World.Use("Client.Connect");
            // as in the mod: a press while it is connected or connecting does nothing
            if (authenticated || attemptingConnection) return;
            World.Log("Connect", serverData.Uri, serverData.SlotName, serverData.Password);
        }
    }

    public class ArchipelagoData
    {
        public string Uri;
        public string SlotName;
        public string Password;
    }
}
