// Stand-ins for the types of ObraDinnArchipelago, the Archipelago mod for Return of the Obra Dinn,
// that its adapter uses, with the mod's own names and signatures (checked against the newest
// version by the build; see `describe return-of-the-obra-dinn
// ObraDinnArchipelago.Components.NewConnectionPanel`). Their bodies record what the adapter did.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace ObraDinnArchipelago.Components
{
    /// <summary>The list of saves, with the "New Connection" button, that "Start" on the title screen opens.</summary>
    internal class ConnectionsPanel : UnityEngine.MonoBehaviour
    {
        public SortedList<DateTime, ArchipelagoFile> dataList = new SortedList<DateTime, ArchipelagoFile>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OnEnable()
        {
            World.Log("ConnectionsPanel.OnEnable");
        }
    }

    /// <summary>The page with address, slot and password and the connect button.</summary>
    internal class NewConnectionPanel : UnityEngine.MonoBehaviour
    {
        public UnityEngine.UI.InputField _addressInput;
        public UnityEngine.UI.InputField _slotInput;
        public UnityEngine.UI.InputField _passwordInput;

        /// <summary>Like the mod's: every time the page opens it shows the defaults.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OnEnable()
        {
            World.Log("NewConnectionPanel.OnEnable");
            _addressInput.text = "localhost:8399";
            _slotInput.text = "Slot";
            _passwordInput.text = "Password";
        }
    }

    internal class ArchipelagoFile
    {
        public readonly ObraDinnArchipelago.Archipelago.ArchipelagoData Data;

        public ArchipelagoFile(string fileName, ObraDinnArchipelago.Archipelago.ArchipelagoData data)
        {
            Data = data;
        }
    }
}

namespace ObraDinnArchipelago.Archipelago
{
    internal class ArchipelagoData
    {
        internal string slotName = "";
        internal string password = "";
    }

    internal static class ArchipelagoClient
    {
        internal static bool _isConnecting;
        internal static bool _isConnected;

        internal static bool IsConnecting => _isConnecting;

        internal static bool IsConnected => _isConnected;

        internal static void ConnectAsync(string hostName, int port, string slotName, string password)
        {
            World.Use("ArchipelagoClient.ConnectAsync");
            World.Log("ConnectAsync", hostName, port, slotName, password);
        }
    }
}
