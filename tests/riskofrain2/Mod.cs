// Stand-ins for the types of the Archipelago mod for Risk of Rain 2 that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe riskofrain2 Archipelago.RiskOfRain2.ArchipelagoPlugin`). Their bodies record what the
// adapter did. The last two are of the Archipelago client library, which the mod's package
// brings along and the build checks like the mod's own.
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Helpers;
using Kastrel.Connect.Tests;

namespace Archipelago.RiskOfRain2
{
    public class ArchipelagoPlugin : BepInEx.BaseUnityPlugin
    {
        public ArchipelagoClient AP;
        public static string apServerUri;
        public static int apServerPort;
        public static string apSlotName;
        public static string apPassword;

        public static ArchipelagoPlugin Instance { get; private set; }

        public void OnClick_ConnectToArchipelagoWithButton()
        {
            World.Use("ArchipelagoPlugin.OnClick_ConnectToArchipelagoWithButton");
            World.Log("OnClick_ConnectToArchipelagoWithButton", apServerUri + ":" + apServerPort, apSlotName, apPassword);
        }
    }

    public class ArchipelagoClient
    {
        public ArchipelagoSession session;

        public bool reconnecting { get; set; }
    }
}

namespace Archipelago.RiskOfRain2.UI
{
    public class ArchipelagoConnectButtonController : UnityEngine.MonoBehaviour
    {
        public UnityEngine.GameObject ConnectPanel;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CreateButton()
        {
            World.Log("CreateButton");
        }
    }
}
