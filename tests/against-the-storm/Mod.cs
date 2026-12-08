// Stand-ins for the types of Against the Storm for Archipelago that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe against-the-storm Ryguy9999.ATS.ATSForAP.ArchipelagoService`). Their bodies record
// what the adapter did. What the mod keeps in PlayerPrefs for the game profile is in
// World.Static<AtsProfile>.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using Kastrel.Connect.Tests;
using QFSW.QC;

namespace Ryguy9999.ATS.ATSForAP
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static Plugin Instance;
    }

    public class ArchipelagoService : Eremite.Services.GameService
    {
        public static ArchipelagoSession session;

        /// <summary>ap.c: connects with what the game profile remembers.</summary>
        public static IEnumerator<ICommandAction> InitializeAPConnectionShortcut()
        {
            World.Use("ArchipelagoService.InitializeAPConnectionShortcut");
            var saved = World.Static<AtsProfile>.Value;
            return InitializeAPConnection(saved.Url, saved.Slot, null);
        }

        /// <summary>ap.connect: refuses a game profile that remembers another address or slot.</summary>
        public static IEnumerator<ICommandAction> AttemptInitializeAPConnection(string url, string player, string password)
        {
            World.Log("AttemptInitializeAPConnection", url, player, password);
            var saved = World.Static<AtsProfile>.Value;
            if ((saved.Url != "" && saved.Url != url) || (saved.Slot != "" && saved.Slot != player))
            {
                yield return null;
            }
            else
            {
                var connect = InitializeAPConnection(url, player, password);
                while (connect.MoveNext()) yield return connect.Current;
            }
        }

        /// <summary>ap.connectForce. Like every console command in steps, it does nothing until it is run.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IEnumerator<ICommandAction> InitializeAPConnection(string url, string player, string password)
        {
            World.Log("InitializeAPConnection", url, player, password);
            session = new ArchipelagoSession();
            // outside a settlement the mod throws after a login that failed, and keeps the session
            World.Use("ArchipelagoService.login");
            var saved = World.Static<AtsProfile>.Value;
            saved.Url = url;
            saved.Slot = player;
            yield return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EnterGame()
        {
            World.Log("EnterGame");
        }

        public static void DisconnectFromGame()
        {
            World.Log("DisconnectFromGame");
            session = null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool HasReceivedBiome(string biome)
        {
            World.Log("HasReceivedBiome", biome);
            return true;
        }
    }
}

namespace Eremite.Services
{
    /// <summary>The game's base class for the services of a settlement (Assembly-CSharp).</summary>
    [FromGame]
    public class GameService
    {
    }
}

namespace QFSW.QC
{
    /// <summary>
    /// A step of a console command (Quantum Console, part of the game). An interface there; a
    /// class here, because [FromGame] cannot mark an interface. Only its name is used.
    /// </summary>
    [FromGame]
    public abstract class ICommandAction
    {
    }
}
