// The Skul: The Hero Slayer adapter (SkulAPMod), started like in the game: when the player starts
// from the title screen and the mod opens its connection window, it does what the window's connect
// button does.
using System;
using System.Linq;
using SkulAPMod;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the stand-in client knows: connected, and whether a login would succeed.</summary>
    sealed class SkulState
    {
        public bool Connected;
        public bool Accepts = true;
    }

    // not "Skul": that would hide the adapter's namespace Kastrel.Connect.Skul in here
    static class SkulGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Skul.Adapter);

        public static void Run()
        {
            Section("skul-the-hero-slayer: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[] { "SkulAPMod.SkulAPMod:CreateUI postfix After" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's connection window", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game has one player", patched, run.Patched);

            Section("skul-the-hero-slayer: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var connect = $"Connect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)";

                Client();
                run = Start(proxy.Port, 0.25f);
                Same("nothing in the first moment, so the mod can hold the start back first", new[] { "CreateUI()" }, World.Calls);
                UnityPlayer.Play(0.5f);
                Same("then it does what the connect button does, to the proxy over ws", new[] { "CreateUI()", connect }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("without a warning", !run.Log.Any(l => l.StartsWith("Warning")), string.Join(" | ", run.Log));

                World.Static<SkulState>.Value.Connected = false;
                global::SkulAPMod.SkulAPMod.CreateUI();
                UnityPlayer.Play(1);
                Same("the connection dropped, the mod went back to the title screen and the player starts again: connected again",
                    new[] { "CreateUI()", connect, "CreateUI()", connect }, World.Calls);

                Client(connected: true);
                run = Start(proxy.Port, 2);
                Same("already connected: nothing", new[] { "CreateUI()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Client();
                run = Start(proxy.Port, 2, role: "join");
                Same("a join role connects all the same", new[] { "CreateUI()", connect }, World.Calls);

                Client(accepts: false);
                run = Start(proxy.Port, 2);
                Same("a login the server refuses", new[] { "CreateUI()", connect }, World.Calls);
                Check("is reported, as the mod only shows it in its window",
                    run.Log.Contains("Warning: The mod did not connect. Connect in the game as usual."), string.Join(" | ", run.Log));

                Instance(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { "CreateUI()" }, World.Calls);
                Client();
                UnityPlayer.Play(0.5f);
                Same("and connects then", new[] { "CreateUI()", connect }, World.Calls);

                Instance(null);
                run = Start(proxy.Port, 15);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Client();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.Connect";
                global::SkulAPMod.SkulAPMod.CreateUI();
                UnityPlayer.Play(2);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Client();
            var stopped = Start(World.ClosedPort(), 2);
            Same("Kastrel not running: nothing", new[] { "CreateUI()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
        }

        /// <summary>The game is started through Kastrel and the player starts from the title screen; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role: role));
            global::SkulAPMod.SkulAPMod.CreateUI();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod's client as its Awake made it.</summary>
        static void Client(bool connected = false, bool accepts = true)
        {
            World.Static<SkulState>.Value = new SkulState { Connected = connected, Accepts = accepts };
            Instance(new ArchipelagoClient());
        }

        static void Instance(ArchipelagoClient client)
        {
            typeof(global::SkulAPMod.SkulAPMod).GetProperty(nameof(global::SkulAPMod.SkulAPMod.APClient)).SetValue(null, client);
        }
    }
}
