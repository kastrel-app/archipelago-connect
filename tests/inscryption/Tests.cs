// The Inscryption adapter (ArchipelagoMod), started like in the game: when the mod's connect
// screen opens, after the player picked a save file or named a new one, it fills in the screen
// and does what its connect button does.
using System;
using System.Linq;
using Archipelago_Inscryption.Archipelago;
using Archipelago_Inscryption.Components;
using UnityEngine.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    using ArchipelagoUI = Archipelago_Inscryption.Components.ArchipelagoUI;

    // not "Inscryption": that would hide the adapter's namespace Kastrel.Connect.Inscryption in here
    static class InscryptionGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Inscryption.Adapter);

        public static void Run()
        {
            Section("inscryption: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[]
            {
                "Archipelago_Inscryption.Components.ArchipelagoUI:OnFileNameConfirmed postfix After",
                "Archipelago_Inscryption.Components.ArchipelagoUI:OnSaveFileSelected postfix After",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: both ways onto the connect screen", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game has one player", patched, run.Patched);

            Section("inscryption: connecting from the connect screen");
            using (var proxy = new Proxy())
            {
                var connect = $"OnConnectButtonPressed(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)";

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var screen = Screen();
                screen.OnSaveFileSelected("Act 1");
                Same("a save was picked: it does what the connect button does, to the proxy over ws", new[] { "OnSaveFileSelected(Act 1)", connect }, World.Calls);
                Same("the screen shows the address", "ws://127.0.0.1:" + proxy.Port, screen.hostNameInputField.text);
                Same("the port", proxy.Port.ToString(), screen.portInputField.text);
                Same("the slot", "Mag", screen.slotNameInputField.text);
                Same("the password", "secret", screen.passwordInputField.text);
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                Screen().OnFileNameConfirmed();
                Same("a new save got its name: the same", new[] { "OnFileNameConfirmed()", connect }, World.Calls);

                Mod(connected: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                screen = Screen();
                screen.OnSaveFileSelected("Act 1");
                Same("already connected: nothing", new[] { "OnSaveFileSelected(Act 1)" }, World.Calls);
                Same("the screen keeps its fields", "archipelago.gg", screen.hostNameInputField.text);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(connecting: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Screen().OnSaveFileSelected("Act 1");
                Same("still connecting: nothing either", new[] { "OnSaveFileSelected(Act 1)" }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                screen = Screen();
                screen.OnSaveFileSelected("Another seed");
                screen.OnSaveFileSelected("Act 1");
                Same("back from a save of another multiworld, which the mod disconnects on purpose: the next save is connected again",
                    new[] { "OnSaveFileSelected(Another seed)", connect, "OnSaveFileSelected(Act 1)", connect }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoUI.OnConnectButtonPressed";
                screen = Screen();
                Same("an error in the mod does not get into the mod's own method", null, Thrown(() => screen.OnSaveFileSelected("Act 1")));
                Check("it is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoUI.OnConnectButtonPressed is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                screen = Screen();
                screen.portInputField = null;
                screen.OnFileNameConfirmed();
                Same("a screen that lacks a field: no connect", new[] { "OnFileNameConfirmed()" }, World.Calls);
                Check("and that is reported too", run.Log.Any(l => l.StartsWith("Error: Could not connect: NullReferenceException")), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                screen = Screen();
                var host = screen.hostNameInputField;
                screen.hostNameInputField = null;
                screen.OnSaveFileSelected("Act 1");
                UnityPlayer.Play(1);
                Same("it waits until the screen has its fields", new[] { "OnSaveFileSelected(Act 1)" }, World.Calls);
                screen.hostNameInputField = host;
                UnityPlayer.Play(0.5f);
                Same("and connects then", new[] { "OnSaveFileSelected(Act 1)", connect }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                screen = Screen();
                screen.hostNameInputField = null;
                screen.OnSaveFileSelected("Act 1");
                UnityPlayer.Play(6);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("nothing is left waiting", 0, UnityPlayer.Coroutines);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                screen = Screen();
                UnityEngine.Object.Destroy(screen);
                screen.OnSaveFileSelected("Act 1");
                UnityPlayer.Play(6);
                Same("a screen that was destroyed counts as not there", new[] { "OnSaveFileSelected(Act 1)" }, World.Calls);
            }

            Mod();
            var stopped = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            var untouched = Screen();
            untouched.OnSaveFileSelected("Act 1");
            Same("Kastrel not running: nothing", new[] { "OnSaveFileSelected(Act 1)" }, World.Calls);
            Same("the screen keeps what the save remembers", "archipelago.gg", untouched.hostNameInputField.text);
            Same("the port too", "38281", untouched.portInputField.text);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Mod();
        }

        /// <summary>
        /// The mod's connect screen as it opens for a new save, with the character limits its
        /// fields have in the mod's own asset bundle: 5 digits for the port, 32 for the others.
        /// </summary>
        static ArchipelagoUI Screen()
        {
            return new ArchipelagoUI
            {
                hostNameInputField = new InputField { characterLimit = 32, text = "archipelago.gg" },
                portInputField = new InputField { characterLimit = 5, text = "38281" },
                slotNameInputField = new InputField { characterLimit = 32 },
                passwordInputField = new InputField { characterLimit = 32 },
            };
        }

        static void Mod(bool connected = false, bool connecting = false)
        {
            ArchipelagoClient.isConnected = connected;
            ArchipelagoClient.isConnecting = connecting;
        }
    }
}
