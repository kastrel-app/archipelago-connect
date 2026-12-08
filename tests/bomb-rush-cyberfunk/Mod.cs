// Stand-ins for the types of the Archipelago mod for Bomb Rush Cyberfunk that its adapter uses,
// with the mod's own names and signatures (checked against the newest version by the build; see
// `describe bomb-rush-cyberfunk Archipelago.BRC.UIManager`). Their bodies record what the adapter
// did. The adapter patches the mod only, so there is no type of the game here.
using System.Runtime.CompilerServices;
using Archipelago.BRC.Components;
using Kastrel.Connect.Tests;

namespace Archipelago.BRC
{
    public class Core : BepInEx.BaseUnityPlugin
    {
        public static Core Instance;
        public UIManager UIManager;
        public Multiworld Multiworld;
    }

    public class UIManager
    {
        public int connectingSlot;

        /// <summary>A click on the Archipelago button next to a save.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void ShowMenu(APSlotButton APButton)
        {
            World.Log("ShowMenu", APButton.slot);
            // no menu for a save made without Archipelago
            if (APButton.CurrentState == APSlotButton.SlotState.Vanilla) return;
            connectingSlot = APButton.slot;
        }
    }

    public class Multiworld
    {
        public bool Authenticated;

        /// <summary>What the menu's check mark calls. The real one logs in before it returns.</summary>
        public bool Connect(int slotId, string name, string address, string password = null)
        {
            World.Use("Multiworld.Connect");
            World.Log("Connect", slotId, name, address, password);
            Authenticated = World.Static<BrcServer>.Value == BrcServer.Accepts;
            return Authenticated;
        }
    }
}

namespace Archipelago.BRC.Components
{
    public class APSlotButton : UnityEngine.MonoBehaviour
    {
        public enum SlotState
        {
            Vanilla,
            NoData,
            YesData,
            Connected,
            Disconnected
        }

        public int slot;
        private SlotState currentState = SlotState.Vanilla;

        public SlotState CurrentState => currentState;
    }
}
