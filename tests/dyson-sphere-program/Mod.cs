// Stand-ins for the types of DSP_AP, the Archipelago mod for Dyson Sphere Program, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe dyson-sphere-program DSP_AP.Archipelago.ArchipelagoClient`). Their bodies record
// what the adapter did.
using System.Runtime.CompilerServices;
using DSP_AP.Archipelago;
using Kastrel.Connect.Tests;

namespace DSP_AP
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoClient ArchipelagoClient;
    }

    public static class PluginUI
    {
        /// <summary>Draws the status and, while not connected, the three fields and the connect button.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void DrawStatusUI()
        {
        }
    }
}

namespace DSP_AP.Archipelago
{
    public class ArchipelagoClient
    {
        public static bool Authenticated;
        public static ArchipelagoData ServerData;
#pragma warning disable CS0649 // only the mod would set it; the tests do by name
        private bool attemptingConnection;
#pragma warning restore CS0649

        public void Connect()
        {
            World.Use("ArchipelagoClient.Connect");
            World.Log("Connect", ServerData.Uri, ServerData.SlotName, ServerData.Password, attemptingConnection);
        }
    }

    public class ArchipelagoData
    {
        public string Uri;
        public string SlotName;
        public string Password;
    }
}

/// <summary>Dyson Sphere Program's running game (the game's Assembly-CSharp); the demo behind the main menu is one too.</summary>
[FromGame]
public class GameMain : UnityEngine.MonoBehaviour
{
    public bool isMenuDemo;

    public static GameMain instance
    {
        get
        {
            World.Use("GameMain.instance");
            return World.Static<GameMain>.Value;
        }
    }

    public static GameHistoryData history { get { return World.Static<GameHistoryData>.Value; } }
}

/// <summary>What a game has researched and unlocked; the mod keeps its count of received items in it.</summary>
[FromGame]
public class GameHistoryData
{
}
