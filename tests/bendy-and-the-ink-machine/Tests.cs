// The Bendy and the Ink Machine adapter (Bendy and the Archipelago Machine), started like in the
// game: a moment after the start it fills in the mod's connection box and does what its Connect
// button does.
using System;
using System.Linq;
using System.Reflection;
using BendyAndTheArchipelagoMachine.Archipelago;
using static Kastrel.Connect.Tests.Checks;
using Plugin = BendyAndTheArchipelagoMachine.BendyAndTheArchipelagoMachine;

namespace Kastrel.Connect.Tests
{
    static class BendyAndTheInkMachine
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Bendy.Adapter);

        public static void Run()
        {
            Section("bendy-and-the-ink-machine: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            UnityPlayer.Play(3);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Same("and the mod is left alone", new string[0], World.Calls);
            Same("with its box as it was", "archipelago.gg:38281", Client.serverData.Uri);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            Section("bendy-and-the-ink-machine: connecting after the start");
            using (var proxy = new Proxy())
            {
                var connect = new[] { $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };

                Mod();
                run = Start(proxy.Port, 0.5f);
                Same("nothing is patched, the adapter only waits", new string[0], run.Patched);
                Check("it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("nothing in the first moment, so the game can start", new string[0], World.Calls);
                UnityPlayer.Play(1);
                Same("then it fills in the box and does what the Connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                UnityPlayer.Play(60);
                Same("once: the mod does not disconnect on purpose", connect, World.Calls);
                Same("and nothing is left waiting", 0, UnityPlayer.Coroutines);

                Mod();
                Start(proxy.Port, 3, role: "join");
                Same("the role does not matter, every game connects", connect, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new string[0], World.Calls);
                Same("the box keeps its fields", "archipelago.gg:38281", Client.serverData.Uri);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(connecting: true);
                run = Start(proxy.Port, 3);
                Same("still connecting: nothing either", new string[0], World.Calls);
                Same("the box keeps its fields", "Bendy", Client.serverData.SlotName);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod();
                Plugin.ArchipelagoClient = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod made its client", new string[0], World.Calls);
                Plugin.ArchipelagoClient = new Client();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Mod();
                Plugin.ArchipelagoClient = null;
                run = Start(proxy.Port, 25);
                Same("a mod that never comes up: nothing", new string[0], World.Calls);
                Check("and not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "Client.Connect";
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Client.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Same("the box keeps what was in it", "archipelago.gg:38281", Client.serverData.Uri);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Plugin.ArchipelagoClient = null;
        }

        /// <summary>The game is started through Kastrel; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role: role));
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod after its Awake: a client, and the box filled from the mod's own config.json.</summary>
        static void Mod(bool connected = false, bool connecting = false)
        {
            var client = new Client();
            typeof(Client).GetField("attemptingConnection", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(client, connecting);
            Client.authenticated = connected;
            Client.serverData = new ArchipelagoData { Uri = "archipelago.gg:38281", SlotName = "Bendy" };
            Plugin.ArchipelagoClient = client;
        }
    }
}
