// Stand-ins for the types of WOLAP, the Archipelago mod for West of Loathing, that its adapter uses,
// with the mod's own names and signatures (checked against the newest version by the build; see
// `describe west-of-loathing WOLAP.UIManager`). Their bodies record what the adapter did. Whether
// the client is connected is kept in World.Static<WolapState>.
using System.Collections;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;
using UnityEngine;

namespace WOLAP
{
    public class WolapPlugin : BepInEx.BaseUnityPlugin
    {
        internal static ArchipelagoClient Archipelago;

        internal static UIManager UIManager;
    }

    internal class ArchipelagoClient
    {
        public bool IsConnected
        {
            get { return World.Static<WolapState>.Value.Connected; }
        }

        public void CreateSession(string newHostname, int newPort)
        {
            World.Use("ArchipelagoClient.CreateSession");
            World.Log("CreateSession", newHostname, newPort);
        }
    }

    public class UIManager : MonoBehaviour
    {
        public static bool ConnectionInProgress;

        /// <summary>The settings box on the title screen, built once the mod's assets are loaded.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CreateAPConnectionBox()
        {
            World.Log("CreateAPConnectionBox");
        }

        /// <summary>The box opens for editing: shown again on the title screen, or after Disconnect.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnableEditingAPSettings()
        {
            World.Log("EnableEditingAPSettings");
        }

        /// <summary>The Connect button's routine: busy until the next frame, then connected.</summary>
        private IEnumerator ConnectRoutine(string slot, string password)
        {
            ConnectionInProgress = true;
            World.Log("ConnectRoutine", slot, password);
            yield return null;
            World.Static<WolapState>.Value.Connected = true;
            ConnectionInProgress = false;
        }
    }
}
