// The Dyson Sphere Program adapter (DSP_AP), started like in the game: once a game is loaded, it
// does what the connect button in the mod's box does. The mod draws that box all the time, in the
// main menu too.
using System;
using System.Linq;
using System.Reflection;
using DSP_AP;
using DSP_AP.Archipelago;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class DysonSphereProgram
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.DSP.Adapter);
        static readonly string[] Nothing = new string[0];

        public static void Run()
        {
            Section("dyson-sphere-program: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", Nothing, run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's box with the connect button", new[] { "DSP_AP.PluginUI:DrawStatusUI postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects", new[] { "DSP_AP.PluginUI:DrawStatusUI postfix After" }, run.Patched);

            Section("dyson-sphere-program: connecting once a game is loaded");
            using (var proxy = new Proxy())
            {
                var connect = $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, secret, False)";

                Mod();
                Game(demo: true);
                run = Start(proxy.Port, 5);
                Same("the main menu with its demo: nothing, the mod's button refuses there too", Nothing, World.Calls);
                Same("the fields keep what was typed", "typed by hand", ArchipelagoClient.ServerData.Uri);

                Game();
                Frames(1);
                Same("a game is loaded: nothing in the first moment", Nothing, World.Calls);
                Frames(1);
                Same("then it does what the connect button does, to the proxy over ws", new[] { connect }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Frames(30);
                Same("once for this game", new[] { connect }, World.Calls);

                ArchipelagoClient.Authenticated = true;
                Game(demo: true);
                Frames(2);
                Game();
                Frames(3);
                Same("back to the main menu and into a game, the mod kept its connection: nothing", new[] { connect }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                ArchipelagoClient.Authenticated = false;
                NoGame();
                Frames(2);
                Game();
                Frames(3);
                Same("the same after the mod lost its connection: connected again", new[] { connect, connect }, World.Calls);

                Mod(connecting: true);
                Game();
                run = Start(proxy.Port, 3);
                Same("still connecting: nothing", Nothing, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod();
                NoGame();
                run = Start(proxy.Port, 5);
                Same("between two scenes there is no game: nothing", Nothing, World.Calls);
                var game = Game(history: false);
                Frames(5);
                Same("a game without its data yet: it waits", Nothing, World.Calls);
                World.Static<GameHistoryData>.Value = new GameHistoryData();
                Frames(2.5f);
                Same("and connects when the data is there", new[] { connect }, World.Calls);

                Mod();
                game = Game();
                run = Start(proxy.Port, 1);
                game.isMenuDemo = true;
                Frames(30);
                Same("left again before it connected: nothing", Nothing, World.Calls);
                Same("and no word about it", new[] { "Info: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag." }, run.Log);

                Mod();
                Game();
                run = Start(proxy.Port, 0.6f);
                Game(demo: true);
                Frames(0.6f);
                Game();
                Frames(5);
                Same("left and loaded again before it connected: one connection, not two", new[] { connect }, World.Calls);

                Mod();
                game = Game();
                UnityEngine.Object.Destroy(game);
                Start(proxy.Port, 5);
                Same("a game that was destroyed counts as not there", Nothing, World.Calls);

                Mod();
                Game();
                run = Start(proxy.Port, 1);
                World.Static<GameHistoryData>.Value = null;
                UnityPlayer.Play(25);
                Same("the game's data gone and the mod's box not drawn any more: nothing", Nothing, World.Calls);
                Check("it does not wait forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                Game();
                run = Start(proxy.Port, 1);
                World.Broken = "GameMain.instance";
                UnityPlayer.Play(25);
                Check("nor when the game fails meanwhile, and says why",
                    run.Log.Contains("Warning: Gave up waiting for the game (InvalidOperationException: GameMain.instance is broken). Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                Game();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "GameMain.instance";
                Frames(3);
                World.Broken = null;
                Frames(5);
                Same("the game failing when it is asked for a loaded game: nothing, also later", Nothing, World.Calls);
                Same("and it is said once", 1, run.Log.Count(l => l == "Error: Could not connect: InvalidOperationException: GameMain.instance is broken. Connect in the game as usual."));

                Mod();
                Game();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.Connect";
                Frames(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                Plugin.ArchipelagoClient = null;
                Game();
                run = Start(proxy.Port, 3);
                Same("the mod did not get as far as making its client: nothing", Nothing, World.Calls);
                Check("and it says so", run.Log.Contains("Error: Could not connect: NullReferenceException: target is null. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            Game();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", Nothing, World.Calls);
            Same("the fields keep what was typed", "typed by hand", ArchipelagoClient.ServerData.Uri);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            NoGame();
        }

        /// <summary>The game is started through Kastrel; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Frames(seconds);
            return run;
        }

        /// <summary>Frames in which the mod draws its box, twice each as Unity asks for it (layout and repaint).</summary>
        static void Frames(float seconds)
        {
            var end = UnityPlayer.Clock + seconds;
            while (UnityPlayer.Clock < end)
            {
                PluginUI.DrawStatusUI();
                PluginUI.DrawStatusUI();
                UnityPlayer.Play(UnityPlayer.Frame);
            }
        }

        /// <summary>The mod after its Awake: a client that is not connected and the fields of its box.</summary>
        static void Mod(bool connecting = false)
        {
            Plugin.ArchipelagoClient = new ArchipelagoClient();
            typeof(ArchipelagoClient).GetField("attemptingConnection", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Plugin.ArchipelagoClient, connecting);
            ArchipelagoClient.Authenticated = false;
            ArchipelagoClient.ServerData = new ArchipelagoData { Uri = "typed by hand", SlotName = "Player1" };
        }

        /// <summary>A running game: a loaded one, or the demo behind the main menu.</summary>
        static GameMain Game(bool demo = false, bool history = true)
        {
            var game = new GameMain { isMenuDemo = demo };
            World.Static<GameMain>.Value = game;
            World.Static<GameHistoryData>.Value = history ? new GameHistoryData() : null;
            return game;
        }

        static void NoGame()
        {
            World.Static<GameMain>.Value = null;
            World.Static<GameHistoryData>.Value = null;
        }
    }
}
