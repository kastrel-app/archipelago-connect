// The Nine Sols adapter, started like in the game: when a save slot is picked in the start menu,
// it either does what the connect button of the mod's window does (a new save) or points the save
// at Kastrel before the mod connects with it (a save that exists).
using System;
using System.Linq;
using ArchipelagoRandomizer;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class NineSols
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.NineSols.Adapter);
        const string Asked = "GetConnectionInfoFromUser()";

        public static void Run()
        {
            Section("nine-sols: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patches = new[]
            {
                "ArchipelagoRandomizer.ConnectionAndPopups:GetConnectionInfoFromUser postfix After",
                "ArchipelagoRandomizer.ConnectionAndPopups:ResumePreviousConnection prefix Before",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the two ways the mod connects", patches, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game is single player", patches, run.Patched);

            Section("nine-sols: a new save, the mod's window with the connect button");
            using (var proxy = new Proxy())
            {
                var click = $"ConnectButtonClicked(127.0.0.1:{proxy.Port}, Mag, secret)";

                run = NewSave(proxy.Port, 0.1f);
                Same("nothing in the first moment, the mod is still busy with the save", new[] { Asked }, World.Calls);
                Same("the window still shows what it had", "archipelago.gg:12345", ConnectionAndPopups.InputPopup_Server);
                UnityPlayer.Play(0.5f);
                Same("then it does what the connect button does, with host:port as the mod reads it", new[] { Asked, click }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                ConnectionAndPopups.GetConnectionInfoFromUser(null);
                UnityPlayer.Play(1);
                Same("back in the start menu, which disconnects on purpose, and a new save again: connected again",
                    new[] { Asked, click, Asked, click }, World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Typed();
                ConnectionAndPopups.GetConnectionInfoFromUser(null);
                ConnectionAndPopups.currentPopup = ConnectionAndPopups.ConnectionPopup.None;
                UnityPlayer.Play(3);
                Same("the window is gone, the player was quicker and the mod is connected: nothing", new[] { Asked }, World.Calls);
                ConnectionAndPopups.currentPopup = ConnectionAndPopups.ConnectionPopup.InputConnectionInfo;
                UnityPlayer.Play(0.5f);
                Same("it waits for the window and connects then", new[] { Asked, click }, World.Calls);

                foreach (var busy in new[] { ConnectionAndPopups.ConnectionPopup.Connecting, ConnectionAndPopups.ConnectionPopup.ConnectionError, ConnectionAndPopups.ConnectionPopup.RoomIdMismatchWarning })
                {
                    run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                    Typed();
                    ConnectionAndPopups.GetConnectionInfoFromUser(null);
                    ConnectionAndPopups.currentPopup = busy;
                    UnityPlayer.Play(15);
                    Same("the mod shows " + busy + ": nothing", new[] { Asked }, World.Calls);
                    Check("and not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                }

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Typed();
                World.Broken = "ConnectionAndPopups.ConnectButtonClicked";
                ConnectionAndPopups.GetConnectionInfoFromUser(null);
                UnityPlayer.Play(1);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ConnectionAndPopups.ConnectButtonClicked is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = NewSave(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { Asked }, World.Calls);
            Same("the window keeps what was typed", "archipelago.gg:12345, Solarian1, ", ConnectionAndPopups.InputPopup_Server + ", " + ConnectionAndPopups.InputPopup_Slot + ", " + ConnectionAndPopups.InputPopup_Password);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));

            Section("nine-sols: a save that exists, the mod connects with what it holds");
            using (var proxy = new Proxy())
            {
                var resumed = $"ResumePreviousConnection(127.0.0.1, {proxy.Port}, Mag, secret, room 1)";

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var save = Save();
                ConnectionAndPopups.ResumePreviousConnection(save);
                Same("the mod connects to Kastrel's proxy, and the save keeps its room", new[] { resumed }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("no connect button for this", 0, UnityPlayer.Coroutines);

                ConnectionAndPopups.ResumePreviousConnection(Save());
                Same("back in the start menu and another save: the same again", new[] { resumed, resumed }, World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var broken = new APRandomizerSaveData { apConnectionData = null };
                ConnectionAndPopups.ResumePreviousConnection(broken);
                Same("a save without connection data is left to the mod", new[] { "ResumePreviousConnection(null, null, null, null, null)" }, World.Calls);
                Check("and the error is reported", run.Log.Contains("Error: Could not connect: NullReferenceException: target is null. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            stopped = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            ConnectionAndPopups.ResumePreviousConnection(Save());
            Same("Kastrel not running: the save stays as it is", new[] { "ResumePreviousConnection(archipelago.gg, 12345, Yi, old, room 1)" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
        }

        /// <summary>The game is started through Kastrel and a new save is picked; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun NewSave(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Typed();
            ConnectionAndPopups.GetConnectionInfoFromUser(null);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod's window as it comes: its own examples in the fields, not shown yet.</summary>
        static void Typed()
        {
            ConnectionAndPopups.currentPopup = ConnectionAndPopups.ConnectionPopup.None;
            ConnectionAndPopups.InputPopup_Server = "archipelago.gg:12345";
            ConnectionAndPopups.InputPopup_Slot = "Solarian1";
            ConnectionAndPopups.InputPopup_Password = "";
        }

        /// <summary>A save made by hand in another session.</summary>
        static APRandomizerSaveData Save()
        {
            var save = new APRandomizerSaveData();
            save.apConnectionData.hostname = "archipelago.gg";
            save.apConnectionData.port = 12345;
            save.apConnectionData.slotName = "Yi";
            save.apConnectionData.password = "old";
            save.apConnectionData.roomId = "room 1";
            return save;
        }
    }
}
