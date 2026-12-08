// The Crashout Crew adapter, started like in the game: when the title screen is up and the mod
// added its connect button to the options, it does what that button does.
using System;
using System.Linq;
using CrashoutCrew_APClient;
using CrashoutCrew_APClient.Patches;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the stand-in of the mod's handler cannot keep in fields the real one lacks.</summary>
    sealed class CrashoutCrewState
    {
        /// <summary>The session's socket is open.</summary>
        public bool Connected;
        /// <summary>What the server says to a login: "ok", a reason to refuse, or null for nothing yet.</summary>
        public string Answer = "ok";
        /// <summary>The client library cannot read the address.</summary>
        public bool BadAddress;
        public string Slot;
    }

    // not "CrashoutCrew": that is the adapter's namespace next to this one
    static class CrashoutCrewGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.CrashoutCrew.Adapter);
        static readonly string[] Hooks =
        {
            "CrashoutCrew_APClient.Patches.Options_Patches:AddGameSettings postfix Added",
            "CrashoutCrew_APClient.Patches.Title_Patches:Start postfix After",
        };

        public static void Run()
        {
            Section("crashout-crew: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's settings and its title screen", Hooks, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining a friend: the same, every player's game connects", Hooks, run.Patched);

            Section("crashout-crew: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var session = $"CreateSession(ws://127.0.0.1:{proxy.Port}, Mag, secret)";
                var start = new[] { "AddGameSettings()", "Title.Start()" };
                var connect = new[] { session, "Connect()", "HandleConnected(seed, Mag)" };

                Mod();
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the title screen can finish starting", start, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", start.Concat(connect), World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod();
                Start(proxy.Port, 3, role: "join");
                Same("a player who joins a friend connects just the same", start.Concat(connect), World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", start, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod().connectionFinished = false;
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", start, World.Calls);

                Mod();
                Start(proxy.Port, 3);
                Title_Patches.Start(new Title());
                UnityPlayer.Play(3);
                Same("back on the title screen with the connection still up: nothing more",
                    start.Concat(connect).Append("Title.Start()"), World.Calls);

                World.Static<CrashoutCrewState>.Value.Connected = false;
                Title_Patches.Start(new Title());
                UnityPlayer.Play(3);
                Same("back there after the mod lost the connection: connected again, and the mod is told once",
                    start.Concat(connect).Append("Title.Start()").Append("Title.Start()").Concat(connect), World.Calls);

                Mod(answer: "wrong slot");
                Start(proxy.Port, 3);
                var refused = start.Concat(new[] { session, "Connect()", "HandleConnectionFailed(wrong slot)" }).ToArray();
                Same("a login the server refuses goes to the mod's own handler", refused, World.Calls);
                World.Static<CrashoutCrewState>.Value.Answer = "ok";
                Title_Patches.Start(new Title());
                UnityPlayer.Play(3);
                Same("and the next visit of the title screen tries again", refused.Append("Title.Start()").Concat(connect), World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Title_Patches.Start(new Title());
                UnityPlayer.Play(5);
                Same("it waits until the mod added its connect button", new[] { "Title.Start()" }, World.Calls);
                Options_Patches.AddGameSettings();
                UnityPlayer.Play(0.5f);
                Same("and connects then", new[] { "Title.Start()", "AddGameSettings()" }.Concat(connect), World.Calls);

                Mod();
                ArchipelagoHandler.Instance = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod's handler is up", start, World.Calls);
                Mod();
                UnityPlayer.Play(0.5f);
                Same("and connects then", start.Concat(connect), World.Calls);

                ArchipelagoHandler.Instance = null;
                run = Start(proxy.Port, 35);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                UnityEngine.Object.Destroy(Mod());
                Start(proxy.Port, 35);
                Same("a handler that was destroyed counts as not there", start, World.Calls);

                Mod(badAddress: true);
                run = Start(proxy.Port, 3);
                Same("an address the mod cannot use: its connecting state is undone, so its button still works", start.Concat(new[] { session, "Reset()" }), World.Calls);
                Check("and the player is told to connect by hand", run.Log.Contains("Warning: The mod could not open a session. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoHandler.Connect";
                Options_Patches.AddGameSettings();
                Title_Patches.Start(new Title());
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoHandler.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "AddGameSettings()", "Title.Start()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));

            // the game ended: its patches go, and what the mod left behind
            AdapterRun.Stop();
            Options_Patches.AddGameSettings();
            Title_Patches.Start(new Title());
            ArchipelagoHandler.Instance = null;
            World.Static<CrashoutCrewState>.Value = null;
        }

        /// <summary>The game is started through Kastrel, adds its settings and shows the title screen; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role: role));
            Options_Patches.AddGameSettings();
            Title_Patches.Start(new Title());
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod's handler as its plugin made it, and the server it will meet.</summary>
        static ArchipelagoHandler Mod(bool connected = false, string answer = "ok", bool badAddress = false)
        {
            World.Static<CrashoutCrewState>.Value = new CrashoutCrewState { Connected = connected, Answer = answer, BadAddress = badAddress };
            return ArchipelagoHandler.Instance = new ArchipelagoHandler();
        }
    }
}
