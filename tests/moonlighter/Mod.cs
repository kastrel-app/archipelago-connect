// Stand-ins for the types of the Moonlighter Archipelago Mod that its adapter uses, with the mod's
// own names and signatures (checked against the newest version by the build; see
// `describe moonlighter MoonlighterAPMod.Archipelago.ArchipelagoClient`). Their bodies record what
// the adapter did. What the mod would know about its connection is in World.Static<MoonlighterMod>.
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

namespace MoonlighterAPMod
{
    public class MoonlighterAPMod : BepInEx.BaseUnityPlugin
    {
        public static Archipelago.ArchipelagoClient client;
    }
}

namespace MoonlighterAPMod.Archipelago
{
    public class ArchipelagoClient : UnityEngine.MonoBehaviour
    {
        public static bool IsClientConnected
        {
            get { World.Use("ArchipelagoClient.IsClientConnected"); return World.Static<MoonlighterMod>.Value.Connected; }
        }

        public Task Connect(string hostname, int port, string slotName, string password = "")
        {
            World.Use("ArchipelagoClient.Connect");
            World.Log("Connect", hostname, port, slotName, password);
            return World.Static<MoonlighterMod>.Value.Login.Task;
        }
    }
}

namespace MoonlighterAPMod.Mod
{
    public class ConnectionUI : UnityEngine.MonoBehaviour
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Show()
        {
            World.Log("ConnectionUI.Show");
        }
    }
}
