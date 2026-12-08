// The Unfair Flips adapter, started like in the game: when the coin is up, it does what the
// connect button of the mod's F1 window does.
using System;
using System.Linq;
using System.Reflection;
using UnfairFlipsAPMod;
using static Kastrel.Connect.Tests.Checks;
using Plugin = UnfairFlipsAPMod.UnfairFlipsAPMod;

namespace Kastrel.Connect.Tests
{
    /// <summary>Whether the client library's socket is connected, which the real handler asks.</summary>
    sealed class UnfairFlipsSocket
    {
        public bool Connected;
    }

    static class UnfairFlips
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.UnfairFlips.Adapter);

        public static void Run()
        {
            Section("unfair-flips: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's patch on the coin", new[] { "UnfairFlipsAPMod.GameHandler+CoinFlip_Patch:Start_Postfix postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a single player game: the role does not matter", new[] { "UnfairFlipsAPMod.GameHandler+CoinFlip_Patch:Start_Postfix postfix After" }, run.Patched);

            Section("unfair-flips: connecting when the coin is up");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "CoinFlip.Start()", $"CreateSession(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)", "Connect()" };

                Mod();
                run = Start(proxy.Port, 0.5f);
                Same("nothing in the first moment, so the scene can finish loading", new[] { "CoinFlip.Start()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                World.Calls.Clear();
                CoinStarts();
                UnityPlayer.Play(3);
                Same("the coin again while the mod connects: nothing", new[] { "CoinFlip.Start()" }, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "CoinFlip.Start()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(connecting: true);
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { "CoinFlip.Start()" }, World.Calls);

                Instance(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { "CoinFlip.Start()" }, World.Calls);
                Mod();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Instance(null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                var gone = Mod();
                UnityEngine.Object.Destroy(gone);
                Start(proxy.Port, 25);
                Same("a handler that was destroyed counts as not there", new[] { "CoinFlip.Start()" }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoHandler.CreateSession";
                CoinStarts();
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoHandler.CreateSession is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "CoinFlip.Start()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
            World.Static<UnfairFlipsSocket>.Value = null;
        }

        /// <summary>The game is started through Kastrel and the coin comes up; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            CoinStarts();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The game's coin starts, and with it the mod's patch on it.</summary>
        static void CoinStarts()
        {
            var patch = typeof(GameHandler).GetNestedType("CoinFlip_Patch", BindingFlags.NonPublic);
            try { patch.GetMethod("Start_Postfix", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
        }

        /// <summary>The mod's handler as its Awake made it.</summary>
        static ArchipelagoHandler Mod(bool connected = false, bool connecting = false)
        {
            var handler = new ArchipelagoHandler();
            typeof(ArchipelagoHandler).GetProperty(nameof(ArchipelagoHandler.IsConnecting)).SetValue(handler, connecting);
            World.Static<UnfairFlipsSocket>.Value = new UnfairFlipsSocket { Connected = connected };
            Instance(handler);
            return handler;
        }

        static void Instance(ArchipelagoHandler handler)
        {
            typeof(Plugin).GetProperty(nameof(Plugin.ArchipelagoHandler)).SetValue(null, handler);
        }
    }
}
