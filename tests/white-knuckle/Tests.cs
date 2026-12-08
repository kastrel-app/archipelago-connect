// The White Knuckle adapter (WKRando), started like in the game: when a run has loaded, it does what
// the mod's "connect" command in the console does.
using System;
using System.Linq;
using WKRando;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "WhiteKnuckle": that is the adapter's own namespace
    static class WhiteKnuckleGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.WhiteKnuckle.Adapter);

        public static void Run()
        {
            Section("white-knuckle: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the run manager", new[] { "CL_GameManager:Awake postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a single player game: the role does not matter", new[] { "CL_GameManager:Awake postfix After" }, run.Patched);

            Section("white-knuckle: connecting when a run has loaded");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "CL_GameManager.Awake()", $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };

                Mod(loaded: true);
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the run can finish loading", new[] { "CL_GameManager.Awake()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect command does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("the mod is connected", ArchipelagoClient.Connected);

                World.Unity(new CL_GameManager(), "Awake");
                UnityPlayer.Play(3);
                Same("the next run, still connected: nothing", connect.Concat(new[] { "CL_GameManager.Awake()" }), World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                ArchipelagoClient.Connected = false;
                World.Unity(new CL_GameManager(), "Awake");
                UnityPlayer.Play(3);
                Same("the next run after the connection was lost: connected again",
                    connect.Concat(new[] { "CL_GameManager.Awake()" }).Concat(connect), World.Calls);

                Mod(loaded: true, connected: true);
                Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "CL_GameManager.Awake()" }, World.Calls);

                Mod(loaded: true, connecting: true);
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { "CL_GameManager.Awake()" }, World.Calls);

                Mod(loaded: false);
                Start(proxy.Port, 30);
                Same("it waits until the run has loaded", new[] { "CL_GameManager.Awake()" }, World.Calls);
                Plugin.Loaded = true;
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Mod(loaded: false);
                run = Start(proxy.Port, 65);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing was done", new[] { "CL_GameManager.Awake()" }, World.Calls);

                Mod(loaded: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.Connect";
                World.Unity(new CL_GameManager(), "Awake");
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(loaded: true);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "CL_GameManager.Awake()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Mod(loaded: false);
        }

        /// <summary>The game is started through Kastrel and a run begins; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            World.Unity(new CL_GameManager(), "Awake");
            UnityPlayer.Play(seconds);
            return run;
        }

        static void Mod(bool loaded, bool connected = false, bool connecting = false)
        {
            Plugin.Loaded = loaded;
            ArchipelagoClient.Connected = connected;
            ArchipelagoClient.Connecting = connecting;
        }
    }
}
