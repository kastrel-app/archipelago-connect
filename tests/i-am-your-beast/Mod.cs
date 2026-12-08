// Stand-ins for the types of the Archipelago mod for I Am Your Beast that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe i-am-your-beast IAmYourBeastArchipelago.Helpers.UIHelpers`). Their bodies record what
// the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace IAmYourBeastArchipelago.Helpers
{
    public class UIHelpers : UnityEngine.MonoBehaviour
    {
        private string host = "archipelago.gg:";

        private string slotName = "";

        private string password = "";

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OnGUI()
        {
            World.Log("UIHelpers.OnGUI");
        }

        private void AttemptConnect()
        {
            World.Use("UIHelpers.AttemptConnect");
            World.Log("AttemptConnect", host, slotName, password);
            Archipelago.ArchipelagoManager.IsConnected = World.Static<BeastServer>.Value.Accepts;
        }
    }
}

namespace IAmYourBeastArchipelago.Archipelago
{
    public static class ArchipelagoManager
    {
        public static bool IsConnected;
    }
}
