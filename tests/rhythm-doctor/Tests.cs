// The Rhythm Doctor adapter (RhythmDoctor.Archipelago), started like in the game: when the player
// opens the mod's login screen from the main menu, it does what the screen's Reconnect button does.
using System;
using System.Linq;
using RhythmDoctor.Archipelago;
using RhythmDoctor.Archipelago.Client;
using RhythmDoctor.Archipelago.Patches.Menu;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "RhythmDoctor": that would hide the mod's namespace RhythmDoctor.Archipelago in here
    static class RhythmDoctorGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.RhythmDoctorAP.Adapter);
        const string Hook = "RhythmDoctor.Archipelago.Patches.Menu.ArchipelagoLoginPatch:ConstructArchipelagoMenuPatch postfix After";

        public static void Run()
        {
            Section("rhythm-doctor: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's login screen", new[] { Hook }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects for itself", new[] { Hook }, run.Patched);

            Section("rhythm-doctor: connecting from the login screen");
            using (var proxy = new Proxy())
            {
                var uri = "ws://127.0.0.1:" + proxy.Port;
                var connect = new[] { "ConstructArchipelagoMenuPatch()", $"PriorLoginInformation(Main, {uri}, Mag, secret)", $"Reconnect({uri}\nMag\nsecret, True)" };

                Mod(connected: false);
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the screen can finish building", new[] { "ConstructArchipelagoMenuPatch()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the Reconnect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod(connected: false);
                run = Start(proxy.Port, 3, role: "join");
                Same("the same when Kastrel calls this game a joiner", connect, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("connected or still connecting: nothing", new[] { "ConstructArchipelagoMenuPatch()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the mod keeps its last login", "typed by hand", Configuration.PriorLoginInformation.Value.Uri);

                Mod(connected: false);
                run = Start(proxy.Port, 3);
                Plugin.StoryClient = null;
                ArchipelagoLoginPatch.ConstructArchipelagoMenuPatch(Screen());
                UnityPlayer.Play(3);
                Same("back on the login screen after the main menu dropped the connection: connected again",
                    connect.Concat(connect).ToArray(), World.Calls);

                Mod(connected: false);
                var screen = Screen();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ArchipelagoLoginPatch.ConstructArchipelagoMenuPatch(screen);
                UnityEngine.Object.Destroy(screen);
                UnityPlayer.Play(25);
                Same("the player left the screen at once: nothing", new[] { "ConstructArchipelagoMenuPatch()" }, World.Calls);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(connected: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoLoginPatch.OverrideLibraryButtonPatch";
                ArchipelagoLoginPatch.ConstructArchipelagoMenuPatch(Screen());
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoLoginPatch.OverrideLibraryButtonPatch is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(connected: false);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "ConstructArchipelagoMenuPatch()" }, World.Calls);
            Same("and the mod keeps its last login", "typed by hand", Configuration.PriorLoginInformation.Value.Uri);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));

            Plugin.StoryClient = null;
            World.Static<LoginInformation?>.Value = null;
        }

        /// <summary>The game is started through Kastrel and the player opens the login screen; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role));
            ArchipelagoLoginPatch.ConstructArchipelagoMenuPatch(Screen());
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The game's custom level screen, which the mod has turned into its login screen.</summary>
        static scnCLS Screen()
        {
            return World.Static<scnCLS>.Value = new scnCLS();
        }

        /// <summary>The mod with a login typed by hand earlier, and a client while it connects or is connected.</summary>
        static void Mod(bool connected)
        {
            Plugin.StoryClient = connected ? new StoryClient() : null;
            World.Static<LoginInformation?>.Value = new LoginInformation(Mode.Main, "typed by hand", "Someone", null);
        }
    }
}
