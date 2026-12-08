// Stand-ins for the types of the Archipelago mod for A Little to the Left that its adapter uses,
// with the mod's own names and signatures (checked against the newest version by the build; see
// `describe a-little-to-the-left ALTTLArchipelago.Plugin`). Their bodies do what the mod does with
// the parts the adapter touches and record it.
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Kastrel.Connect.Tests;

namespace ALTTLArchipelago
{
    /// <summary>The mod's plugin. Whether its session is connected is in World.Static.</summary>
    [BepInPlugin("droha.alttl.archipelago", "A Little To The Left Archipelago", "1.0.2")]
    public sealed class Plugin : BasePlugin
    {
        private static ConfigEntry<string> _host;

        private static ConfigEntry<int> _port;

        private static ConfigEntry<string> _slotName;

        private static ConfigEntry<string> _password;

        private static ConfigEntry<bool> _autoConnect;

        private static int _connectGen;

        private static bool _connecting;

        internal static bool IsConnected => World.Static<AlttlSession>.Value != null && World.Static<AlttlSession>.Value.Connected;

        internal static string HostSetting => _host.Value;

        internal static int PortSetting => _port.Value;

        internal static bool IsConnecting => _connecting;

        /// <summary>The mod's entries as it binds them, with its defaults, and its connect at launch.</summary>
        public override void Load()
        {
            _host = Config.Bind("Server", "Host", "archipelago.gg", "Server address, without the port. Editable in-game.");
            _port = Config.Bind("Server", "Port", 38281, "Server port, from the room page. Editable in-game.");
            _slotName = Config.Bind("Server", "SlotName", "", "Your player name in the multiworld, exactly as in your yaml.");
            _password = Config.Bind("Server", "Password", "", "Room password, or empty if there is none.");
            _autoConnect = Config.Bind("Server", "AutoConnect", true, "Connect automatically when the game launches.");
            if (_autoConnect.Value)
            {
                AutoConnect();
            }
        }

        internal static void ApplySettings(string host, int port, string slot, string password)
        {
            World.Use("Plugin.ApplySettings");
            if (!string.IsNullOrWhiteSpace(host))
            {
                _host.Value = host;
            }
            if (port > 0)
            {
                _port.Value = port;
            }
            _slotName.Value = slot;
            _password.Value = password;
        }

        /// <summary>A new attempt; one still on its way is dropped when it comes back (another generation).</summary>
        internal static void ConnectNow()
        {
            _connectGen++;
            Attempt();
        }

        private static void AutoConnect()
        {
            Attempt();
        }

        /// <summary>Starts connecting on another thread, unless connected or without a slot name.</summary>
        private static void Attempt()
        {
            if (IsConnected || string.IsNullOrWhiteSpace(_slotName.Value))
            {
                return;
            }
            _connecting = true;
            World.Log("ConnectAsync", _connectGen, _host.Value, _port.Value, _slotName.Value, _password.Value);
        }
    }
}
