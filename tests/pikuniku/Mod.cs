// Stand-ins for the types of the Archipelago mod for Pikuniku that its adapter uses, with the mod's
// own names and signatures (checked against the newest version by the build; see
// `describe pikuniku PikunikuAPMod.ArchipelagoHandler`). Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace PikunikuAPMod
{
    public class PikunikuAPMod : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoHandler ArchipelagoHandler { get; private set; }
    }

    public class ArchipelagoHandler : UnityEngine.MonoBehaviour
    {
        // the real one asks the client library's socket; the tests keep the answer outside
        public bool IsConnected => World.Static<PikunikuServer>.Value != null && World.Static<PikunikuServer>.Value.Connected;

        public void CreateSession(string server, int port, string slot, string password)
        {
            World.Use("ArchipelagoHandler.CreateSession");
            World.Log("CreateSession", server, port, slot, password);
        }

        public void Connect()
        {
            World.Use("ArchipelagoHandler.Connect");
            World.Log("Connect");
            var server = World.Static<PikunikuServer>.Value;
            if (server == null || server.Refuses) return;
            server.Connected = true;
            // the mod's panel hears of it and switches on to the save slots, through the same patch
            PikunikuGame.Switch(new UI_MenuPanel_Aventure());
        }
    }

    public class APConnectionPanel : UI_MenuPanel
    {
        public static APConnectionPanel Instance { get; private set; }
    }

    public class GameHandler : UnityEngine.MonoBehaviour
    {
        /// <summary>The mod's Harmony prefix on the title menu's panel switch.</summary>
        private class UI_PauseMenu_SwitchToPanel_Patch
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Prefix(UI_PauseMenu __instance, ref UI_MenuPanel nextPanel, int direction)
            {
                World.Log("SwitchToPanel", nextPanel == null ? "null" : nextPanel.GetType().Name);
                var handler = PikunikuAPMod.ArchipelagoHandler;
                if (nextPanel is UI_MenuPanel_Aventure && (handler == null || !handler.IsConnected) && APConnectionPanel.Instance != null)
                    nextPanel = APConnectionPanel.Instance;
            }
        }
    }
}

/// <summary>A panel of the game's menus (the game's Assembly-CSharp).</summary>
[FromGame]
public class UI_MenuPanel : UnityEngine.MonoBehaviour
{
}

/// <summary>The game's panel with the save slots, which Adventure opens.</summary>
[FromGame]
public class UI_MenuPanel_Aventure : UI_MenuPanel
{
}

/// <summary>The game's title and pause menu, which switches between the panels.</summary>
[FromGame]
public class UI_PauseMenu : UnityEngine.MonoBehaviour
{
}
