// Stand-ins for the types of ArchipelaGun, the Archipelago mod for Enter the Gungeon, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe enter-the-gungeon ArchiGungeon.ArchipelagoServer.SessionHandler`). Their
// bodies record what the adapter did. The client library's session is in tests/Common.cs.
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using Kastrel.Connect.Tests;

namespace ArchiGungeon
{
    public class ArchipelaGunPlugin : BepInEx.BaseUnityPlugin
    {
#pragma warning disable CS0169, CS0649 // only the mod would set it; the tests do by name
        private static bool isInit;
#pragma warning restore CS0169, CS0649
    }
}

namespace ArchiGungeon.ArchipelagoServer
{
    public class SessionHandler : UnityEngine.MonoBehaviour
    {
        public static ArchipelagoSession Session { get; protected set; }

        public static void ArchipelagoConnect(string ip, string port, string name, string password = "")
        {
            World.Use("SessionHandler.ArchipelagoConnect");
            World.Log("ArchipelagoConnect", ip, port, name, password);
        }
    }
}

namespace ArchiGungeon.GungeonEventHandlers
{
    public class GungeonPlayerEventListener
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnArchipelagunPickup()
        {
            World.Log("OnArchipelagunPickup");
        }
    }
}
