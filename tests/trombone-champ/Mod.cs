// Stand-ins for the types of Archipelago for Trombone Champ that its adapter uses, with the mod's own
// names and signatures (checked against the newest version by the build; see
// `describe trombone-champ APTromboneChampMod.APHandler`). Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace APTromboneChampMod
{
    public class ArchipelagoPlugin : BepInEx.BaseUnityPlugin
    {
        public static ArchipelagoPlugin Instance;
    }

    public static class APHandler
    {
        public static int APSlot = -1;

        /// <summary>Logs in at once, as the mod does; the slot is set when the test lets the login succeed.</summary>
        public static void ConnectToAP(string host, int port, string slot, string pass)
        {
            World.Use("APHandler.ConnectToAP");
            World.Log("ConnectToAP", host, port, slot, pass);
            if (World.Static<bool>.Value) APSlot = 1;
        }
    }
}

/// <summary>Trombone Champ's level select (the game's Assembly-CSharp).</summary>
[FromGame]
public class LevelSelectController : UnityEngine.MonoBehaviour
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void populateSongNames(bool isNewCollection)
    {
        World.Log("LevelSelectController.populateSongNames");
    }
}
