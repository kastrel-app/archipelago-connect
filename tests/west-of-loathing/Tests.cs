// The West of Loathing adapter (WOLAP), started like in the game: when the mod has built its
// settings box on the title screen, or shows it again there while not connected, it does what the
// box's Connect button does.
using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using WOLAP;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the mod's client knows and its stand-in has no member for: the connection.</summary>
    sealed class WolapState
    {
        public bool Connected;
    }

    // not "WestOfLoathing": that is the game's own main class
    static class WestOfLoathingGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.WestOfLoathing.Adapter);

        public static void Run()
        {
            Section("west-of-loathing: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[] { "WOLAP.UIManager:CreateAPConnectionBox postfix Built", "WOLAP.UIManager:EnableEditingAPSettings postfix Shown" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("single-player: the role does not matter", patched, run.Patched);

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("the settings box being built and shown again", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("west-of-loathing: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var connect = new[] { $"CreateSession(ws://127.0.0.1:{proxy.Port}, {proxy.Port})", "ConnectRoutine(Mag, secret)" };
                var built = new[] { "CreateAPConnectionBox()" };

                run = Built(proxy.Port, 0.25f);
                Same("nothing in the first moment, so the box can finish", built, World.Calls);
                UnityPlayer.Play(0.5f);
                Same("then it does what the Connect button does, to the proxy over ws", built.Concat(connect), World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("the mod's routine connected", State.Connected && !UIManager.ConnectionInProgress);

                run = Built(proxy.Port, 3, connected: true);
                Same("already connected: nothing", built, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var ui = Mod();
                UIManager.ConnectionInProgress = true;
                World.Unity(ui, "CreateAPConnectionBox");
                UnityPlayer.Play(3);
                Same("still connecting: nothing either", built, World.Calls);
                UIManager.ConnectionInProgress = false;

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Mod();
                World.Unity(ui, "CreateAPConnectionBox");
                Shown();
                UnityPlayer.Play(3);
                Same("built and shown at once: connected once", built.Concat(new[] { "EnableEditingAPSettings()" }).Concat(connect), World.Calls);

                State.Connected = false;
                World.Calls.Clear();
                Shown();
                UnityPlayer.Play(3);
                Same("dropped on purpose (a save without Archipelago), back on the title screen: connected again",
                    new[] { "EnableEditingAPSettings()" }.Concat(connect), World.Calls);

                State.Connected = false;
                World.Calls.Clear();
                UIManager.ConnectionInProgress = true;
                Shown();
                UIManager.ConnectionInProgress = false;
                UnityPlayer.Play(3);
                Same("the player's own Disconnect button: stays disconnected", new[] { "EnableEditingAPSettings()" }, World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Mod();
                WolapPlugin.UIManager = null;
                World.Unity(ui, "CreateAPConnectionBox");
                UnityPlayer.Play(3);
                Same("it waits until the mod is up", built, World.Calls);
                WolapPlugin.UIManager = ui;
                UnityPlayer.Play(0.5f);
                Same("and connects then", built.Concat(connect), World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Mod();
                WolapPlugin.Archipelago = null;
                World.Unity(ui, "CreateAPConnectionBox");
                UnityPlayer.Play(25);
                Same("without the mod's client nothing", built, World.Calls);
                Check("and not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Mod();
                UnityEngine.Object.Destroy(ui);
                World.Unity(ui, "CreateAPConnectionBox");
                UnityPlayer.Play(25);
                Same("a mod object that was destroyed counts as not there", built, World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Mod();
                World.Broken = "ArchipelagoClient.CreateSession";
                World.Unity(ui, "CreateAPConnectionBox");
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.CreateSession is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = Built(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "CreateAPConnectionBox()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));

            WolapPlugin.Archipelago = null;
            WolapPlugin.UIManager = null;
            UIManager.ConnectionInProgress = false;
        }

        static WolapState State { get { return World.Static<WolapState>.Value; } }

        /// <summary>The game is started through Kastrel and the mod builds its box on the title screen; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Built(int port, float seconds, bool connected = false)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            var ui = Mod(connected);
            World.Unity(ui, "CreateAPConnectionBox");
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod as its Awake left it: the UI manager on an object of its own, and the client.</summary>
        static UIManager Mod(bool connected = false)
        {
            World.Static<WolapState>.Value = new WolapState { Connected = connected };
            UIManager.ConnectionInProgress = false;
            var ui = new GameObject("WOLAP UI Manager").AddComponent<UIManager>();
            WolapPlugin.UIManager = ui;
            WolapPlugin.Archipelago = new ArchipelagoClient();
            return ui;
        }

        /// <summary>The mod's Update shows the box again on the title screen, or its Disconnect routine opens it.</summary>
        static void Shown()
        {
            var m = typeof(UIManager).GetMethod("EnableEditingAPSettings", BindingFlags.Static | BindingFlags.NonPublic);
            m.Invoke(null, null);
        }
    }
}
