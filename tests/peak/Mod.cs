// Stand-ins for the types of PEAKPELAGO, the Archipelago mod for PEAK, that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe peak Peak.AP.PeakArchipelagoPlugin`). Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace Peak.AP
{
    public class PeakArchipelagoPlugin : BepInEx.BaseUnityPlugin
    {
        public bool _isConnecting;
        public string _status;

        public static PeakArchipelagoPlugin _instance { get; private set; }

        public string Status => _status;

        public void SetConnectionDetails(string server, string port, string slot, string password)
        {
            World.Use("PeakArchipelagoPlugin.SetConnectionDetails");
            World.Log("SetConnectionDetails", server, port, slot, password);
        }

        public void Connect()
        {
            World.Use("PeakArchipelagoPlugin.Connect");
            World.Log("Connect");
        }
    }
}

/// <summary>PEAK's main menu (the game's Assembly-CSharp).</summary>
[FromGame]
public class MainMenu : UnityEngine.MonoBehaviour
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    void Start()
    {
        World.Log("MainMenu.Start");
    }
}
