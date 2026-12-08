// Stand-ins for the types of the CloverPit Archipelago mod that its adapter uses, with the mod's
// own names and signatures (checked against the newest version by the build; see
// `describe clover-pit APConnectUI APState`). The mod keeps them outside any namespace, so they
// are outside any namespace here too. Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

/// <summary>The mod's connect panel: three text fields and the Connect button.</summary>
public class APConnectUI : UnityEngine.MonoBehaviour
{
    public string host = "archipelago.gg:38281";
    public string slotName = "";
    public string password = "";
    public bool isConnecting = false;

    [MethodImpl(MethodImplOptions.NoInlining)]
    void OnGUI()
    {
        World.Log("OnGUI");
    }

    Task StartConnect()
    {
        World.Use("APConnectUI.StartConnect");
        World.Log("StartConnect", host, slotName, password);
        return Task.CompletedTask;
    }
}

public static class APState
{
    public static bool IsConnected = false;
    public static bool IsAPUIOpen = false;
}
