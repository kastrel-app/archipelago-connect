// The CloverPit adapter, started like in the game: whenever the mod's connect panel comes up, it
// does what the panel's Connect button does.
using System;
using System.Collections.Generic;
using System.Linq;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "CloverPit": that would hide the mod's namespace CloverPit.Archipelago in here
    static class CloverPitGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.CloverPit.Adapter);

        public static void Run()
        {
            Section("clover-pit: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: where the mod draws its connect panel", new[] { "APConnectUI:OnGUI postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects", new[] { "APConnectUI:OnGUI postfix After" }, run.Patched);

            Section("clover-pit: connecting when the mod's panel comes up");
            using (var proxy = new Proxy())
            {
                var connect = $"StartConnect(ws://127.0.0.1:{proxy.Port}, Mag, secret)";

                run = Start(proxy.Port);
                var panel = Panel(open: false);
                Gui(panel, 3);
                Same("before the main menu the panel is closed: nothing", new string[0], Done);
                Same("and the fields keep what the mod loaded", "archipelago.gg:38281", panel.host);

                APState.IsAPUIOpen = true;
                Gui(panel, 1);
                Same("the mod opens the panel with the main menu: what the Connect button does, to the proxy over ws", new[] { connect }, Done);
                Same("after the mod drew the panel", new[] { "OnGUI()", "OnGUI()", "OnGUI()", "OnGUI()", connect }, World.Calls);
                Same("the panel shows the address", "ws://127.0.0.1:" + proxy.Port, panel.host);
                Same("the slot", "Mag", panel.slotName);
                Same("the password", "secret", panel.password);
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Gui(panel, 5);
                Same("once, however often the panel is drawn, also if the login was refused", new[] { connect }, Done);

                APState.IsConnected = true;
                APState.IsAPUIOpen = false;
                Gui(panel, 2);
                APState.IsAPUIOpen = true;
                Gui(panel, 2);
                Same("the player opens the panel during a run, still connected: nothing", new[] { connect }, Done);

                APState.IsConnected = false;
                Gui(panel, 2);
                Same("Disconnect pressed in the open panel: left alone", new[] { connect }, Done);

                APState.IsAPUIOpen = false;
                Gui(panel, 1);
                APState.IsAPUIOpen = true;
                Gui(panel, 2);
                Same("the connection is lost and the mod puts the panel up again: connected again", new[] { connect, connect }, Done);

                Start(proxy.Port);
                panel = Panel(open: true, connected: true);
                Gui(panel, 3);
                Same("already connected: nothing", new string[0], Done);
                Same("the fields keep what was typed", "archipelago.gg:38281", panel.host);

                Start(proxy.Port);
                panel = Panel(open: true);
                panel.isConnecting = true;
                Gui(panel, 3);
                Same("still connecting after a click of the player: nothing either", new string[0], Done);

                run = Start(proxy.Port);
                panel = Panel(open: true);
                World.Broken = "APConnectUI.StartConnect";
                Check("an error in the mod does not reach the mod's panel", Thrown(() => Gui(panel, 3)) == null);
                Same("it is reported once, with its own message",
                    new[] { "Error: Could not connect: InvalidOperationException: APConnectUI.StartConnect is broken. Connect in the game as usual." },
                    run.Log.Where(l => l.StartsWith("Error")));
                World.Broken = null;
                APState.IsAPUIOpen = false;
                Gui(panel, 1);
                APState.IsAPUIOpen = true;
                Gui(panel, 2);
                Same("and the adapter stays out of it from then on", new string[0], Done);
            }

            var closed = World.ClosedPort();
            var stopped = Start(closed);
            var typed = Panel(open: true);
            Gui(typed, 3);
            Same("Kastrel not running: nothing", new string[0], Done);
            Same("the fields keep what the mod loaded", "archipelago.gg:38281", typed.host);
            Same("and the player is told once to connect by hand", new[] { "Warning: Kastrel is not running. Connect in the game as usual." }, stopped.Log.Where(l => l.StartsWith("Warning")));
            using (var late = new Proxy())
            {
                APState.IsAPUIOpen = false;
                Gui(typed, 1);
                APState.IsAPUIOpen = true;
                Gui(typed, 2);
                Same("having connected by hand, the player is not moved to Kastrel later", new string[0], Done);
            }
            APState.IsAPUIOpen = false;
            Waiting();
        }

        /// <summary>
        /// The kit's Later. This adapter carries a copy like every adapter, but never waits: it acts
        /// when the mod draws its panel. So its copy is tested here by name, the way Shared.cs tests
        /// each adapter's copy of Ref.
        /// </summary>
        static void Waiting()
        {
            Section("clover-pit: the kit's Later, carried but not used by this adapter");
            var later = Adapter.Assembly.GetType("Kastrel.Connect.Kit.Later", true).GetMethod("Run");
            var said = new List<string>();
            var log = new BepInEx.Logging.ManualLogSource("Later");
            log.LogEvent += (_, e) => said.Add(e.Level + ": " + e.Data);
            void Later(float delay, float timeout, Func<bool> ready, Action action)
            {
                later.Invoke(null, new object[] { log, delay, timeout, ready, action });
            }

            new AdapterRun(Adapter, null);
            var up = false;
            var ran = 0;
            Later(1f, 5f, () => up, () => ran++);
            UnityPlayer.Play(2);
            Same("nothing while the condition does not hold", 0, ran);
            Same("it waits on an object of its own that survives scene changes", new[] { "KastrelConnect (HideAndDontSave)" }, UnityPlayer.KeptObjects);
            up = true;
            UnityPlayer.Play(0.5f);
            Same("then the action runs, once", 1, ran);
            UnityPlayer.Play(2);
            Check("and the wait is over", ran == 1 && UnityPlayer.Coroutines == 0);

            up = false;
            Later(0f, 2f, () => up, () => ran++);
            UnityPlayer.Play(3);
            Check("not forever", ran == 1 && said.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", said));

            said.Clear();
            Later(0f, 2f, () => { throw new InvalidOperationException("not there yet"); }, () => ran++);
            UnityPlayer.Play(3);
            Check("a condition that keeps failing is named when it gives up",
                ran == 1 && said.Contains("Warning: Gave up waiting for the game (InvalidOperationException: not there yet). Connect in the game as usual."), string.Join(" | ", said));

            said.Clear();
            Later(0f, 2f, () => true, () => { throw new InvalidOperationException("the mod failed"); });
            Check("an action that fails is reported with its own message",
                said.Contains("Error: Could not connect: InvalidOperationException: the mod failed. Connect in the game as usual."), string.Join(" | ", said));
        }

        /// <summary>What the adapter made the mod do: everything but the game drawing the panel.</summary>
        static IEnumerable<string> Done { get { return World.Calls.Where(c => c != "OnGUI()").ToList(); } }

        /// <summary>The game is started through Kastrel.</summary>
        static AdapterRun Start(int port)
        {
            return new AdapterRun(Adapter, AdapterRun.Connection(port));
        }

        /// <summary>The mod's panel as its plugin made it, with the address the mod starts with.</summary>
        static APConnectUI Panel(bool open, bool connected = false)
        {
            APState.IsAPUIOpen = open;
            APState.IsConnected = connected;
            return new UnityEngine.GameObject("APConnectUI").AddComponent<APConnectUI>();
        }

        /// <summary>Unity draws the panel: OnGUI runs several times a frame.</summary>
        static void Gui(APConnectUI panel, int times)
        {
            for (int i = 0; i < times; i++) World.Unity(panel, "OnGUI");
        }
    }
}
