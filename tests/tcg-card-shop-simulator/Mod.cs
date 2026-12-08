// Stand-ins for the types of TCG_AP_Client, the Archipelago mod for TCG Card Shop Simulator, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe tcg-card-shop-simulator ApClient.Plugin`). Their bodies record what the adapter
// did; what the mod is doing right now is in World.Static<TcgState>.
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

namespace ApClient
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static ApClient.Archipelago.ArchipelagoHandler ArchipelagoHandler;

        public static Task<bool> ConnectAsync(string ip, string password, string slot)
        {
            World.Use("Plugin.ConnectAsync");
            World.Log("ConnectAsync", ip, password, slot);
            return World.Static<TcgState>.Value.Result.Task;
        }
    }

    public class Util : UnityEngine.MonoBehaviour
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetTitleInteractable(bool interactable)
        {
            World.Log("SetTitleInteractable", interactable);
        }
    }
}

namespace ApClient.Archipelago
{
    public class ArchipelagoHandler : UnityEngine.MonoBehaviour
    {
        public bool IsConnected { get { return World.Static<TcgState>.Value.Connected; } }
    }
}

namespace ApClient.UI
{
    public class ConnectionMenu : UnityEngine.MonoBehaviour
    {
        public static ConnectionMenu _instance;
        public static string state = "Not Connected";

        public static bool ButtonInteractable()
        {
            return World.Static<TcgState>.Value.Button;
        }

        public static void SetState(string newState, bool buttonActive)
        {
            World.Log("SetState", newState, buttonActive);
            state = newState;
            World.Static<TcgState>.Value.Button = buttonActive;
        }
    }
}

namespace Kastrel.Connect.Tests
{
    /// <summary>What TCG_AP_Client is doing, which its real types keep in fields the stand-ins leave out.</summary>
    sealed class TcgState
    {
        public bool Connected;
        public bool Button = true;
        public TaskCompletionSource<bool> Result = new TaskCompletionSource<bool>();
    }
}
