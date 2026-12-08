// The A Little to the Left adapter, started like in the game: right after the mod's Load, which
// may have started the mod's own connect, it does what the connect button of the mod's dialog does.
using System;
using System.Linq;
using ALTTLArchipelago;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>The mod's session (its Connection, which the adapter does not touch).</summary>
    sealed class AlttlSession
    {
        public bool Connected;
    }

    static class ALittleToTheLeft
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ALTTL.Adapter);
        const string Guid = "droha.alttl.archipelago";

        public static void Run()
        {
            Section("a-little-to-the-left: the game starts");
            var run = Start(0, null);
            Same("not started by Kastrel: nothing", new string[0], World.Calls.Concat(run.Patched));
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            Section("a-little-to-the-left: connecting after the mod's Load");
            using (var proxy = new Proxy())
            {
                var connect = $"ConnectAsync(1, 127.0.0.1, {proxy.Port}, Mag, secret)";

                run = Start(proxy.Port, null);
                Same("a first start: what the connect button does, host and port apart, nothing patched", new[] { connect }, World.Calls.Concat(run.Patched));
                Check("which saves the address, as the button does", Plugin.HostSetting == "127.0.0.1" && Plugin.PortSetting == proxy.Port
                    && AdapterRun.ConfigText(Guid).Contains("Host = 127.0.0.1") && AdapterRun.ConfigText(Guid).Contains("SlotName = Mag"), AdapterRun.ConfigText(Guid));
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                run = Start(proxy.Port, Saved("archipelago.gg", 38281));
                Same("the mod's own connect at launch, to the address it saved, is dropped for a new attempt",
                    new[] { "ConnectAsync(0, archipelago.gg, 38281, Me, )", connect }, World.Calls);

                run = Start(proxy.Port, Saved("127.0.0.1", proxy.Port + 1));
                Same("also when only the port is another, Kastrel's of an earlier start",
                    new[] { $"ConnectAsync(0, 127.0.0.1, {proxy.Port + 1}, Me, )", connect }, World.Calls);

                run = Start(proxy.Port, Saved("127.0.0.1", proxy.Port));
                Same("its own connect to Kastrel's address stays", new[] { $"ConnectAsync(0, 127.0.0.1, {proxy.Port}, Me, )" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                run = Start(proxy.Port, null, connected: true);
                Same("already connected: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                run = Start(proxy.Port, null, load: false);
                Check("the mod did not get through its Load: reported, nothing done",
                    World.Calls.Count == 0 && run.Log.Any(l => l.StartsWith("Error: Could not connect: NullReferenceException")), string.Join(" | ", run.Log));

                World.Broken = "Plugin.ApplySettings";
                run = Start(proxy.Port, null);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Plugin.ApplySettings is broken. Connect in the game as usual.") && World.Calls.Count == 0,
                    string.Join(" | ", run.Log));
            }

            run = Start(World.ClosedPort(), Saved("archipelago.gg", 38281));
            Same("Kastrel not running: only the mod's own connect", new[] { "ConnectAsync(0, archipelago.gg, 38281, Me, )" }, World.Calls);
            Check("the saved address is left alone", Plugin.HostSetting == "archipelago.gg", Plugin.HostSetting);
            Check("and the player is told to connect by hand", run.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", run.Log));
            AdapterRun.Stop();
        }

        /// <summary>The config file a game started before left, with that address and a slot name.</summary>
        static string Saved(string host, int port)
        {
            return "[Server]\nHost = " + host + "\nPort = " + port + "\nSlotName = Me\nPassword = \nAutoConnect = true\n";
        }

        /// <summary>
        /// A game started through Kastrel (with <paramref name="port"/> 0: without it): BepInEx loads
        /// the mod, unless <paramref name="load"/> is false, from its config file <paramref name="config"/>
        /// (or none), then the adapter.
        /// </summary>
        static AdapterRun Start(int port, string config, bool load = true, bool connected = false)
        {
            var broken = World.Broken;
            return new AdapterRun(Adapter, port == 0 ? null : AdapterRun.Connection(port), () =>
            {
                World.Broken = broken;
                AdapterRun.Fresh(typeof(Plugin));
                World.Static<AlttlSession>.Value = new AlttlSession { Connected = connected };
                if (config != null) AdapterRun.SaveConfig(Guid, config);
                if (load) AdapterRun.Plugin<Plugin>().Load();
            });
        }
    }
}
