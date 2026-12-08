// Stand-ins for the types of RhythmDoctor.Archipelago, the Archipelago mod for Rhythm Doctor, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe rhythm-doctor RhythmDoctor.Archipelago.Patches.Menu.ArchipelagoLoginPatch`).
// Their bodies record what the adapter did.
using System.Collections;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;
using RhythmDoctor.Archipelago.Client;

namespace RhythmDoctor.Archipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static StoryClient StoryClient;
    }

    public static class Configuration
    {
        public static LoginInformation? PriorLoginInformation
        {
            get { return World.Static<LoginInformation?>.Value; }
            set
            {
                World.Log("PriorLoginInformation", value.Value.Mode, value.Value.Uri, value.Value.SlotName, value.Value.Password);
                World.Static<LoginInformation?>.Value = value;
            }
        }
    }
}

namespace RhythmDoctor.Archipelago.Client
{
    public enum Mode
    {
        Main
    }

    public struct LoginInformation
    {
        public readonly Mode Mode;
        public readonly string Uri;
        public readonly string SlotName;
        public readonly string Password;

        public LoginInformation(Mode mode, string uri, string slotName, string password = null)
        {
            Mode = mode;
            Uri = uri;
            SlotName = slotName;
            Password = password;
        }
    }

    public sealed class StoryClient
    {
    }
}

namespace RhythmDoctor.Archipelago.Patches.Menu
{
    public static class ArchipelagoLoginPatch
    {
        /// <summary>The mod builds its login screen (a postfix of the game's scnCLS.Start).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ConstructArchipelagoMenuPatch(scnCLS __instance)
        {
            World.Log("ConstructArchipelagoMenuPatch");
        }

        /// <summary>The Reconnect button: the last login goes into the login box, then Connect.</summary>
        public static void OverrideLibraryButtonPatch(ref IEnumerator __result, ref bool __runOriginal, scnCLS __instance)
        {
            World.Use("ArchipelagoLoginPatch.OverrideLibraryButtonPatch");
            __result = null;
            __runOriginal = false;
            var login = Configuration.PriorLoginInformation.Value;
            World.Log("Reconnect", login.Uri + "\n" + login.SlotName + "\n" + login.Password, __instance == World.Static<scnCLS>.Value);
        }
    }
}

/// <summary>Rhythm Doctor's custom level screen, which the mod turns into its login screen (the game's Assembly-CSharp).</summary>
[FromGame]
public class scnCLS : UnityEngine.MonoBehaviour
{
}
