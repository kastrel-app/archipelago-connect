// The Pikuniku adapter, started like in the game: when the player picks Adventure on the title
// screen and the mod shows its connection panel in place of the save slots, it does what that
// panel's Connect button does.
using System;
using System.Linq;
using System.Reflection;
using PikunikuAPMod;
using static Kastrel.Connect.Tests.Checks;
using Plugin = PikunikuAPMod.PikunikuAPMod;

namespace Kastrel.Connect.Tests
{
    /// <summary>The multiworld as the mod's handler sees it: whether its socket is connected, and whether a login fails.</summary>
    sealed class PikunikuServer
    {
        public bool Connected;
        public bool Refuses;
    }

    // not "Pikuniku": that is a namespace of the game
    static class PikunikuGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Pikuniku.Adapter);
        const string Patch = "PikunikuAPMod.GameHandler+UI_PauseMenu_SwitchToPanel_Patch:Prefix postfix After";
        const string Adventure = "SwitchToPanel(UI_MenuPanel_Aventure)";

        public static void Run()
        {
            Section("pikuniku: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's patch on the menu's panel switch", new[] { Patch }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a single player game: the role does not matter", new[] { Patch }, run.Patched);

            Section("pikuniku: connecting from the connection panel");
            using (var proxy = new Proxy())
            {
                var connect = new[] { Adventure, $"CreateSession(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)", "Connect()", Adventure };

                var panel = Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var shown = Switch(new UI_MenuPanel_Aventure());
                Check("Adventure while not connected: the mod shows its panel", ReferenceEquals(shown, panel));
                UnityPlayer.Play(0.5f);
                Same("nothing in the first moment, so the menu can switch to the panel", new[] { Adventure }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the Connect button does, to the proxy over ws, and the mod goes on to the save slots", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("without a warning", !run.Log.Any(l => l.StartsWith("Warning")), string.Join(" | ", run.Log));

                World.Calls.Clear();
                Switch(new UI_MenuPanel_Aventure());
                UnityPlayer.Play(3);
                Same("Adventure again while connected: straight to the save slots, nothing else", new[] { Adventure }, World.Calls);

                World.Static<PikunikuServer>.Value.Connected = false;
                World.Calls.Clear();
                Switch(new UI_MenuPanel_Aventure());
                UnityPlayer.Play(3);
                Same("backed out on the title screen, which the mod disconnects on purpose: connected again", connect, World.Calls);

                Mod();
                new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Switch(new UI_MenuPanel());
                Switch(null);
                UnityPlayer.Play(3);
                Same("another panel of the title menu: nothing", new[] { "SwitchToPanel(UI_MenuPanel)", "SwitchToPanel(null)" }, World.Calls);

                Mod();
                run = Start(proxy.Port, 0.5f);
                World.Static<PikunikuServer>.Value.Connected = true;
                UnityPlayer.Play(3);
                Same("the player pressed Connect in the meantime: nothing", new[] { Adventure }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                panel = Mod();
                run = Start(proxy.Port, 0.5f);
                UnityEngine.Object.Destroy(panel);
                UnityPlayer.Play(3);
                Same("the panel gone in the meantime (back to the title screen): nothing", new[] { Adventure }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The connection panel is gone. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(refuses: true);
                run = Start(proxy.Port, 3);
                Same("a login that fails: the button's calls", connect.Take(3).ToArray(), World.Calls);
                Check("and the player is told to connect by hand", run.Log.Contains("Warning: The mod did not connect. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                Instance(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { Adventure }, World.Calls);
                Instance(new ArchipelagoHandler());
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Mod();
                Instance(null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                var gone = new ArchipelagoHandler();
                Instance(gone);
                UnityEngine.Object.Destroy(gone);
                Start(proxy.Port, 25);
                Same("a handler that was destroyed counts as not there", new[] { Adventure }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoHandler.CreateSession";
                Switch(new UI_MenuPanel_Aventure());
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoHandler.CreateSession is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { Adventure }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));

            Instance(null);
            Panel(null);
            World.Static<PikunikuServer>.Value = null;
        }

        /// <summary>The game is started through Kastrel and the player picks Adventure; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Switch(new UI_MenuPanel_Aventure());
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The title menu switches to <paramref name="panel"/>, through the mod's prefix; the panel it really shows.</summary>
        public static UI_MenuPanel Switch(UI_MenuPanel panel)
        {
            var patch = typeof(GameHandler).GetNestedType("UI_PauseMenu_SwitchToPanel_Patch", BindingFlags.NonPublic);
            var args = new object[] { new UI_PauseMenu(), panel, 1 };
            try { patch.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
            return (UI_MenuPanel)args[1];
        }

        /// <summary>The mod on the title screen, not connected: its handler as its Awake made it and its panel as the menu made it.</summary>
        static APConnectionPanel Mod(bool refuses = false)
        {
            World.Static<PikunikuServer>.Value = new PikunikuServer { Refuses = refuses };
            Instance(new ArchipelagoHandler());
            var panel = new APConnectionPanel();
            Panel(panel);
            return panel;
        }

        static void Instance(ArchipelagoHandler handler)
        {
            typeof(Plugin).GetProperty(nameof(Plugin.ArchipelagoHandler)).SetValue(null, handler);
        }

        static void Panel(APConnectionPanel panel)
        {
            typeof(APConnectionPanel).GetProperty(nameof(APConnectionPanel.Instance)).SetValue(null, panel);
        }
    }
}
