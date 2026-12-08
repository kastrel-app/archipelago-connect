// The Blue Prince adapter (BluePrinceArchipelago), started like in the game: on the first frame the
// mod's console is drawn it does what the console's connect button does.
using System;
using System.Linq;
using BluePrinceArchipelago;
using BluePrinceArchipelago.Archipelago;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class BluePrinceGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.BluePrince.Adapter);

        public static void Run()
        {
            Section("blue-prince: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("every game connects, joining or not: the mod's console", new[] { "BluePrinceArchipelago.Archipelago.ArchipelagoConsole:OnGUI postfix Frame.Tick" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("blue-prince: connecting on the console's first frame");
            using (var proxy = new Proxy())
            {
                var uri = "ws://127.0.0.1:" + proxy.Port;
                var button = new[] { $"UpdateServerDetails({uri}, Mag, secret)", $"Connect({uri}, Mag, secret)" };

                run = Start(proxy.Port);
                Same("nothing before the console is drawn", new string[0], World.Calls);
                Frames.Play(0, ArchipelagoConsole.OnGUI);
                Same("then what the connect button does: save the details, connect, with the address as ws:// URL", button, World.Calls);
                var data = ArchipelagoClient.ServerData;
                Check("into the fields the console's text boxes edit", data.Uri == uri && data.SlotName == "Mag" && data.Password == "secret", data.Uri);
                Check("and says so", run.Log.Contains("Info: Connecting to " + uri + " as Mag."), string.Join(" | ", run.Log));
                Frames.Play(25, ArchipelagoConsole.OnGUI);
                Same("once: the mod keeps the connection", button, World.Calls);

                run = Start(proxy.Port, connected: true);
                Frames.Play(3, ArchipelagoConsole.OnGUI);
                Same("already connected: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                run = Start(proxy.Port, load: false);
                Frames.Play(5, ArchipelagoConsole.OnGUI);
                Same("it waits until the mod has its client", new string[0], World.Calls);
                AdapterRun.Plugin<Plugin>().Load();
                Frames.Play(0.5, ArchipelagoConsole.OnGUI);
                Same("and connects then", button, World.Calls);

                run = Start(proxy.Port, load: false);
                Frames.Play(25, ArchipelagoConsole.OnGUI);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual.") && World.Calls.Count == 0, string.Join(" | ", run.Log));

                run = Start(proxy.Port);
                World.Broken = "ArchipelagoClient.Connect";
                Frames.Play(1, ArchipelagoConsole.OnGUI);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            run = Start(World.ClosedPort());
            Frames.Play(3, ArchipelagoConsole.OnGUI);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the saved address is left alone", ArchipelagoClient.ServerData.Uri == "archipelago.gg:38281" && ArchipelagoClient.ServerData.SlotName == "Me", ArchipelagoClient.ServerData.Uri);
            Check("the player is told to connect by hand", run.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", run.Log));
            AdapterRun.Stop();
        }

        /// <summary>
        /// A game started through Kastrel: BepInEx loads the mod first (the adapter depends on it),
        /// which makes its client (unless <paramref name="load"/> is false) and shows the details it
        /// saved last time, then the adapter. <paramref name="connected"/>: the mod is logged in already.
        /// </summary>
        static AdapterRun Start(int port, bool load = true, bool connected = false)
        {
            return new AdapterRun(Adapter, AdapterRun.Connection(port), () =>
            {
                AdapterRun.Fresh(typeof(Plugin));
                AdapterRun.Fresh(typeof(ArchipelagoClient));
                ArchipelagoClient.ServerData = new ArchipelagoData("archipelago.gg:38281", "Me");
                ArchipelagoClient.Authenticated = connected;
                if (load) AdapterRun.Plugin<Plugin>().Load();
            });
        }
    }
}
