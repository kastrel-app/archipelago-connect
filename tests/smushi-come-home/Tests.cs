// The Smushi Come Home adapter, started like in the game: when the player presses start and the mod
// builds its connection screen, it does what that screen's connect button does.
using System;
using System.Linq;
using Smushi_AP_Client;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class SmushiComeHome
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Smushi.Adapter);

        public static void Run()
        {
            Section("smushi-come-home: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's connection screen", new[] { "Smushi_AP_Client.LoginHandler:CreateMenu postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("smushi-come-home: connecting from the connection screen");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "CreateMenu()", $"Connect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)" };

                var login = Mod();
                run = Start(proxy.Port, 0.25f);
                Same("nothing in the first moment, so the screen can finish", new[] { "CreateMenu()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Same("the port as the screen's text", proxy.Port.ToString(), login.Port);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod();
                run = Start(proxy.Port, 3, "join");
                Same("every player's game connects, whatever the role", connect, World.Calls);

                Mod();
                ArchipelagoHandler.IsConnected = true;
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "CreateMenu()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod();
                ArchipelagoHandler.IsConnecting = true;
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { "CreateMenu()" }, World.Calls);

                login = Mod();
                Start(proxy.Port, 3);
                ArchipelagoHandler.IsConnected = false;
                login.CreateMenu(null);
                UnityPlayer.Play(3);
                Same("the connection was lost and the player presses start again: connected again",
                    connect.Concat(connect).ToArray(), World.Calls);

                login = Mod();
                PluginMain.LoginHandler = null;
                Start(proxy.Port, 5, menu: login);
                Same("it waits until the mod is up", new[] { "CreateMenu()" }, World.Calls);
                PluginMain.LoginHandler = login;
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                login = Mod();
                PluginMain.LoginHandler = null;
                run = Start(proxy.Port, 15, menu: login);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                login = Mod();
                UnityEngine.Object.Destroy(login);
                Start(proxy.Port, 15, menu: login);
                Same("a mod object that was destroyed counts as not there", new[] { "CreateMenu()" }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "LoginHandler.Connect";
                PluginMain.LoginHandler.CreateMenu(null);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: LoginHandler.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var saved = Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "CreateMenu()" }, World.Calls);
            Same("the screen keeps what the mod saved", "archipelago.gg", saved.Server);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            PluginMain.LoginHandler = null;
        }

        /// <summary>The game is started through Kastrel and the player presses start; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host", LoginHandler menu = null)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role));
            (menu ?? PluginMain.LoginHandler).CreateMenu(null);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod as its Awake left it: not connected, its login object made.</summary>
        static LoginHandler Mod()
        {
            ArchipelagoHandler.IsConnected = false;
            ArchipelagoHandler.IsConnecting = false;
            return PluginMain.LoginHandler = new LoginHandler();
        }
    }
}
