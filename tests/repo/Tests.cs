// The R.E.P.O. adapter, started like in the game: when the main menu is up, it does what the
// mod's connect button does.
using System;
using System.Linq;
using RepoAP;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Repo
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.REPO.Adapter);

        public static void Run()
        {
            Section("repo: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's game: nothing either, the host connects", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Joining another player's game")));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("the host's game: the main menu", new[] { "MainMenuOpen:Start postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("repo: connecting from the main menu");
            using (var proxy = new Proxy())
            {
                Menu(connected: false);
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the menu can finish building", new[] { "MainMenuOpen.Start()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does", new[] { "MainMenuOpen.Start()", $"TryConnect(127.0.0.1, {proxy.Port}, secret, Mag)", "BuildConnectingPopUp()" }, World.Calls);
                Same("the menu shows the address", "127.0.0.1", Plugin.apAddress);
                Same("the port, as the menu's text", proxy.Port.ToString(), Plugin.apPort);
                Same("the slot", "Mag", Plugin.apSlot);
                Same("the password", "secret", Plugin.apPassword);
                Check("and says so", run.Log.Any(l => l.Contains("Connecting to 127.0.0.1:" + proxy.Port + " as Mag")));

                Menu(connected: true);
                Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "MainMenuOpen.Start()" }, World.Calls);
                Same("the menu keeps its fields", "typed by hand", Plugin.apAddress);

                Menu(connected: false);
                Plugin.connection = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod made its connection", new[] { "MainMenuOpen.Start()" }, World.Calls);
                Plugin.connection = new ArchipelagoConnection();
                UnityPlayer.Play(0.5f);
                Same("and connects then", 3, World.Calls.Count);

                Plugin.connection = null;
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Menu(connected: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoConnection.TryConnect";
                World.Unity(new MainMenuOpen(), "Start");
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoConnection.TryConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Menu(connected: false);
            var gone = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "MainMenuOpen.Start()" }, World.Calls);
            Same("the menu keeps what was typed", "typed by hand", Plugin.apAddress);
            Check("and the player is told to connect by hand", gone.Log.Any(l => l.StartsWith("Warning") && l.Contains("Connect in the game as usual")));
        }

        /// <summary>The host's game is started through Kastrel and the main menu opens; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            World.Unity(new MainMenuOpen(), "Start");
            UnityPlayer.Play(seconds);
            return run;
        }

        static void Menu(bool connected)
        {
            Plugin.connection = new ArchipelagoConnection { connected = connected };
            Plugin.apAddress = "typed by hand";
            Plugin.apPort = "38281";
            Plugin.apPassword = "";
            Plugin.apSlot = "";
        }
    }
}
