// Stand-ins for the types of KeyWe Archipelago that its adapter uses, with the mod's own names and
// signatures (checked against the newest version by the build; see
// `describe keywe KeyWe_AP_Client.LoginMenuHandler+MessageWindow_Patch`). Their bodies record what
// the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace KeyWe_AP_Client
{
    public class LoginMenuHandler : UnityEngine.MonoBehaviour
    {
        /// <summary>The mod's patches on the game's message window, which it turns into its login.</summary>
        public class MessageWindow_Patch
        {
            /// <summary>After the window opened: the mod builds the four fields into it, unless it is connected or connecting.</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Opened_Postfix(MessageWindow __instance)
            {
                World.Log("Opened_Postfix");
            }

            /// <summary>The Connect button: saves the four values and logs in with them.</summary>
            public static bool Yup_Prefix(MessageWindow __instance)
            {
                World.Use("MessageWindow_Patch.Yup_Prefix");
                World.Log("Yup_Prefix", World.Static<MessageWindow>.Value == __instance ? "the window" : "another window", _server, _port, _slotName, _password);
                return false;
            }
        }

        public static string _password;
        public static ushort _port;
        public static string _server;
        public static string _slotName;
    }

    public class ArchipelagoHandler
    {
        public static bool IsConnected;
        public static bool IsConnecting;
    }
}

/// <summary>
/// KeyWe's message window (the game's Assembly-CSharp). In the game it derives from DialogBox, which
/// derives from Menu; the adapter only hands the window on, so the stand-in leaves those two out.
/// </summary>
[FromGame]
public class MessageWindow : UnityEngine.MonoBehaviour
{
}
