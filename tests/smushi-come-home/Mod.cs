// Stand-ins for the types of the Archipelago mod for Smushi Come Home that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe smushi-come-home Smushi_AP_Client.LoginHandler`). Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace Smushi_AP_Client
{
    public class PluginMain : BepInEx.BaseUnityPlugin
    {
        public static LoginHandler LoginHandler;
    }

    public class LoginHandler : UnityEngine.MonoBehaviour
    {
        public string Server = "";
        public string Port = "";
        public string Slot = "";
        public string Password = "";

        /// <summary>The connection screen; it starts with what the mod saved last time.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void CreateMenu(OptionsMainMenu menuInstance)
        {
            World.Log("CreateMenu");
            Server = "archipelago.gg";
            Port = "65535";
            Slot = "Player1";
            Password = "";
        }

        public void Connect()
        {
            World.Use("LoginHandler.Connect");
            World.Log("Connect", Server, Port, Slot, Password);
            ArchipelagoHandler.IsConnected = true;
        }
    }

    public class ArchipelagoHandler
    {
        public static bool IsConnected;
        public static bool IsConnecting;

        public ArchipelagoHandler(string server, int port, string slot, string password)
        {
        }
    }
}

/// <summary>Smushi Come Home's title menu (the game's Assembly-CSharp).</summary>
[FromGame]
public class OptionsMainMenu : UnityEngine.MonoBehaviour
{
}
