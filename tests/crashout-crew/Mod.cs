// Stand-ins for the types of the Archipelago client for Crashout Crew that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe crashout-crew CrashoutCrew_APClient.ArchipelagoHandler`). Their bodies record what the
// adapter did.
using System;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace CrashoutCrew_APClient
{
    public class ArchipelagoHandler : UnityEngine.MonoBehaviour
    {
        public static ArchipelagoHandler Instance;
        public volatile bool connectionFinished = true;

        public bool IsConnected => World.Static<CrashoutCrewState>.Value.Connected;

        public event Action<string, string> OnConnected;
        public event Action<string> OnConnectionFailed;

        public bool CreateSession(string server, string slot, string password)
        {
            World.Use("ArchipelagoHandler.CreateSession");
            World.Log("CreateSession", server, slot, password);
            connectionFinished = false;
            World.Static<CrashoutCrewState>.Value.Slot = slot;
            return !World.Static<CrashoutCrewState>.Value.BadAddress;
        }

        /// <summary>The mod logs in over some frames; here the server answers at once, as the test set it.</summary>
        public void Connect()
        {
            World.Use("ArchipelagoHandler.Connect");
            World.Log("Connect");
            var state = World.Static<CrashoutCrewState>.Value;
            if (state.Answer == null) return;
            connectionFinished = true;
            state.Connected = state.Answer == "ok";
            if (state.Connected) OnConnected?.Invoke("seed", state.Slot);
            else OnConnectionFailed?.Invoke(state.Answer);
        }

        public void Reset()
        {
            World.Log("Reset");
            connectionFinished = true;
        }
    }
}

namespace CrashoutCrew_APClient.Patches
{
    public class Title_Patches
    {
        /// <summary>The mod's prefix of the game's Title.Start.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Start(Title __instance)
        {
            World.Log("Title.Start");
        }

        public static void HandleConnected(string seed, string slot)
        {
            World.Log("HandleConnected", seed, slot);
            ArchipelagoHandler.Instance.OnConnected -= HandleConnected;
            ArchipelagoHandler.Instance.OnConnectionFailed -= HandleConnectionFailed;
        }

        public static void HandleConnectionFailed(string reason)
        {
            World.Log("HandleConnectionFailed", reason);
            ArchipelagoHandler.Instance.OnConnected -= HandleConnected;
            ArchipelagoHandler.Instance.OnConnectionFailed -= HandleConnectionFailed;
        }
    }

    public static class Options_Patches
    {
        /// <summary>The mod's prefix of the game's Options.AddGameSettings: it adds the connect button.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AddGameSettings()
        {
            World.Log("AddGameSettings");
        }
    }
}

/// <summary>Crashout Crew's title screen (the game's febjam assembly); the mod's patch takes one.</summary>
[FromGame]
public class Title : UnityEngine.MonoBehaviour
{
}
