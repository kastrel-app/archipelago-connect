// The Lethal Company adapter (APLC), started like in the game: what it patches, what it does with
// the host's connection and with one another player receives, with saves, and how it connects a
// new save once the game is up.
using System;
using System.Collections.Generic;
using System.Linq;
using APLC;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class LethalCompany
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.APLC.Adapter);
        const string Save = "LCSaveFile1";

        static readonly string[] Patches =
        {
            "APLC.APLCNetworking:SendConnectionClientRpc prefix Receive",
            "APLC.APLCNetworking:SendConnectionServerRpc prefix HandOn",
            "Terminal:Start prefix Before, postfix After",
        };

        public static void Run()
        {
            Starting();
            HandingOn();
            Receiving();
            Saves();
            Connecting();
            Waiting();
        }

        static void Starting()
        {
            Section("lethal-company: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the terminal and both directions of the connection message", Patches, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag (host)."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("another player's game gets the same patches", Patches, run.Patched);
        }

        static APLCNetworking Networking(bool server)
        {
            return new APLCNetworking { IsServer = server };
        }

        /// <summary>The host sends its connection to everyone: the others must not get the host's own proxy.</summary>
        static void HandingOn()
        {
            Section("lethal-company: the host hands on the connection");
            var run = new AdapterRun(Adapter, AdapterRun.Connection(5000, serverHost: "archipelago.gg", serverPort: 38281));
            Networking(true).SendConnectionServerRpc("127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("the others get the real server", new[] { "SendConnectionServerRpc(archipelago.gg, 38281, Mag, secret, Lethal Company)" }, World.Calls);
            Check("and it says so", run.Log.Any(l => l.Contains("archipelago.gg:38281")));

            new AdapterRun(Adapter, AdapterRun.Connection(5000, serverHost: "archipelago.gg", serverPort: 38281));
            Networking(true).SendConnectionServerRpc("my.server", 1234, "Mag", "", "Lethal Company");
            Same("a connection typed in the game goes out as it is", new[] { "SendConnectionServerRpc(my.server, 1234, Mag, , Lethal Company)" }, World.Calls);

            new AdapterRun(Adapter, AdapterRun.Connection(5000, serverHost: "archipelago.gg", serverPort: 38281));
            Networking(true).SendConnectionServerRpc("127.0.0.1", 5001, "Mag", "secret", "Lethal Company");
            Same("so does one to another port of this computer", new[] { "SendConnectionServerRpc(127.0.0.1, 5001, Mag, secret, Lethal Company)" }, World.Calls);

            new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Networking(true).SendConnectionServerRpc("127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("without the real server in the file nothing changes", new[] { "SendConnectionServerRpc(127.0.0.1, 5000, Mag, secret, Lethal Company)" }, World.Calls);

            new AdapterRun(Adapter, AdapterRun.Connection(5000, serverHost: "archipelago.gg", serverPort: 38281));
            Networking(false).SendConnectionServerRpc("127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("only the host changes what goes out", new[] { "SendConnectionServerRpc(127.0.0.1, 5000, Mag, secret, Lethal Company)" }, World.Calls);

            new AdapterRun(Adapter, null);
            Networking(true).SendConnectionServerRpc("127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("not started by Kastrel: nothing changes", new[] { "SendConnectionServerRpc(127.0.0.1, 5000, Mag, secret, Lethal Company)" }, World.Calls);
        }

        /// <summary>Another player with Kastrel connects through their own proxy, whatever the host sent.</summary>
        static void Receiving()
        {
            Section("lethal-company: another player receives the connection");
            var run = new AdapterRun(Adapter, AdapterRun.Connection(6000, role: "join"));
            Networking(false).SendConnectionClientRpc("archipelago.gg", 38281, "Mag", "", "Lethal Company");
            Same("connects through this computer's proxy", new[] { "SendConnectionClientRpc(127.0.0.1, 6000, Mag, secret, Lethal Company)" }, World.Calls);
            Check("and says what the host sent", run.Log.Any(l => l.Contains("archipelago.gg:38281")));

            new AdapterRun(Adapter, AdapterRun.Connection(6000));
            Networking(true).SendConnectionClientRpc("archipelago.gg", 38281, "Mag", "", "Lethal Company");
            Same("the host itself keeps what it sent", new[] { "SendConnectionClientRpc(archipelago.gg, 38281, Mag, , Lethal Company)" }, World.Calls);

            new AdapterRun(Adapter, null);
            Networking(false).SendConnectionClientRpc("archipelago.gg", 38281, "Mag", "", "Lethal Company");
            Same("a player without Kastrel's file keeps it too", new[] { "SendConnectionClientRpc(archipelago.gg, 38281, Mag, , Lethal Company)" }, World.Calls);
        }

        static void SaveFile(Dictionary<string, object> values)
        {
            ES3.Files.Clear();
            if (values != null) ES3.Files[Save] = values;
            GameNetworkManager.Instance = new GameNetworkManager { currentSaveFileName = Save };
        }

        /// <summary>Before the terminal starts, a save of this slot is pointed at the proxy; APLC reconnects it then by itself.</summary>
        static void Saves()
        {
            Section("lethal-company: saves of this slot connect through Kastrel");
            SaveFile(new Dictionary<string, object> { ["ArchipelagoSlot"] = "Mag", ["ArchipelagoURL"] = "archipelago.gg", ["ArchipelagoPort"] = 38281 });
            var run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            World.Unity(new Terminal(), "Start");
            Same("the save names the proxy before the terminal starts", new[] { "ES3.Save(ArchipelagoURL, 127.0.0.1, LCSaveFile1)", "ES3.Save(ArchipelagoPort, 5000, LCSaveFile1)", "ES3.Save(ArchipelagoPassword, secret, LCSaveFile1)", "Terminal.Start()" }, World.Calls);
            Same("the port is stored as a number", typeof(int), ES3.Files[Save]["ArchipelagoPort"].GetType());
            Check("and it says so", run.Log.Any(l => l.Contains("This save now connects through 127.0.0.1:5000")));

            new AdapterRun(Adapter, AdapterRun.Connection(5000));
            World.Unity(new Terminal(), "Start");
            Same("a save that names it already stays as it is", new[] { "Terminal.Start()" }, World.Calls);

            ES3.Files[Save]["ArchipelagoPort"] = 5001;
            new AdapterRun(Adapter, AdapterRun.Connection(5000));
            World.Unity(new Terminal(), "Start");
            Check("one that names another port of the proxy is pointed at this one", ES3.Files[Save]["ArchipelagoPort"] is int p && p == 5000);

            SaveFile(new Dictionary<string, object> { ["ArchipelagoSlot"] = "Someone else", ["ArchipelagoURL"] = "archipelago.gg", ["ArchipelagoPort"] = 38281 });
            new AdapterRun(Adapter, AdapterRun.Connection(5000));
            World.Unity(new Terminal(), "Start");
            Same("a save of another slot stays as it is", new[] { "Terminal.Start()" }, World.Calls);

            SaveFile(null);
            new AdapterRun(Adapter, AdapterRun.Connection(5000));
            World.Unity(new Terminal(), "Start");
            Same("a new save is left to the connect after the start", new[] { "Terminal.Start()" }, World.Calls);

            GameNetworkManager.Instance = null;
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            World.Unity(new Terminal(), "Start");
            Check("a game in an unexpected state is reported, not thrown", run.Log.Any(l => l.StartsWith("Error") && l.Contains("Could not prepare the save")), string.Join(" | ", run.Log));
            Same("and the terminal starts as always", new[] { "Terminal.Start()" }, World.Calls);
        }

        static void Round(bool server)
        {
            StartOfRound.Instance = new StartOfRound { IsServer = server };
            APLCNetworking.Instance = Networking(server);
            MultiworldHandler.Instance = null;
        }

        static IEnumerable<string> ConnectedAt(int port)
        {
            return new[]
            {
                "Terminal.Start()",
                $"SetConnectionInfo(127.0.0.1, {port}, Mag, secret)",
                $"MwState(127.0.0.1, {port}, Mag, secret)",
                $"SendConnection(127.0.0.1, {port}, Mag, secret)",
            };
        }

        static readonly string[] NotConnected = { "Terminal.Start()" };

        /// <summary>The game is started through Kastrel and the terminal comes up; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds = 3)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            World.Unity(new Terminal(), "Start");
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>After the start a new save is connected the way /connect does it.</summary>
        static void Connecting()
        {
            Section("lethal-company: a new save connects by itself");
            using (var proxy = new Proxy())
            {
                Round(server: true);
                SaveFile(null);
                var run = Start(proxy.Port, 1.5f);
                Same("nothing in the first two seconds, so the game can finish starting", NotConnected, World.Calls);
                UnityPlayer.Play(1);
                Same("then a save that does not exist yet connects like /connect", ConnectedAt(proxy.Port), World.Calls);
                Check("and it says so", run.Log.Any(l => l.Contains("Connecting to 127.0.0.1:" + proxy.Port + " as Mag")));
                Same("on an object of its own that survives scene changes", new[] { "KastrelConnect (HideAndDontSave)" }, UnityPlayer.KeptObjects);
                Same("and nothing is left running", 0, UnityPlayer.Coroutines);

                SaveFile(new Dictionary<string, object> { ["Stats_DaysSpent"] = 0, ["ArchipelagoSlot"] = "Someone else" });
                Start(proxy.Port);
                Same("a save still on day 0 too", ConnectedAt(proxy.Port), World.Calls);

                SaveFile(new Dictionary<string, object> { ["Stats_DaysSpent"] = 4, ["ArchipelagoSlot"] = "Mag" });
                Start(proxy.Port);
                Same("a played save of this slot too", ConnectedAt(proxy.Port).Where(c => !c.StartsWith("ES3")), World.Calls.Where(c => !c.StartsWith("ES3")));

                SaveFile(new Dictionary<string, object> { ["Stats_DaysSpent"] = 4, ["ArchipelagoSlot"] = "Someone else" });
                run = Start(proxy.Port);
                Same("a played save of another slot is left alone", NotConnected, World.Calls);
                Check("and the player is told", run.Log.Any(l => l.Contains("belongs to another slot")));

                SaveFile(null);
                MultiworldHandler.Instance = new MultiworldHandler();
                Start(proxy.Port);
                Same("a save APLC connected itself is left alone", NotConnected, World.Calls);

                Round(server: false);
                Start(proxy.Port);
                Same("only the host connects; the others get it from the host", NotConnected, World.Calls);

                Round(server: true);
                SaveFile(null);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ChatHandler.SetConnectionInfo";
                World.Unity(new Terminal(), "Start");
                UnityPlayer.Play(3);
                Check("an error in APLC is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ChatHandler.SetConnectionInfo is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Unity(new Terminal(), "Start");
                GameNetworkManager.Instance = null;
                UnityPlayer.Play(3);
                Check("so is a game in an unexpected state", run.Log.Any(l => l.StartsWith("Error: Could not connect: NullReferenceException")), string.Join(" | ", run.Log));
            }

            Round(server: true);
            SaveFile(null);
            var gone = Start(World.ClosedPort());
            Same("Kastrel not running: nothing", NotConnected, World.Calls);
            Check("and the player is told to connect by hand", gone.Log.Any(l => l.StartsWith("Warning") && l.Contains("Kastrel is not running")));
        }

        /// <summary>The connect waits for APLC's network object, and not forever.</summary>
        static void Waiting()
        {
            Section("lethal-company: waiting for the game");
            using (var proxy = new Proxy())
            {
                Round(server: true);
                SaveFile(null);
                APLCNetworking.Instance = null;
                Start(proxy.Port, 10);
                Same("no network object yet: it waits", NotConnected, World.Calls);
                APLCNetworking.Instance = Networking(true);
                UnityPlayer.Play(0.5f);
                Same("and connects once there is one", ConnectedAt(proxy.Port), World.Calls);

                var destroyed = Networking(true);
                UnityEngine.Object.Destroy(destroyed);
                APLCNetworking.Instance = destroyed;
                var run = Start(proxy.Port, 25);
                Same("a destroyed one does not count", NotConnected, World.Calls);
                Check("after 20 seconds it gives up and says so", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and stops waiting", 0, UnityPlayer.Coroutines);

                Round(server: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "APLCNetworking.Instance";
                World.Unity(new Terminal(), "Start");
                UnityPlayer.Play(25);
                Check("when looking fails it gives up with the reason",
                    run.Log.Contains("Warning: Gave up waiting for the game (InvalidOperationException: APLCNetworking.Instance is broken). Connect in the game as usual."), string.Join(" | ", run.Log));
            }
        }
    }
}
