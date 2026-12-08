// Stand-ins for the types of SkulAPMod, the Archipelago mod for Skul: The Hero Slayer, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe skul-the-hero-slayer SkulAPMod.ArchipelagoClient`). Their bodies record what
// the adapter did. Whether the client is connected is kept in World.Static<SkulState>.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace SkulAPMod
{
    public class SkulAPMod : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoClient APClient { get; private set; }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CreateUI()
        {
            World.Log("CreateUI");
        }
    }

    public class ArchipelagoClient
    {
        public bool IsConnected { get { return World.Static<SkulState>.Value.Connected; } }

        public void Connect(string hostname, int port, string slotName, string password = "")
        {
            World.Use("ArchipelagoClient.Connect");
            World.Log("Connect", hostname, port, slotName, password);
            World.Static<SkulState>.Value.Connected = World.Static<SkulState>.Value.Accepts;
        }
    }
}
