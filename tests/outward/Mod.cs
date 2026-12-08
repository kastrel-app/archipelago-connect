// Stand-ins for the types of Outward Archipelago that its adapter uses, with the mod's own names
// and signatures (checked against the newest version by the build; see
// `describe outward OutwardArchipelago.Archipelago.ArchipelagoConnector`). They hold only what the
// adapter touches.
using Kastrel.Connect.Tests;

namespace OutwardArchipelago.Archipelago
{
    internal class ArchipelagoConnector : UnityEngine.MonoBehaviour
    {
        public static ArchipelagoConnector Instance { get; private set; }

        public string Host
        {
            get { return World.Static<OutwardHost>.Value.Text; }
            private set { World.Use("ArchipelagoConnector.Host"); World.Static<OutwardHost>.Value = new OutwardHost(value); }
        }

        public int Port { get; private set; }

        public string Password { get; private set; }

        public string SlotName { get; private set; }

        public bool IsConnected { get; private set; }
    }
}

namespace Kastrel.Connect.Tests
{
    /// <summary>What the stand-in's Host holds, so a test can break its setter (a stand-in has no fields of its own).</summary>
    sealed class OutwardHost
    {
        public readonly string Text;

        public OutwardHost(string text)
        {
            Text = text;
        }
    }
}
