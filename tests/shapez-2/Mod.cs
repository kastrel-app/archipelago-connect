// Stand-ins for the types of 2hapezipelago, the Archipelago mod for shapez 2, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe shapez-2 ConnectionHandler`). The mod keeps its own types in no namespace. Their
// bodies record what the adapter did. The settings are BepInEx's real ones, in a file of the
// tests. The last two are of the Archipelago client library, which the mod's package brings along.
using Archipelago.MultiClient.Net;
using BepInEx.Configuration;
using BepInEx.Logging;
using Kastrel.Connect.Tests;

namespace _2hapezipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
    }
}

public class ConfigHandler
{
    public static ConfigEntry<string> ConnectionsList;
    public static ConfigEntry<int> ActiveSlot;
}

public class ConnectionHandler
{
    public static LoginSuccessful Success;

    public static void Connect(ManualLogSource Logger)
    {
        World.Static<Shapez2Login>.Value.OnDisk = System.IO.File.ReadAllText(ConfigHandler.ConnectionsList.ConfigFile.ConfigFilePath);
        World.Use("ConnectionHandler.Connect");
        World.Log("Connect", ConfigHandler.ConnectionsList.Value, ConfigHandler.ActiveSlot.Value);
        if (World.Static<Shapez2Login>.Value.Succeeds) Success = new LoginSuccessful();
    }
}

namespace Archipelago.MultiClient.Net
{
    public class LoginResult
    {
    }

    public class LoginSuccessful : LoginResult
    {
    }
}

namespace Kastrel.Connect.Tests
{
    /// <summary>Whether the server lets the mod in, and the settings file while the mod connects, which the stand-in cannot keep itself.</summary>
    public class Shapez2Login
    {
        public bool Succeeds;
        public string OnDisk;
    }
}
