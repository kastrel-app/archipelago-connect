// Stand-ins for the types of SBG Archipelago, the Archipelago mod for Super Battle Golf, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe super-battle-golf SbgArchipelago.Ap.ApClient`). Their bodies record what the
// adapter did.
using Kastrel.Connect.Tests;

namespace SbgArchipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        internal static SbgArchipelago.Ap.ApClient Client;
    }
}

namespace SbgArchipelago.Ap
{
    internal enum ApConnectionState
    {
        Disconnected,
        Connecting,
        Connected
    }

    internal sealed class ApClient
    {
        internal ApConnectionState State { get { return World.Static<ApConnectionState>.Value; } }
    }
}

namespace SbgArchipelago.Commands
{
    internal static class ApCommands
    {
        private static void ApConnect(string server = "", string slot = "", string password = "")
        {
            World.Use("ApCommands.ApConnect");
            World.Log("ApConnect", server, slot, password);
        }
    }
}
