// The GTFO adapter (ArchipelagoCore), started like in the game: once the rundown menu is set up it
// does what the mod's "Connect to ARCHIPELAGO" button does, on a frame of the mod's StateTracker.
using System;
using System.Linq;
using ReTFO.ArchipelagoCore.Features;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Gtfo
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.GTFO.Adapter);

        public static void Run()
        {
            Section("gtfo: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining a lobby: nothing is patched, the host connects", new string[0], run.Patched);
            Check("and it says so", run.Log.Contains("Info: Joining another player's game. The host connects to the multiworld."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("the host: the Update of the mod's StateTracker", new[] { "ReTFO.ArchipelagoCore.Features.StateTracker:Update postfix Frame.Tick" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("gtfo: connecting at the rundown menu");
            StateTracker tracker;
            using (var proxy = new Proxy())
            {
                var uri = "ws://127.0.0.1:" + proxy.Port;
                var connect = $"Connect({uri}, Mag, secret)";

                (run, tracker) = Start(proxy.Port);
                Frames.Play(5, Update(tracker));
                Same("nothing before the rundown menu is set up", new string[0], World.Calls);
                tracker.SetupReplication();
                Frames.Play(0.5, Update(tracker));
                Same("then it does what the connect button does, ws:// spelled out", new[] { connect }, World.Calls);
                var config = StateTracker.Config;
                Check("with the settings the button reads, port apart",
                    config.ServerAddress == uri && config.Port == proxy.Port && config.Username == "Mag" && config.HasPassword && config.Password == "secret",
                    config.ServerAddress + " " + config.Port + " " + config.Username + " " + config.HasPassword + " " + config.Password);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Frames.Play(30, Update(tracker));
                Same("once: the mod keeps the connection and reconnects by itself", new[] { connect }, World.Calls);
                tracker.CurrentState = new StateTracker.eState();
                Frames.Play(30, Update(tracker));
                Same("and after EXIT ARCHIPELAGO it stays as the player left it", new[] { connect }, World.Calls);

                (run, tracker) = Start(proxy.Port, json: AdapterRun.Connection(proxy.Port).Replace("\"password\":\"secret\",", ""));
                tracker.SetupReplication();
                Frames.Play(0, Update(tracker));
                Same("without a password: Use Password off", new[] { $"Connect({uri}, Mag, null)" }, World.Calls);
                Check("and the saved password left alone", StateTracker.Config.Password == "Password" && !StateTracker.Config.HasPassword, StateTracker.Config.Password);

                (run, tracker) = Start(proxy.Port);
                tracker.CurrentState = new StateTracker.eState { IsConnectingToAP = true };
                tracker.SetupReplication();
                Frames.Play(3, Update(tracker));
                Same("the mod connecting already: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                (run, tracker) = Start(proxy.Port);
                tracker.CurrentState = new StateTracker.eState { HasAPAuthority = true, HasAPSession = true };
                tracker.SetupReplication();
                Frames.Play(3, Update(tracker));
                Check("connected already: nothing", World.Calls.Count == 0 && run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                (run, tracker) = Start(proxy.Port);
                StateTracker.Config.UseDebugMode = true;
                tracker.SetupReplication();
                Frames.Play(3, Update(tracker));
                Same("the mod in its debug mode: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is set to its debug mode, which does not connect. Nothing to do.")
                    && StateTracker.Config.ServerAddress == "localhost", string.Join(" | ", run.Log));

                (run, tracker) = Start(proxy.Port, enabled: false);
                Frames.Play(60, Update(tracker));
                Same("it waits until TheArchive enabled the mod's feature", new string[0], World.Calls);
                World.Static<StateTracker>.Value = tracker;
                StateTracker.Config = new StateTracker.Settings();
                Frames.Play(60, Update(tracker));
                Same("and its menu is set up", new string[0], World.Calls);
                tracker.SetupReplication();
                Frames.Play(0.5, Update(tracker));
                Same("and connects then", new[] { connect }, World.Calls);

                (run, tracker) = Start(proxy.Port);
                Frames.Play(610, Update(tracker));
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual.") && World.Calls.Count == 0, string.Join(" | ", run.Log));

                (run, tracker) = Start(proxy.Port);
                tracker.SetupReplication();
                World.Broken = "StateTracker.Connect";
                Frames.Play(1, Update(tracker));
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: StateTracker.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            (run, tracker) = Start(World.ClosedPort());
            tracker.SetupReplication();
            Frames.Play(3, Update(tracker));
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the settings are left alone", StateTracker.Config.ServerAddress == "localhost" && StateTracker.Config.Username == "admin", StateTracker.Config.ServerAddress);
            Check("the player is told to connect by hand", run.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", run.Log));
            AdapterRun.Stop();
        }

        /// <summary>
        /// A game started through Kastrel as host: BepInEx loads the mod first (the adapter depends on
        /// it), TheArchive enables its StateTracker with its settings (unless <paramref name="enabled"/>
        /// is false), then the adapter. The rundown menu is not set up yet.
        /// </summary>
        static (AdapterRun, StateTracker) Start(int port, bool enabled = true, string json = null)
        {
            var tracker = new StateTracker();
            var run = new AdapterRun(Adapter, json ?? AdapterRun.Connection(port), () =>
            {
                World.Static<StateTracker>.Value = enabled ? tracker : null;
                StateTracker.Config = enabled ? new StateTracker.Settings() : null;
            });
            return (run, tracker);
        }

        /// <summary>A frame: TheArchive calls the feature's Update.</summary>
        static Action Update(StateTracker tracker)
        {
            return () => tracker.Update();
        }
    }
}
