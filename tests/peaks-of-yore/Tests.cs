// The Peaks of Yore adapter (Peaks of Archipelago), started like in the game: when the mod builds
// its login screen in the main menu, the screen gets Kastrel's data and its connect button is pressed.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using PeaksOfArchipelago.UI;
using static Kastrel.Connect.Tests.Checks;
using Plugin = PeaksOfArchipelago.PeaksOfArchipelago;

namespace Kastrel.Connect.Tests
{
    // not "PeaksOfYore": that is the adapter's namespace
    static class PeaksOfYoreGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.PeaksOfYore.Adapter);

        public static void Run()
        {
            Section("peaks-of-yore: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[] { "PeaksOfArchipelago.UI.LoginUI:CreateLoginUI prefix Before, postfix After" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("every player's game connects, whatever the role: the login screen", patched, run.Patched);

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("the login screen", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("peaks-of-yore: connecting from the login screen");
            LoginUI login;
            using (var proxy = new Proxy())
            {
                var filled = new[] { $"SaveUserCredentials(Mag, ws://127.0.0.1:{proxy.Port}, secret)", "CreateLoginUI()" };
                var connect = filled.Concat(new[] { "OnConnectClickedAsync()" }).ToArray();

                Mod();
                run = Start(proxy.Port, 1, out login);
                Same("the screen fills its fields with Kastrel's data, the proxy over ws, but waits a moment", filled, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                run = Start(proxy.Port, 0.5f, out login);
                login.isConnecting = true;
                UnityPlayer.Play(3);
                Same("the player pressed connect first: nothing", filled, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Start(proxy.Port, 0.5f, out login);
                UnityEngine.Object.Destroy(login.panel);
                UnityPlayer.Play(3);
                Same("the screen is gone, the mod connected: nothing either", filled, World.Calls);

                run = Start(proxy.Port, 3, out login, menu: false);
                Same("no menu object for the screen: nothing", filled, World.Calls);
                Check("and it says so", run.Log.Contains("Info: No login screen in this menu. Waiting for the next one."), string.Join(" | ", run.Log));
                World.Static<bool>.Value = false;
                new LoginUI().CreateLoginUI(null);
                UnityPlayer.Play(3);
                Same("the next main menu builds it: connected then", filled.Concat(connect).ToArray(), World.Calls);

                Instance(null);
                run = Start(proxy.Port, 3, out login);
                Same("the mod not up: the screen is built as usual, nothing more", new[] { "CreateLoginUI()" }, World.Calls);
                Check("and it says so", run.Log.Any(l => l.StartsWith("Error: Could not fill in the login screen") && l.EndsWith("Connect in the game as usual.")), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "PeaksOfArchipelago.SaveUserCredentials";
                new LoginUI().CreateLoginUI(null);
                UnityPlayer.Play(3);
                Same("saving fails: the screen is still built", new[] { "CreateLoginUI()" }, World.Calls);
                Check("and the error is reported with its own message",
                    run.Log.Contains("Error: Could not fill in the login screen: InvalidOperationException: PeaksOfArchipelago.SaveUserCredentials is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "LoginUI.OnConnectClickedAsync";
                new LoginUI().CreateLoginUI(null);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: LoginUI.OnConnectClickedAsync is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = Start(World.ClosedPort(), 3, out login);
            Same("Kastrel not running: the screen as usual, with what the player typed last", new[] { "CreateLoginUI()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));

            var closing = new Proxy();
            run = Start(closing.Port, 0.5f, out login);
            closing.Dispose();
            UnityPlayer.Play(3);
            Same("Kastrel closed in the moment before connecting: no connect", 2, World.Calls.Count);
            Check("and the player is told so", run.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", run.Log));
            Instance(null);
        }

        /// <summary>The game is started through Kastrel and the main menu builds the login screen (unless the menu object for it is missing); then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, out LoginUI login, bool menu = true)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            World.Static<bool>.Value = !menu;
            login = new LoginUI();
            login.CreateLoginUI(null);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static void Mod()
        {
            Instance((Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin)));
        }

        static void Instance(Plugin mod)
        {
            typeof(Plugin).GetProperty(nameof(Plugin.Instance)).SetValue(null, mod);
        }
    }
}
