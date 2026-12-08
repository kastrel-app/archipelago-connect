// The Super Battle Golf adapter (SBG Archipelago), started like in the game: once the mod's client
// is there, it runs what the mod's apConnect console command runs.
using System;
using System.Linq;
using SbgArchipelago.Ap;
using static Kastrel.Connect.Tests.Checks;
using Plugin = SbgArchipelago.Plugin;

namespace Kastrel.Connect.Tests
{
    // not "SbgArchipelago": that would hide the mod's namespace in here
    static class SuperBattleGolf
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.SBG.Adapter);

        public static void Run()
        {
            Section("super-battle-golf: the game starts");
            Mod(ApConnectionState.Disconnected);
            var run = new AdapterRun(Adapter, null);
            UnityPlayer.Play(3);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Same("and nothing is called", new string[0], World.Calls);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: nothing is patched either, the mod is up already", new string[0], run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("super-battle-golf: connecting");
            using (var proxy = new Proxy())
            {
                var connect = new[] { $"ApConnect(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };

                Mod(ApConnectionState.Disconnected);
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the game can finish loading", new string[0], World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what apConnect does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                UnityPlayer.Play(30);
                Same("only once: the mod keeps its connection", connect, World.Calls);

                Mod(ApConnectionState.Disconnected);
                Start(proxy.Port, 3, role: "join");
                Same("a player who joins connects the same way, every player's game connects", connect, World.Calls);

                Mod(ApConnectionState.Connected);
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(ApConnectionState.Connecting);
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new string[0], World.Calls);

                Plugin.Client = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod's client is there", new string[0], World.Calls);
                Mod(ApConnectionState.Disconnected);
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Plugin.Client = null;
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing is called", new string[0], World.Calls);

                Mod(ApConnectionState.Disconnected);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ApCommands.ApConnect";
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ApCommands.ApConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(ApConnectionState.Disconnected);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Plugin.Client = null;
        }

        /// <summary>The game is started through Kastrel; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role: role));
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod after its Awake, with its client in <paramref name="state"/>.</summary>
        static void Mod(ApConnectionState state)
        {
            Plugin.Client = new SbgArchipelago.Ap.ApClient();
            World.Static<ApConnectionState>.Value = state;
        }
    }
}
