// Stand-ins for the types of the Hot Lava Archipelago plugin that its adapter uses, with the mod's
// own names and signatures (checked against the newest version by the build; see
// `describe hot-lava HotLavaArchipelagoPlugin.Archipelago.Multiworld`). Their bodies record what
// the adapter did; how the mod behaves is kept in World.Static<HotLavaMod>.
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BepInEx.Configuration;
using Kastrel.Connect.Tests;

namespace HotLavaArchipelagoPlugin
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static ConfigEntry<string> ConfigArchipelagoHost;
    }
}

namespace HotLavaArchipelagoPlugin.Archipelago
{
    public static class Multiworld
    {
        public static bool Connected
        {
            get
            {
                World.Use("Multiworld.Connected");
                return World.Static<HotLavaMod>.Value.Connected;
            }
        }

        public static Task ConnectDirect(string host, int port, string playerName, string password)
        {
            World.Use("Multiworld.ConnectDirect");
            World.Log("ConnectDirect", host, port, playerName, password);
            var mod = World.Static<HotLavaMod>.Value;
            if (mod.Hang != null) return mod.Hang.Task;
            mod.Connected = mod.Succeeds;
            return Task.CompletedTask;
        }
    }
}

namespace HotLavaArchipelagoPlugin.UI
{
    public static class ModsMenuFactory
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void InstallModsButton(Klei.HotLava.UI.PauseMenu pauseMenu)
        {
            World.Log("InstallModsButton");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void InstallArchipelagoButton(Klei.HotLava.MenuTransition hamburgerMenu)
        {
            World.Log("InstallArchipelagoButton");
        }
    }
}

namespace Klei.HotLava
{
    /// <summary>Hot Lava's menu screens (the game's Assembly-CSharp); the hamburger menu is one.</summary>
    [FromGame]
    public class MenuTransition : UnityEngine.MonoBehaviour
    {
    }
}

namespace Klei.HotLava.UI
{
    /// <summary>Hot Lava's pause menu (the game's Assembly-CSharp).</summary>
    [FromGame]
    public class PauseMenu : UnityEngine.MonoBehaviour
    {
    }
}

namespace Kastrel.Connect.Tests
{
    /// <summary>How the stand-in of the Hot Lava mod behaves.</summary>
    sealed class HotLavaMod
    {
        public bool Connected;
        public bool Succeeds = true;
        public TaskCompletionSource<bool> Hang;
    }
}
