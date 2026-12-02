// Stand-ins for the types of the Archipelago Randomizer for R.E.P.O. that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe repo RepoAP.Plugin`). Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

namespace RepoAP
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoConnection connection;
        public static string apAddress;
        public static string apPort;
        public static string apPassword;
        public static string apSlot;
    }

    public class ArchipelagoConnection
    {
        public bool connected { get; set; }

        public Task TryConnect(string address, int port, string pass, string player)
        {
            World.Use("ArchipelagoConnection.TryConnect");
            World.Log("TryConnect", address, port, pass, player);
            return Task.CompletedTask;
        }
    }

    public class MenuBuilder
    {
        public static void BuildConnectingPopUp()
        {
            World.Log("BuildConnectingPopUp");
        }
    }
}

/// <summary>R.E.P.O.'s main menu (the game's Assembly-CSharp).</summary>
[FromGame]
public class MainMenuOpen : UnityEngine.MonoBehaviour
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    void Start()
    {
        World.Log("MainMenuOpen.Start");
    }
}
