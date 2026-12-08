// Stand-ins for the types of the Archipelago mod for Unfair Flips that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe unfair-flips UnfairFlipsAPMod.ArchipelagoHandler`). Their bodies record what the
// adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace UnfairFlipsAPMod
{
    public class UnfairFlipsAPMod : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoHandler ArchipelagoHandler { get; private set; }
    }

    public class ArchipelagoHandler : UnityEngine.MonoBehaviour
    {
        // the real one asks the client library's socket; the tests keep the answer outside
        public bool IsConnected => World.Static<UnfairFlipsSocket>.Value != null && World.Static<UnfairFlipsSocket>.Value.Connected;

        public bool IsConnecting { get; private set; }

        public void CreateSession(string server, int port, string slot, string password)
        {
            World.Use("ArchipelagoHandler.CreateSession");
            World.Log("CreateSession", server, port, slot, password);
        }

        public void Connect()
        {
            World.Use("ArchipelagoHandler.Connect");
            World.Log("Connect");
            IsConnecting = true;
        }
    }

    public class GameHandler : UnityEngine.MonoBehaviour
    {
        /// <summary>The mod's Harmony patch on the game's coin.</summary>
        private class CoinFlip_Patch
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Start_Postfix()
            {
                World.Log("CoinFlip.Start");
            }
        }
    }
}
