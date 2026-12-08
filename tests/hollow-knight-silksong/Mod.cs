// Stand-ins for the types of the Silksong Archipelago Randomizer that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe hollow-knight-silksong SilksongRandomizer.RandomizerPlugin`). Their bodies record what
// the adapter did. The mod's fields are private; here the tests have to reach them too.
using Kastrel.Connect.Tests;

namespace SilksongRandomizer
{
    public class RandomizerPlugin : BepInEx.BaseUnityPlugin
    {
        internal bool isConnecting;
        internal string connectionHost;
        internal string connectionPort;
        internal string connectionSlot;
        internal string connectionPassword;
        internal string connectionStatus;

        public static RandomizerPlugin Instance { get; private set; }

        /// <summary>The Connect button of the F3 window. Like the mod's, it wants a slot and says so if there is none.</summary>
        void TryConnectFromGui()
        {
            World.Use("RandomizerPlugin.TryConnectFromGui");
            World.Log("TryConnectFromGui", connectionHost, connectionPort, connectionSlot, connectionPassword);
            if (string.IsNullOrWhiteSpace(connectionSlot))
            {
                connectionStatus = "Enter your slot name.";
                return;
            }
            isConnecting = true;
            connectionStatus = "Connecting...";
        }
    }

    public sealed class Archipelago
    {
        public static Archipelago Instance { get; private set; }

        /// <summary>The real one asks its session. The tests say it in World.Static&lt;bool&gt;.</summary>
        public bool Connected { get { return World.Static<bool>.Value; } }
    }
}
