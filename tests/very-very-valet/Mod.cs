// Stand-ins for the types of Parkipelago, the Archipelago mod for Very Very Valet, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe very-very-valet VeryVeryValetAPClient.ArchipelagoHandler`). Their bodies record
// what the adapter did. The last three are the game's own.
using System;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace VeryVeryValetAPClient
{
    public class PluginMain : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoHandler ArchipelagoHandler;
    }

    public class ArchipelagoHandler : UnityEngine.MonoBehaviour
    {
        public volatile bool connectionFinished;

        private string Server { get; set; }

        public bool IsConnected => World.Static<ValetState>.Value.Connected;

        // raised by the mod after the login; the tests raise it through its field
#pragma warning disable CS0067
        public event Action OnConnected;
#pragma warning restore CS0067

        public void CreateSession(string server, string slot, string password)
        {
            World.Use("ArchipelagoHandler.CreateSession");
            World.Log("CreateSession", server, slot, password);
            Server = server;
        }

        public void Connect()
        {
            World.Use("ArchipelagoHandler.Connect");
            World.Log("Connect");
        }
    }
}

namespace VeryVeryValetAPClient.Hooks
{
    public class ScreenUI_SaveSelect_Patches
    {
        // the mod's postfix on the game's ScreenUI_SaveSelect.ScreenShow
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnScreenShow(ScreenUI_SaveSelect __instance, bool doShow)
        {
            World.Log("OnScreenShow", doShow);
        }
    }
}

namespace Kastrel.Connect.Tests
{
    /// <summary>What the stand-ins here keep without a field of their own.</summary>
    sealed class ValetState
    {
        public bool Connected;
        public Action SlotLoaded;
    }
}

/// <summary>The game's save select screen, which the mod makes its connect screen (the game's Assembly-CSharp).</summary>
[FromGame]
public class ScreenUI_SaveSelect : SplitScreenUI
{
    void _finishSelect(int slot)
    {
        World.Use("ScreenUI_SaveSelect._finishSelect");
        World.Log("_finishSelect", slot);
    }
}

/// <summary>The game's split screen menus; the mod casts the save select screen to it.</summary>
[FromGame]
public class SplitScreenUI : UnityEngine.MonoBehaviour
{
}

/// <summary>The game's save files. Setting the slot loads it, then calls back.</summary>
[FromGame]
public static class PlayerSave
{
    public static void SetActiveSlot(int slot, Action onLoaded)
    {
        World.Use("PlayerSave.SetActiveSlot");
        World.Log("SetActiveSlot", slot);
        World.Static<ValetState>.Value.SlotLoaded = onLoaded;
    }
}
