// Stand-ins for the types of Peaks of Archipelago, the Archipelago mod for Peaks of Yore, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe peaks-of-yore PeaksOfArchipelago.UI.LoginUI`). Their bodies record what the
// adapter did.
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

namespace PeaksOfArchipelago
{
    public class PeaksOfArchipelago : BepInEx.BaseUnityPlugin
    {
        public static PeaksOfArchipelago Instance { get; private set; }

        public void SaveUserCredentials(string username, string uri, string password)
        {
            World.Use("PeaksOfArchipelago.SaveUserCredentials");
            World.Log("SaveUserCredentials", username, uri, password);
        }
    }
}

namespace PeaksOfArchipelago.UI
{
    /// <summary>The mod's login screen in the main menu. World.Static&lt;bool&gt; true: the menu object it goes into is missing.</summary>
    public class LoginUI
    {
        public UnityEngine.GameObject panel;

        public bool isConnecting;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void CreateLoginUI(Func<string, string, string, Task<bool>> attemptLogin)
        {
            World.Log("CreateLoginUI");
            if (!World.Static<bool>.Value) panel = new UnityEngine.GameObject("LoginScreen(Clone)");
        }

        public Task OnConnectClickedAsync()
        {
            World.Use("LoginUI.OnConnectClickedAsync");
            World.Log("OnConnectClickedAsync");
            return Task.CompletedTask;
        }
    }
}
