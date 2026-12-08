// Stand-ins for the types of CupheadArchipelago, the Archipelago mod for Cuphead, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe cuphead CupheadArchipelago.AP.APClient`). Their bodies record what the adapter did
// and what the mod then reads, the way the mod connects when a save slot starts.
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using CupheadArchipelago.AP.Data;
using Kastrel.Connect.Tests;

namespace CupheadArchipelago.AP
{
    public class APClient
    {
        public delegate ArchipelagoSession ArchipelagoSessionCreate(string hostname, int port);

        public static bool IsTryingSessionConnect
        {
            get
            {
                World.Use("APClient.IsTryingSessionConnect");
                return World.Static<CupheadClient>.Value.Connecting;
            }
        }

        /// <summary>Like the mod: makes the session from the slot's AP data, then logs in as its player.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool CreateAndStartArchipelagoSession(int index, ArchipelagoSessionCreate sessionCreate)
        {
            if (World.Static<CupheadClient>.Value.Connecting)
            {
                World.Log("Already trying to connect");
                return false;
            }
            APData data = APData.SData[index];
            sessionCreate(data.address, data.port);
            SetupArchipelagoSession(index);
            data = APData.SData[index];
            World.Log("TryConnectAndLogin", data.player, data.password);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SetupArchipelagoSession(int index)
        {
            World.Log("SetupArchipelagoSession", index);
        }
    }
}

namespace CupheadArchipelago.AP.Data
{
    public class APData
    {
        public string address = "archipelago.gg";
        public int port = 38281;
        public string player = "Player";
        public string password = "";

        public static APData[] SData { get; private set; }
    }
}

namespace Kastrel.Connect.Tests
{
    /// <summary>Whether the mod is connecting right now, which its stand-in cannot keep itself.</summary>
    public class CupheadClient
    {
        public bool Connecting;
    }
}
