// Stand-ins for the types of the Archipelago mod for Cult of the Lamb that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe cult-of-the-lamb Archipelago.CultOfTheLamb.ArchipelagoPlugin`). Their bodies record
// what the adapter did. The adapter touches no type of the game.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

// private fields, as in the mod: the adapter and the tests reach them by name only
#pragma warning disable 0169, 0649

namespace Kastrel.Connect.Tests
{
    /// <summary>What the stand-ins answer: whether a save is loaded and whether the mod's session is open.</summary>
    struct CultState
    {
        public bool Loaded;
        public bool Connected;
    }
}

namespace Archipelago.CultOfTheLamb
{
    public class ArchipelagoPlugin : BepInEx.BaseUnityPlugin
    {
        private ArchipelagoClient AP;
        private UI.ArchipelagoConnectPanel connectPanel;

        internal static ArchipelagoPlugin Instance { get; private set; }

        internal ArchipelagoClient Client => AP;
    }

    public class ArchipelagoClient
    {
        public bool Connecting { get; private set; }

        public bool IsConnected
        {
            get { return World.Static<CultState>.Value.Connected; }
        }
    }

    internal static class SaveSlot
    {
        internal static bool IsLoaded
        {
            get { World.Use("SaveSlot.IsLoaded"); return World.Static<CultState>.Value.Loaded; }
        }
    }
}

namespace Archipelago.CultOfTheLamb.Console
{
    public static class ArchipelagoConsoleCommand
    {
        public static void Connect(string url, int port, string slot, string password)
        {
            World.Use("ArchipelagoConsoleCommand.Connect");
            World.Log("Connect", url, port, slot, password);
        }
    }
}

namespace Archipelago.CultOfTheLamb.Patches
{
    /// <summary>The mod's postfix on the game's main menu: there it closes its session.</summary>
    internal static class MenuDisconnectPatch
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Postfix()
        {
            World.Static<CultState>.Value.Connected = false;
            World.Log("MenuDisconnectPatch.Postfix");
        }
    }
}

namespace Archipelago.CultOfTheLamb.UI
{
    internal abstract class ApPanelBase
    {
    }

    internal class ArchipelagoConnectPanel : ApPanelBase
    {
        private string server;
        private string port;
        private string slot;
        private string password;
    }
}
