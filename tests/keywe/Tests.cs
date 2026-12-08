// The KeyWe adapter, started like in the game: when the mod has built its login into a message
// window, it does what the window's Connect button does.
using System;
using System.Linq;
using KeyWe_AP_Client;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Keywe
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.KeyWe.Adapter);
        const string Hook = "KeyWe_AP_Client.LoginMenuHandler+MessageWindow_Patch:Opened_Postfix postfix After";

        public static void Run()
        {
            Section("keywe: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's login window", new[] { Hook }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the second player's game: the same, both players connect", new[] { Hook }, run.Patched);

            Section("keywe: connecting from the login window");
            using (var proxy = new Proxy())
            {
                var press = $"Yup_Prefix(the window, ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)";

                Mod();
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the window can settle", new[] { "Opened_Postfix()" }, World.Calls);
                Same("and the fields keep what was typed", "archipelago.gg", LoginMenuHandler._server);
                UnityPlayer.Play(1);
                Same("then it does what the Connect button does, to the proxy over ws", new[] { "Opened_Postfix()", press }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                Open();
                UnityPlayer.Play(3);
                Same("the second player's game connects just so", new[] { "Opened_Postfix()", press }, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("a message of the game while connected: no login, nothing", new[] { "Opened_Postfix()" }, World.Calls);
                Same("nothing is said either", 1, run.Log.Count);

                Mod(connecting: true);
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { "Opened_Postfix()" }, World.Calls);

                Mod();
                run = Start(proxy.Port, 1);
                ArchipelagoHandler.IsConnected = true;
                UnityPlayer.Play(2);
                Same("the player pressed Connect first: nothing more", new[] { "Opened_Postfix()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod();
                run = Start(proxy.Port, 3);
                ArchipelagoHandler.IsConnected = true;
                Open();
                UnityPlayer.Play(3);
                Same("a later message while connected changes nothing", new[] { "Opened_Postfix()", press, "Opened_Postfix()" }, World.Calls);
                ArchipelagoHandler.IsConnected = false;
                Open();
                UnityPlayer.Play(3);
                Same("the connection was lost and the mod shows its login again: connected again",
                    new[] { "Opened_Postfix()", press, "Opened_Postfix()", "Opened_Postfix()", press }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityEngine.Object.Destroy(Open());
                UnityPlayer.Play(25);
                Same("a window that went away is not pressed", new[] { "Opened_Postfix()" }, World.Calls);
                Check("and it does not wait forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "MessageWindow_Patch.Yup_Prefix";
                Open();
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: MessageWindow_Patch.Yup_Prefix is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "Opened_Postfix()" }, World.Calls);
            Same("the fields keep the server that was typed", "archipelago.gg", LoginMenuHandler._server);
            Same("the port", (ushort)38281, LoginMenuHandler._port);
            Same("the slot", "typed by hand", LoginMenuHandler._slotName);
            Same("and the password", "", LoginMenuHandler._password);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            World.Static<MessageWindow>.Value = null;
        }

        /// <summary>The game is started through Kastrel and the mod builds its login into a message window; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Open();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>A message window of the game opens, and the mod's patch on that runs.</summary>
        static MessageWindow Open()
        {
            var window = new UnityEngine.GameObject("MessageWindow").AddComponent<MessageWindow>();
            World.Static<MessageWindow>.Value = window;
            LoginMenuHandler.MessageWindow_Patch.Opened_Postfix(window);
            return window;
        }

        /// <summary>The mod with what the player typed last time, as it loads that when the game starts.</summary>
        static void Mod(bool connected = false, bool connecting = false)
        {
            ArchipelagoHandler.IsConnected = connected;
            ArchipelagoHandler.IsConnecting = connecting;
            LoginMenuHandler._server = "archipelago.gg";
            LoginMenuHandler._port = 38281;
            LoginMenuHandler._slotName = "typed by hand";
            LoginMenuHandler._password = "";
        }
    }
}
