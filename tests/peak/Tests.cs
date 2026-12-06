// The PEAK adapter (PEAKPELAGO), started like in the game: when the main menu is up, it does what
// the connect button on the mod's page in the pause menu does.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Peak.AP;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "Peak": that would hide the mod's namespace Peak.AP in here
    static class PeakGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.PEAK.Adapter);

        public static void Run()
        {
            Section("peak: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's game: nothing either, the host connects", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Joining another player's game")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("the host's game: the main menu", new[] { "MainMenu:Start postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("peak: connecting from the main menu");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "MainMenu.Start()", $"SetConnectionDetails(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)", "Connect()" };

                Mod("Disconnected");
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the menu can finish loading", new[] { "MainMenu.Start()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod("Connected");
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "MainMenu.Start()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod("Connecting...", connecting: true);
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { "MainMenu.Start()" }, World.Calls);

                Mod("Disconnected");
                run = Start(proxy.Port, 3);
                World.Unity(new MainMenu(), "Start");
                UnityPlayer.Play(3);
                Same("back in the main menu after a run, which the mod disconnects on purpose: connected again",
                    connect.Concat(connect).ToArray(), World.Calls);

                Instance(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { "MainMenu.Start()" }, World.Calls);
                Mod("Disconnected");
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Instance(null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                var gone = Mod("Disconnected");
                UnityEngine.Object.Destroy(gone);
                run = Start(proxy.Port, 25);
                Same("a mod object that was destroyed counts as not there", new[] { "MainMenu.Start()" }, World.Calls);

                Mod("Disconnected");
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "PeakArchipelagoPlugin.Connect";
                World.Unity(new MainMenu(), "Start");
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: PeakArchipelagoPlugin.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod("Disconnected");
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "MainMenu.Start()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
        }

        /// <summary>The host's game is started through Kastrel and the main menu opens; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            World.Unity(new MainMenu(), "Start");
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static PeakArchipelagoPlugin Mod(string status, bool connecting = false)
        {
            var mod = (PeakArchipelagoPlugin)RuntimeHelpers.GetUninitializedObject(typeof(PeakArchipelagoPlugin));
            mod._status = status;
            mod._isConnecting = connecting;
            Instance(mod);
            return mod;
        }

        static void Instance(PeakArchipelagoPlugin mod)
        {
            typeof(PeakArchipelagoPlugin).GetProperty(nameof(PeakArchipelagoPlugin._instance)).SetValue(null, mod);
        }
    }
}
