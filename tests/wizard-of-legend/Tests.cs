// The Wizard of Legend adapter (WoLArchipelago), started like in the game: when the title screen is
// up, it does what the connect button of the mod's F1 window does.
using System;
using System.Linq;
using System.Reflection;
using WoLArchipelago;
using WolWindow = WoLArchipelago.ArchipelagoUI; // not ArchipelagoUI: Valheim's stand-in has that name without a namespace
using WoLArchipelago.Patches;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class WizardOfLegend
    {
        static readonly Type Adapter = typeof(global::Kastrel.Connect.WizardOfLegend.Adapter);
        const string Patch = "WoLArchipelago.Patches.TitleScreenPatches+TitleScreenStartPatch:Postfix postfix After";

        public static void Run()
        {
            Section("wizard-of-legend: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's title screen patch", new[] { Patch }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects in this single player game", new[] { Patch }, run.Patched);

            Section("wizard-of-legend: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var first = new[] { "TitleScreen.Start()", $"Connect(127.0.0.1, {proxy.Port}, Mag, secret, False)" };

                Mod("Disconnected");
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the title screen can finish loading", new[] { "TitleScreen.Start()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, host and port apart as the window has them", first, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod("Disconnected");
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                TitleScreenOpens();
                UnityPlayer.Play(3);
                Same("a player with the join role connects as well", first, World.Calls);

                Mod("Failed: Invalid Slot", connectedOnce: true);
                Start(proxy.Port, 3);
                Same("after an earlier login it says so, as the button does", new[] { "TitleScreen.Start()", $"Connect(127.0.0.1, {proxy.Port}, Mag, secret, True)" }, World.Calls);

                Mod("Online", connected: true);
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "TitleScreen.Start()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                foreach (var busy in new[] { "Connecting...", "Offline", "Connection Lost!" })
                {
                    Mod(busy);
                    Start(proxy.Port, 3);
                    Same("the mod is busy (" + busy + "): nothing", new[] { "TitleScreen.Start()" }, World.Calls);
                }

                Mod("Error: refused");
                Start(proxy.Port, 3);
                Status("Error: refused");
                TitleScreenOpens();
                UnityPlayer.Play(3);
                Same("back on the title screen after a failed login: connected again",
                    new[] { "TitleScreen.Start()", $"Connect(127.0.0.1, {proxy.Port}, Mag, secret, False)", "TitleScreen.Start()", $"Connect(127.0.0.1, {proxy.Port}, Mag, secret, False)" }, World.Calls);

                Manager(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { "TitleScreen.Start()" }, World.Calls);
                Mod("Disconnected");
                UnityPlayer.Play(0.5f);
                Same("and connects then", first, World.Calls);

                Mod("Disconnected");
                Window(null);
                Start(proxy.Port, 5);
                Same("it waits for the mod's window too", new[] { "TitleScreen.Start()" }, World.Calls);
                Window(new WolWindow());
                UnityPlayer.Play(0.5f);
                Same("and connects then", first, World.Calls);

                Manager(null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod("Disconnected");
                var gone = new WolWindow();
                Window(gone);
                UnityEngine.Object.Destroy(gone);
                Start(proxy.Port, 25);
                Same("a window that was destroyed counts as not there", new[] { "TitleScreen.Start()" }, World.Calls);

                Mod("Disconnected");
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "APManager.Connect";
                TitleScreenOpens();
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: APManager.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod("Disconnected");
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "TitleScreen.Start()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Manager(null);
            Window(null);
        }

        /// <summary>The game is started through Kastrel and the title screen opens; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            TitleScreenOpens();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The game's title screen starts, and with it the mod's patch on it.</summary>
        static void TitleScreenOpens()
        {
            TitleScreenPatches.TitleScreenStartPatch.Postfix(new TitleScreen());
        }

        /// <summary>The mod as its Awake left it: its manager and its F1 window.</summary>
        static void Mod(string status, bool connected = false, bool connectedOnce = false)
        {
            Manager(new APManager());
            Status(status);
            Set(Plugin.AP, nameof(APManager.IsConnected), connected);
            var window = new WolWindow();
            typeof(WolWindow).GetField("_hasConnectedOnce", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, connectedOnce);
            Window(window);
        }

        static void Status(string status)
        {
            Set(Plugin.AP, nameof(APManager.StatusMessage), status);
        }

        static void Manager(APManager manager)
        {
            typeof(Plugin).GetProperty(nameof(Plugin.AP)).SetValue(null, manager);
        }

        static void Window(WolWindow window)
        {
            typeof(WolWindow).GetProperty(nameof(WolWindow.Instance)).SetValue(null, window);
        }

        static void Set(object target, string property, object value)
        {
            target.GetType().GetProperty(property).SetValue(target, value);
        }
    }
}
