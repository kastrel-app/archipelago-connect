// Stand-ins for the types of Narcopelago, the Archipelago mod for Schedule I, that its adapter uses,
// with the mod's own names and signatures (checked against the newest version by the build; see
// `describe schedule-i Narcopelago.ConnectionHandler`). Their bodies record what the adapter did.
using Archipelago.MultiClient.Net;
using Kastrel.Connect.Tests;
using MelonLoader;

namespace Narcopelago
{
    /// <summary>The mod's melon.</summary>
    public class Core : MelonMod
    {
        /// <summary>Among much else, makes the mod's settings.</summary>
        public override void OnInitializeMelon()
        {
            NarcopelagoConfig.Initalize();
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            World.Log("Core.OnSceneWasLoaded", sceneName);
        }
    }

    /// <summary>The mod's settings in UserData/Narcopelago.cfg (internal in the mod).</summary>
    public static class NarcopelagoConfig
    {
        public static MelonPreferences_Category Category { get; private set; }

        public static void Initalize()
        {
            Category = new MelonPreferences_Category();
        }
    }

    public static class ConnectionHandler
    {
        public static ArchipelagoSession CurrentSession { get; private set; }

        /// <summary>Where the panel's Connect button ends. In the mod it is async and sets CurrentSession once logged in.</summary>
        public static void HandleConnect(string host, int port, string slotName, string password)
        {
            World.Use("ConnectionHandler.HandleConnect");
            World.Log("HandleConnect", host, port, slotName, password);
        }
    }
}
