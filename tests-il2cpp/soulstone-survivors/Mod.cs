// Stand-ins for the types of SoulstoneArchipelago, the Archipelago mod for Soulstone Survivors, that
// its adapter uses, with the mod's own names and signatures (checked against the newest version by
// the build; see `describe soulstone-survivors SoulstoneAP.ApRuntime`). Their bodies do what the
// mod does with the parts the adapter touches and record it.
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Kastrel.Connect.Tests;

namespace SoulstoneAP
{
    [BepInPlugin("soulstone.ap.bridge", "Soulstone Survivors Archipelago", "1.3.0")]
    public sealed class Plugin : BasePlugin
    {
        internal static ConfigEntry<string> Server;

        internal static ConfigEntry<string> Slot;

        internal static ConfigEntry<string> Password;

        internal static ConfigEntry<bool> AutoConnect;

        public static Plugin Instance { get; private set; }

        /// <summary>The mod's entries as it binds them, with its defaults.</summary>
        public override void Load()
        {
            Instance = this;
            Server = Config.Bind("Archipelago", "Server", "localhost:38281", "host:port of the Archipelago server, as typed in the in-game panel.");
            Slot = Config.Bind("Archipelago", "SlotName", "Survivor", "Slot name to join with.");
            Password = Config.Bind("Archipelago", "Password", "", "Password for the slot, if the room has one.");
            AutoConnect = Config.Bind("Archipelago", "AutoConnect", false, "Join the saved server/slot automatically on launch instead of using the panel.");
        }
    }

    /// <summary>The mod's connection, a MonoBehaviour it adds in Load. A running session is the one in World.Static.</summary>
    public sealed class ApRuntime : UnityEngine.MonoBehaviour
    {
        private static ApRuntime _instance;

        private string _serverLabel = "";

        private bool _autoConnectTried;

        public static ApRuntime Instance => _instance;

        public bool IsRunning => World.Static<ApRuntime>.Value == this;

        public string ServerLabel => _serverLabel;

        public ApRuntime(IntPtr ptr)
            : base(ptr)
        {
        }

        private void Awake()
        {
            _instance = this;
        }

        /// <summary>Stops a running session and starts one to the address.</summary>
        public void Connect(string host, int port, string slot, string password)
        {
            World.Use("ApRuntime.Connect");
            World.Log("Connect", host, port, slot, password);
            _serverLabel = host + ":" + port;
            World.Static<ApRuntime>.Value = this;
        }

        /// <summary>Every frame; on the first the mod's own auto connect.</summary>
        private void Update()
        {
            if (!_autoConnectTried)
            {
                _autoConnectTried = true;
                TryAutoConnect();
            }
        }

        private void TryAutoConnect()
        {
            if (!Plugin.AutoConnect.Value || string.IsNullOrWhiteSpace(Plugin.Slot.Value))
            {
                return;
            }
            string[] array = (Plugin.Server.Value ?? "localhost:38281").Trim().Split(':');
            int result = 38281;
            if (array.Length > 1 && !int.TryParse(array[1], out result))
            {
                result = 38281;
            }
            Connect(array[0], result, Plugin.Slot.Value, Plugin.Password.Value ?? "");
        }
    }
}
