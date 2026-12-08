// Stand-ins for the types of ArchipelagoMod, the Archipelago mod for Inscryption, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe inscryption Archipelago_Inscryption.Components.ArchipelagoUI`). Their bodies
// record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace Archipelago_Inscryption.Components
{
    /// <summary>The mod's screens before the game's own menu: save files, then the connect screen.</summary>
    internal class ArchipelagoUI : Singleton<ArchipelagoUI>
    {
        public UnityEngine.UI.InputField hostNameInputField;
        public UnityEngine.UI.InputField portInputField;
        public UnityEngine.UI.InputField slotNameInputField;
        public UnityEngine.UI.InputField passwordInputField;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void OnSaveFileSelected(string saveName)
        {
            World.Log("OnSaveFileSelected", saveName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void OnFileNameConfirmed()
        {
            World.Log("OnFileNameConfirmed");
        }

        public void OnConnectButtonPressed()
        {
            World.Use("ArchipelagoUI.OnConnectButtonPressed");
            World.Log("OnConnectButtonPressed", hostNameInputField.text, portInputField.text, slotNameInputField.text, passwordInputField.text);
        }
    }
}

namespace Archipelago_Inscryption.Archipelago
{
    internal static class ArchipelagoClient
    {
        internal static bool isConnecting;
        internal static bool isConnected;

        internal static bool IsConnecting => isConnecting;

        internal static bool IsConnected => isConnected;
    }
}

/// <summary>What the game's objects are built on (Inscryption's Assembly-CSharp).</summary>
[FromGame]
public class ManagedBehaviour : UnityEngine.MonoBehaviour
{
}

[FromGame]
public class Singleton<T> : ManagedBehaviour where T : ManagedBehaviour
{
}
