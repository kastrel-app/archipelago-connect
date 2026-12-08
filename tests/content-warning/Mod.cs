// Stand-ins for the types of the Archipelago mod for Content Warning that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe content-warning ContentWarningArchipelago.Plugin`). Their bodies record what the
// adapter did. The settings are BepInEx's real ones, in a file of the tests.
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using ContentWarningArchipelago.Core;
using Kastrel.Connect.Tests;

namespace ContentWarningArchipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoClient connection;

        public static APConfig APConfig { get; private set; }

        public static bool isConnecting { get; private set; }

        public static void Connect()
        {
            World.Use("Plugin.Connect");
            World.Log("Connect", APConfig.address.Value, APConfig.port.Value, APConfig.password.Value, APConfig.slot.Value);
        }
    }
}

namespace ContentWarningArchipelago.Core
{
    public class ArchipelagoClient
    {
        public bool connected { get { return World.Static<ContentWarningState>.Value.Connected; } }
    }

    public class APConfig
    {
        public readonly ConfigEntry<string> address;
        public readonly ConfigEntry<int> port;
        public readonly ConfigEntry<string> slot;
        public readonly ConfigEntry<string> password;

        public APConfig(ConfigFile cfg)
        {
            address = cfg.Bind("Connection", "Address", "archipelago.gg", "");
            port = cfg.Bind("Connection", "Port", 38281, "");
            slot = cfg.Bind("Connection", "Slot", "", "");
            password = cfg.Bind("Connection", "Password", "", "");
        }
    }
}

namespace ContentWarningArchipelago.UI
{
    public class APConnectionPanelUI : UnityEngine.MonoBehaviour
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Awake()
        {
            World.Log("APConnectionPanelUI.Awake");
        }

        public void PopulateFromConfig()
        {
            World.Use("APConnectionPanelUI.PopulateFromConfig");
            World.Log("PopulateFromConfig", Plugin.APConfig.address.Value + ":" + Plugin.APConfig.port.Value, Plugin.APConfig.slot.Value, Plugin.APConfig.password.Value);
        }
    }
}
