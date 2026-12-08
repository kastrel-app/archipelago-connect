// The Outward adapter (Outward Archipelago), started like in the game: the mod's connector has
// read the config and will connect by itself from its first frame on, and the adapter, loading
// right after the mod, puts the data from Kastrel in place of what the connector read.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using OutwardArchipelago.Archipelago;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "Outward": that is the adapter's namespace, Kastrel.Connect.Outward
    static class OutwardGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Outward.Adapter);
        const string FromConfig = "archipelago.gg:38281 as Player1 with typed by hand";

        public static void Run()
        {
            Section("outward: the game starts");
            var mod = Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: the mod keeps its config", FromConfig, Kept(mod));
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));
            Same("nothing waits", 0, UnityPlayer.Coroutines);

            mod = Mod();
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's game: nothing either, the host connects", FromConfig, Kept(mod));
            Check("and it says so", run.Log.Any(l => l.Contains("Joining another player's game")), string.Join(" | ", run.Log));
            Same("nothing waits", 0, UnityPlayer.Coroutines);
            Same("nothing is patched in any case", new string[0], run.Patched);

            Section("outward: before the mod's first attempt");
            using (var proxy = new Proxy())
            {
                var fromKastrel = $"ws://127.0.0.1:{proxy.Port} as Mag with secret";

                mod = Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Same("the host's game: at once, before a frame passed, the proxy over ws with slot and password from Kastrel", fromKastrel, Kept(mod));
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("nothing is patched", new string[0], run.Patched);
                UnityPlayer.Play(30);
                Same("once: the mod keeps it for every later attempt", 1, run.Log.Count);

                mod = Mod(connected: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Same("already connected: nothing", FromConfig, Kept(mod));
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Instance(null);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityPlayer.Play(5);
                Same("it waits until the mod made its connector", 0, run.Log.Count);
                mod = Mod();
                UnityPlayer.Play(0.5f);
                Same("and sets it then, for the mod's next attempt", fromKastrel, Kept(mod));

                Instance(null);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityPlayer.Play(25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                mod = Mod();
                UnityEngine.Object.Destroy(mod);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Same("a connector that was destroyed counts as not there", FromConfig, Kept(mod));
                Same("it waits", 1, UnityPlayer.Coroutines);

                // a new game mends the stand-ins, so the setter breaks after the start and the mod comes up a moment late
                Instance(null);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                mod = Mod();
                World.Broken = "ArchipelagoConnector.Host";
                UnityPlayer.Play(0.5f);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoConnector.Host is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and the mod keeps its config", FromConfig, Kept(mod));
            }

            mod = Mod();
            var stopped = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            Same("Kastrel not running: the mod keeps its config", FromConfig, Kept(mod));
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
        }

        /// <summary>
        /// The mod as its own Awake leaves it, which BepInEx runs before the adapter's: the
        /// connector is there and has read the config. (Made without a game object, so the new
        /// game an AdapterRun starts does not take it away.)
        /// </summary>
        static ArchipelagoConnector Mod(bool connected = false)
        {
            var mod = (ArchipelagoConnector)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoConnector));
            World.Broken = null;
            Set(mod, "Host", "archipelago.gg");
            Set(mod, "Port", 38281);
            Set(mod, "SlotName", "Player1");
            Set(mod, "Password", "typed by hand");
            Set(mod, "IsConnected", connected);
            Instance(mod);
            return mod;
        }

        static void Instance(ArchipelagoConnector mod)
        {
            typeof(ArchipelagoConnector).GetProperty(nameof(ArchipelagoConnector.Instance)).SetValue(null, mod);
        }

        static void Set(ArchipelagoConnector mod, string name, object value)
        {
            typeof(ArchipelagoConnector).GetProperty(name).SetValue(mod, value);
        }

        /// <summary>What the mod's next attempt would log in to.</summary>
        static string Kept(ArchipelagoConnector mod)
        {
            return mod.Host + ":" + mod.Port + " as " + mod.SlotName + " with " + mod.Password;
        }
    }
}
