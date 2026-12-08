// Stand-ins for the types of the Archipelago mod for Garfield Kart: Furious Racing that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe garfield-kart-furious-racing GarfieldKartAPMod.Helpers.ApConnectionPanel`). Their
// bodies record what the adapter did. No type of the game is needed.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace GarfieldKartAPMod.Helpers
{
    /// <summary>The mod's panel on the title screen: host, port, slot name, password and CONNECT.</summary>
    internal class ApConnectionPanel : UnityEngine.MonoBehaviour
    {
        internal static ApConnectionPanel instance;
        internal bool connecting;

        /// <summary>In the mod: whether its Archipelago client is connected.</summary>
        public static bool CanLeaveTitle
        {
            get { World.Use("ApConnectionPanel.CanLeaveTitle"); return World.Static<GarfieldKartClient>.Value == GarfieldKartClient.Connected; }
        }

        /// <summary>As in the mod: the panel shows itself again, unless the mod is connected.</summary>
        public static void Refresh()
        {
            World.Use("ApConnectionPanel.Refresh");
            if (instance != null) instance.Show(!CanLeaveTitle);
        }

        /// <summary>Shown, the mod fills the panel's fields from ArchipelagoConnection.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Show(bool show)
        {
            World.Log("Show", show, ArchipelagoConnection.Host, ArchipelagoConnection.Port, ArchipelagoConnection.Slot, ArchipelagoConnection.Password);
        }

        /// <summary>The CONNECT button. The mod connects two frames later with what the fields hold.</summary>
        void OnConnectPressed()
        {
            World.Use("ApConnectionPanel.OnConnectPressed");
            World.Log("OnConnectPressed");
        }
    }

    internal static class ArchipelagoConnection
    {
        public static string Host;
        public static string Slot;
        public static string Port;
        public static string Password;
    }
}
