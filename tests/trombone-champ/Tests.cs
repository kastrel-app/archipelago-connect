// The Trombone Champ adapter, started like in the game: when the level select first lists its
// songs, it does what the connect button in the mod's F1 window does.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using APTromboneChampMod;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class TromboneChampGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.TromboneChamp.Adapter);
        const string Songs = "LevelSelectController.populateSongNames()";

        public static void Run()
        {
            Section("trombone-champ: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the level select", new[] { "LevelSelectController:populateSongNames postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("trombone-champ: connecting from the level select");
            using (var proxy = new Proxy())
            {
                var connect = new[] { Songs, $"ConnectToAP(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)" };

                Mod(connected: false);
                run = Start(proxy.Port, 0.5f);
                Same("nothing in the first moment, so the list can finish", new[] { Songs }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("the login worked: no warning", !run.Log.Any(l => l.StartsWith("Warning")), string.Join(" | ", run.Log));

                Songs3();
                UnityPlayer.Play(3);
                Same("the list filled again: no second connect", connect.Concat(new[] { Songs, Songs, Songs }).ToArray(), World.Calls);

                APHandler.APSlot = -1;
                Songs3();
                UnityPlayer.Play(3);
                Same("the player pressed Disconnect: it stays so", 8, World.Calls.Count);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { Songs }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(connected: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                World.Static<bool>.Value = true;
                new LevelSelectController().populateSongNames(false);
                UnityPlayer.Play(3);
                Same("a single player game: the role does not matter", connect, World.Calls);

                Mod(connected: false);
                World.Static<bool>.Value = false;
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                new LevelSelectController().populateSongNames(false);
                UnityPlayer.Play(3);
                Same("the login fails: tried once", connect, World.Calls);
                Check("and the player is told to connect by hand", run.Log.Contains("Warning: The mod could not log in. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(connected: false);
                ArchipelagoPlugin.Instance = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { Songs }, World.Calls);
                Mod(connected: false);
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                ArchipelagoPlugin.Instance = null;
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                var gone = Mod(connected: false);
                UnityEngine.Object.Destroy(gone);
                Start(proxy.Port, 25);
                Same("a mod object that was destroyed counts as not there", new[] { Songs }, World.Calls);

                Mod(connected: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "APHandler.ConnectToAP";
                new LevelSelectController().populateSongNames(false);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: APHandler.ConnectToAP is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(connected: false);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { Songs }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            ArchipelagoPlugin.Instance = null;
            APHandler.APSlot = -1;
        }

        /// <summary>The game is started through Kastrel and the level select lists its songs; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            World.Static<bool>.Value = true;
            new LevelSelectController().populateSongNames(false);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>Scrolling through the list: it is filled again each time.</summary>
        static void Songs3()
        {
            var menu = new LevelSelectController();
            for (int i = 0; i < 3; i++) menu.populateSongNames(false);
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static ArchipelagoPlugin Mod(bool connected)
        {
            var mod = (ArchipelagoPlugin)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoPlugin));
            ArchipelagoPlugin.Instance = mod;
            APHandler.APSlot = connected ? 1 : -1;
            return mod;
        }
    }
}
