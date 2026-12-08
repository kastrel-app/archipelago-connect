// The Burglin' Gnomes adapter, started like in the game: a moment after the start it does what
// the connect button of the mod's F6 overlay does.
using System;
using System.Linq;
using BurglinGnomesArchipelago;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class BurglinGnomes
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.BurglinGnomes.Adapter);

        public static void Run()
        {
            Section("burglin-gnomes: the game starts");
            Mod(connected: false);
            var run = new AdapterRun(Adapter, null);
            UnityPlayer.Play(3);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Same("and nothing is called", new string[0], World.Calls);
            Same("nothing waits either", 0, UnityPlayer.Coroutines);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            using (var proxy = new Proxy())
            {
                var connect = new[] { $"Connect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)" };

                Mod(connected: false);
                run = Start(proxy.Port, 0.5f);
                Same("started by Kastrel: it patches nothing, the mod is up already", new string[0], run.Patched);
                Check("and says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Section("burglin-gnomes: connecting after the start");
                Same("nothing in the first moment, so the other mods can finish loading", new string[0], World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                UnityPlayer.Play(30);
                Same("once: the mod does not drop the connection on its own", connect, World.Calls);

                Mod(connected: false);
                Start(proxy.Port, 3, role: "join");
                Same("a player who joined connects just the same: every game has its own connection", connect, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("already connected, as with the mod's own connect on launch: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Plugin.Archipelago = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod made its manager", new string[0], World.Calls);
                Mod(connected: false);
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Plugin.Archipelago = null;
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing was called", new string[0], World.Calls);

                Mod(connected: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoManager.Connect";
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoManager.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(connected: false);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Plugin.Archipelago = null;
        }

        /// <summary>The game is started through Kastrel; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role: role));
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod after its Awake: its manager is there, connected (its own connect on launch) or not.</summary>
        static void Mod(bool connected)
        {
            var manager = new ArchipelagoManager();
            typeof(ArchipelagoManager).GetProperty(nameof(ArchipelagoManager.Connected)).SetValue(manager, connected);
            Plugin.Archipelago = manager;
        }
    }
}
