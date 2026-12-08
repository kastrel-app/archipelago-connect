// Stand-ins for the types of BluePrinceArchipelago, the Archipelago mod for Blue Prince, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe blue-prince BluePrinceArchipelago.Archipelago.ArchipelagoClient`). Their bodies
// do what the mod does with the parts the adapter touches and record it.
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BluePrinceArchipelago.Archipelago;
using Kastrel.Connect.Tests;

namespace BluePrinceArchipelago
{
    [BepInPlugin("com.Yascob.BluePrinceArchipelago", "BluePrinceArchipelago", "0.2.0")]
    public class Plugin : BasePlugin
    {
        public static ArchipelagoClient ArchipelagoClient;

        /// <summary>The mod makes its client first thing in its Load.</summary>
        public override void Load()
        {
            ArchipelagoClient = new ArchipelagoClient();
        }
    }
}

namespace BluePrinceArchipelago.Archipelago
{
    /// <summary>The mod's connection.</summary>
    public class ArchipelagoClient
    {
        public static bool Authenticated;

        public static ArchipelagoData ServerData = new ArchipelagoData();

        /// <summary>Logs in to ServerData's address on the main thread and waits for it, as the mod does.</summary>
        public void Connect()
        {
            if (!Authenticated)
            {
                World.Use("ArchipelagoClient.Connect");
                World.Log("Connect", ServerData.Uri, ServerData.SlotName, ServerData.Password);
                Authenticated = true;
            }
        }
    }

    /// <summary>What the console's text fields edit, with the mod's defaults.</summary>
    public class ArchipelagoData(string uri = "localhost:38281", string slotName = "Player1", string password = "")
    {
        public string Uri = uri;

        public string SlotName = slotName;

        public string Password = password;
    }

    /// <summary>The mod's console with its connect button, drawn on every GUI event.</summary>
    public static class ArchipelagoConsole
    {
        public static void OnGUI()
        {
        }
    }
}

namespace BluePrinceArchipelago.Models
{
    public class ConnectionData
    {
        public string Uri { get; set; }

        public string SlotName { get; set; }

        public string Password { get; set; }
    }
}

namespace BluePrinceArchipelago.Utils
{
    /// <summary>The mod's files; ServerDetails.json holds what the console shows at the next start.</summary>
    public static class State
    {
        public static void UpdateServerDetails(BluePrinceArchipelago.Models.ConnectionData data)
        {
            World.Log("UpdateServerDetails", data.Uri, data.SlotName, data.Password);
        }
    }
}
