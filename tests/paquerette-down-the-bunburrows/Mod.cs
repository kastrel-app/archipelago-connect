// Stand-ins for the types of Bunject Archipelago, the Archipelago mod for Paquerette Down the
// Bunburrows, that its adapter uses, with the mod's own names and signatures (checked against the
// newest version by the build; see `describe paquerette-down-the-bunburrows Bunject.Archipelago.UI.ArchipelagoMenu`).
// Their bodies record what the adapter did.
using System;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace Bunject.Archipelago
{
    public class ArchipelagoPlugin : BepInEx.BaseUnityPlugin
    {
        internal global::Bunject.Archipelago.Archipelago.ArchipelagoClient ArchipelagoClient;

        public static ArchipelagoPlugin Instance { get; private set; }
    }
}

namespace Bunject.Archipelago.Archipelago
{
    /// <summary>The mod's connection; the adapter only asks whether there is one.</summary>
    public class ArchipelagoClient
    {
    }
}

namespace Bunject.Archipelago.UI
{
    /// <summary>The mod's page in the Bunject window: Host, Player Name, Pasword and Connect.</summary>
    internal class ArchipelagoMenu
    {
        private Action OnConnect;

        public string Uri { get; private set; }

        public string SlotName { get; private set; }

        public string Password { get; private set; }

        public ArchipelagoMenu(Action onConnect)
        {
            OnConnect = onConnect;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void DrawMenuOptions()
        {
            World.Log("DrawMenuOptions");
        }
    }
}
