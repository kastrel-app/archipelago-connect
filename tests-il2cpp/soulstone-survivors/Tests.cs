// The Soulstone Survivors adapter (SoulstoneArchipelago), started like in the game: on the mod's
// first frame it does what the connect button of the mod's F8 panel does.
using System;
using System.Linq;
using SoulstoneAP;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class SoulstoneSurvivors
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.SoulstoneSurvivors.Adapter);

        public static void Run()
        {
            Section("soulstone-survivors: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("every player connects, joining or not: the Update of the mod's runtime", new[] { "SoulstoneAP.ApRuntime:Update postfix Frame.Tick" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("soulstone-survivors: connecting on the mod's first frame");
            ApRuntime runtime;
            using (var proxy = new Proxy())
            {
                var address = "127.0.0.1:" + proxy.Port;
                var connect = $"Connect(127.0.0.1, {proxy.Port}, Mag, secret)";

                (run, runtime) = Start(proxy.Port);
                Same("nothing before the mod's first frame", new string[0], World.Calls);
                Frames.Play(0, Update(runtime));
                Same("then it does what the connect button does, with host and port apart", new[] { connect }, World.Calls);
                Check("after saving what the button saves, which the login reads",
                    Plugin.Server.Value == address && Plugin.Slot.Value == "Mag" && Plugin.Password.Value == "secret"
                    && Saved().Contains("Server = " + address) && Saved().Contains("SlotName = Mag"), Saved());
                Check("and says so", run.Log.Contains("Info: Connecting to " + address + " as Mag."), string.Join(" | ", run.Log));
                Frames.Play(25, Update(runtime));
                Same("once: the mod keeps the connection", new[] { connect }, World.Calls);

                (run, runtime) = Start(proxy.Port, saved: "archipelago.gg:38281");
                Frames.Play(0, Update(runtime));
                Same("the mod's own auto connect to the address it saved is replaced on the same frame",
                    new[] { "Connect(archipelago.gg, 38281, Survivor, )", connect }, World.Calls);

                (run, runtime) = Start(proxy.Port, saved: address);
                Frames.Play(3, Update(runtime));
                Same("its auto connect to Kastrel's address stays: already connected", new[] { $"Connect(127.0.0.1, {proxy.Port}, Survivor, )" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                (run, runtime) = Start(proxy.Port, awake: false);
                Frames.Play(5, Update(runtime));
                Same("it waits until the mod's runtime is up", new string[0], World.Calls);
                World.Unity(runtime, "Awake");
                Frames.Play(0.5, Update(runtime));
                Same("and connects then", new[] { connect }, World.Calls);

                (run, runtime) = Start(proxy.Port, awake: false);
                Frames.Play(25, Update(runtime));
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual.") && World.Calls.Count == 0, string.Join(" | ", run.Log));

                (run, runtime) = Start(proxy.Port);
                World.Broken = "ApRuntime.Connect";
                Frames.Play(1, Update(runtime));
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ApRuntime.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            (run, runtime) = Start(World.ClosedPort());
            Frames.Play(3, Update(runtime));
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the saved address is left alone", Plugin.Server.Value == "localhost:38281" && !Saved().Contains("127.0.0.1"), Plugin.Server.Value);
            Check("the player is told to connect by hand", run.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", run.Log));
            AdapterRun.Stop();
        }

        /// <summary>
        /// A game started through Kastrel: BepInEx loads the mod first (the adapter depends on it),
        /// whose runtime wakes up (unless <paramref name="awake"/> is false), then the adapter. With
        /// <paramref name="saved"/>, the mod's config holds that address and auto connect is on.
        /// </summary>
        static (AdapterRun, ApRuntime) Start(int port, string saved = null, bool awake = true)
        {
            ApRuntime runtime = null;
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port), () =>
            {
                AdapterRun.Fresh(typeof(Plugin));
                AdapterRun.Fresh(typeof(ApRuntime));
                World.Static<ApRuntime>.Value = null;
                if (saved != null) AdapterRun.SaveConfig("soulstone.ap.bridge", "[Archipelago]\nServer = " + saved + "\nAutoConnect = true\n");
                AdapterRun.Plugin<Plugin>().Load();
                runtime = new ApRuntime(IntPtr.Zero);
                if (awake) World.Unity(runtime, "Awake");
            });
            return (run, runtime);
        }

        /// <summary>A frame of the mod's runtime, as Unity runs it.</summary>
        static Action Update(ApRuntime runtime)
        {
            return () => World.Unity(runtime, "Update");
        }

        /// <summary>The mod's config file as saved, or nothing.</summary>
        static string Saved()
        {
            return AdapterRun.ConfigText("soulstone.ap.bridge") ?? "";
        }
    }
}
