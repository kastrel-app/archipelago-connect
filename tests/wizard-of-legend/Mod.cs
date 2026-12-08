// Stand-ins for the types of WoLArchipelago, the Archipelago mod for Wizard of Legend, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe wizard-of-legend WoLArchipelago.APManager`). Their bodies record what the
// adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace WoLArchipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static APManager AP { get; private set; }
    }

    public class APManager
    {
        public bool IsConnected { get; private set; }

        public string StatusMessage { get; private set; }

        public void Connect(string host, int port, string slotName, string password = null, bool isReconnecting = false)
        {
            World.Use("APManager.Connect");
            World.Log("Connect", host, port, slotName, password, isReconnecting);
            StatusMessage = "Connecting...";
        }
    }

    public class ArchipelagoUI : UnityEngine.MonoBehaviour
    {
#pragma warning disable CS0169, CS0649 // set by the tests through reflection, as the mod sets it after a login
        private bool _hasConnectedOnce;
#pragma warning restore CS0169, CS0649

        public static ArchipelagoUI Instance { get; private set; }
    }
}

namespace WoLArchipelago.Patches
{
    public static class TitleScreenPatches
    {
        /// <summary>The mod's Harmony patch on the game's title screen.</summary>
        public class TitleScreenStartPatch
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Postfix(TitleScreen __instance)
            {
                World.Log("TitleScreen.Start");
            }
        }
    }
}

/// <summary>Wizard of Legend's title screen (the game's Assembly-CSharp).</summary>
[FromGame]
public class TitleScreen : UnityEngine.MonoBehaviour
{
}
