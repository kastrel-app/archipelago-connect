// The Lethal Company adapter (APLC): what it does with the host's connection, with a connection
// another player receives, with saves, and when it connects a new save.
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

        public static void Run()
        {
            Section("lethal-company: what the adapter patches");
            var none = new AdapterRun(Adapter, null);
            Same("the methods it patches", new[] { "APLC.APLCNetworking:SendConnectionClientRpc", "APLC.APLCNetworking:SendConnectionServerRpc", "Terminal:Start" }, none.PatchTargets());
            foreach (var t in none.PatchTargets()) Check(t + " exists", AdapterRun.Resolves(t));

            HandingOn();
            Receiving();
            Saves();
            Connecting();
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
            run.CallPatched(Networking(true), "SendConnectionServerRpc", "HandOn", "127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("the others get the real server", new[] { "SendConnectionServerRpc(archipelago.gg, 38281, Mag, secret, Lethal Company)" }, World.Calls);
            Check("and it says so", run.Log.Any(l => l.Contains("archipelago.gg:38281")));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, serverHost: "archipelago.gg", serverPort: 38281));
            run.CallPatched(Networking(true), "SendConnectionServerRpc", "HandOn", "my.server", 1234, "Mag", "", "Lethal Company");
            Same("a connection typed in the game goes out as it is", new[] { "SendConnectionServerRpc(my.server, 1234, Mag, , Lethal Company)" }, World.Calls);

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            run.CallPatched(Networking(true), "SendConnectionServerRpc", "HandOn", "127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("without the real server in the file nothing changes", new[] { "SendConnectionServerRpc(127.0.0.1, 5000, Mag, secret, Lethal Company)" }, World.Calls);

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, serverHost: "archipelago.gg", serverPort: 38281));
            run.CallPatched(Networking(false), "SendConnectionServerRpc", "HandOn", "127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("only the host changes what goes out", new[] { "SendConnectionServerRpc(127.0.0.1, 5000, Mag, secret, Lethal Company)" }, World.Calls);

            run = new AdapterRun(Adapter, null);
            run.CallPatched(Networking(true), "SendConnectionServerRpc", "HandOn", "127.0.0.1", 5000, "Mag", "secret", "Lethal Company");
            Same("not started by Kastrel: nothing changes", new[] { "SendConnectionServerRpc(127.0.0.1, 5000, Mag, secret, Lethal Company)" }, World.Calls);
        }

        /// <summary>Another player with Kastrel connects through their own proxy, whatever the host sent.</summary>
        static void Receiving()
        {
            Section("lethal-company: another player receives the connection");
            var run = new AdapterRun(Adapter, AdapterRun.Connection(6000, role: "join"));
            run.CallPatched(Networking(false), "SendConnectionClientRpc", "Receive", "archipelago.gg", 38281, "Mag", "", "Lethal Company");
            Same("connects through this computer's proxy", new[] { "SendConnectionClientRpc(127.0.0.1, 6000, Mag, secret, Lethal Company)" }, World.Calls);
            Check("and says what the host sent", run.Log.Any(l => l.Contains("archipelago.gg:38281")));

            run = new AdapterRun(Adapter, AdapterRun.Connection(6000));
            run.CallPatched(Networking(true), "SendConnectionClientRpc", "Receive", "archipelago.gg", 38281, "Mag", "", "Lethal Company");
            Same("the host itself keeps what it sent", new[] { "SendConnectionClientRpc(archipelago.gg, 38281, Mag, , Lethal Company)" }, World.Calls);

            run = new AdapterRun(Adapter, null);
            run.CallPatched(Networking(false), "SendConnectionClientRpc", "Receive", "archipelago.gg", 38281, "Mag", "", "Lethal Company");
            Same("a player without Kastrel's file keeps it too", new[] { "SendConnectionClientRpc(archipelago.gg, 38281, Mag, , Lethal Company)" }, World.Calls);

            // the binding is strict: patched onto a method without `url`, Harmony would refuse
            string refused = null;
            try { run.CallPatched(Networking(false), "SendConnection", "Receive", new ConnectionInfo("h", 1, "s", "p")); }
            catch (InvalidOperationException e) { refused = e.Message; }
            Check("a prefix that does not fit the method is refused", refused != null && refused.Contains("no parameter of that name"), refused);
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
            run.Call("Before");
            Same("the save now names the proxy", new[] { "ES3.Save(ArchipelagoURL, 127.0.0.1, LCSaveFile1)", "ES3.Save(ArchipelagoPort, 5000, LCSaveFile1)", "ES3.Save(ArchipelagoPassword, secret, LCSaveFile1)" }, World.Calls);
            Same("the port is stored as a number", typeof(int), ES3.Files[Save]["ArchipelagoPort"].GetType());

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            run.Call("Before");
            Same("a save that names it already stays as it is", 0, World.Calls.Count);

            SaveFile(new Dictionary<string, object> { ["ArchipelagoSlot"] = "Someone else", ["ArchipelagoURL"] = "archipelago.gg", ["ArchipelagoPort"] = 38281 });
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            run.Call("Before");
            Same("a save of another slot stays as it is", 0, World.Calls.Count);

            SaveFile(null);
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            run.Call("Before");
            Same("a new save is left to the connect after the start", 0, World.Calls.Count);

            GameNetworkManager.Instance = null;
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            run.Call("Before");
            Check("a game in an unexpected state is reported, not thrown", run.Log.Any(l => l.StartsWith("Error") && l.Contains("Could not prepare the save")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, null);
            run.Call("Before");
            Same("not started by Kastrel: nothing", 0, World.Calls.Count);
        }

        static void Round(bool server)
        {
            StartOfRound.Instance = new StartOfRound { IsServer = server };
            APLCNetworking.Instance = Networking(server);
            MultiworldHandler.Instance = null;
        }

        static readonly string[] Connected =
        {
            "SetConnectionInfo(127.0.0.1, {0}, Mag, secret)",
            "MwState(127.0.0.1, {0}, Mag, secret)",
            "SendConnection(127.0.0.1, {0}, Mag, secret)",
        };

        static IEnumerable<string> ConnectedAt(int port)
        {
            return Connected.Select(c => string.Format(c, port));
        }

        /// <summary>After the start a new save is connected the way /connect does it.</summary>
        static void Connecting()
        {
            Section("lethal-company: a new save connects by itself");
            using (var proxy = new Proxy())
            {
                Round(server: true);
                SaveFile(null);
                var run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("a save that does not exist yet connects like /connect", ConnectedAt(proxy.Port), World.Calls);

                SaveFile(new Dictionary<string, object> { ["Stats_DaysSpent"] = 0, ["ArchipelagoSlot"] = "Someone else" });
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("a save still on day 0 too", ConnectedAt(proxy.Port), World.Calls);

                SaveFile(new Dictionary<string, object> { ["Stats_DaysSpent"] = 4, ["ArchipelagoSlot"] = "Mag" });
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("a played save of this slot too", ConnectedAt(proxy.Port), World.Calls);

                SaveFile(new Dictionary<string, object> { ["Stats_DaysSpent"] = 4, ["ArchipelagoSlot"] = "Someone else" });
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("a played save of another slot is left alone", 0, World.Calls.Count);
                Check("and the player is told", run.Log.Any(l => l.Contains("belongs to another slot")));

                SaveFile(null);
                MultiworldHandler.Instance = new MultiworldHandler();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("a save APLC connected itself is left alone", 0, World.Calls.Count);

                Round(server: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("only the host connects; the others get it from the host", 0, World.Calls.Count);
            }

            Round(server: true);
            SaveFile(null);
            var closed = World.ClosedPort();
            var gone = new AdapterRun(Adapter, AdapterRun.Connection(closed));
            gone.Call("Connect");
            Same("Kastrel not running: nothing", 0, World.Calls.Count);
            Check("and the player is told to connect by hand", gone.Log.Any(l => l.StartsWith("Warning") && l.Contains("Connect in the game as usual")));
        }
    }
}
