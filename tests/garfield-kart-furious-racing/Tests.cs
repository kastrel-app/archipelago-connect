// The Garfield Kart: Furious Racing adapter, started like in the game: when the mod shows its
// connection panel on the title screen, it fills the panel and does what its CONNECT button does.
using System;
using System.Linq;
using System.Reflection;
using GarfieldKartAPMod.Helpers;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>The mod's Archipelago client, which its panel asks whether the title screen may be left.</summary>
    enum GarfieldKartClient
    {
        Disconnected,
        Connected,
    }

    static class GarfieldKartFuriousRacing
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.GarfieldKart.Adapter);
        const string Typed = "Show(True, archipelago.gg, 38281, typed by hand, )";

        public static void Run()
        {
            Section("garfield-kart-furious-racing: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's panel being shown", new[] { "GarfieldKartAPMod.Helpers.ApConnectionPanel:Show postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects", new[] { "GarfieldKartAPMod.Helpers.ApConnectionPanel:Show postfix After" }, run.Patched);

            Section("garfield-kart-furious-racing: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var filled = $"Show(True, ws://127.0.0.1, {proxy.Port}, Mag, secret)";
                var connect = new[] { Typed, filled, "OnConnectPressed()" };

                Mod(GarfieldKartClient.Disconnected);
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the title screen can finish loading", new[] { Typed }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it fills the panel, host with ws and the port apart, and presses CONNECT", connect, World.Calls);
                Same("the host", "ws://127.0.0.1", ArchipelagoConnection.Host);
                Same("the port, as the panel's text", proxy.Port.ToString(), ArchipelagoConnection.Port);
                Same("the slot", "Mag", ArchipelagoConnection.Slot);
                Same("the password", "secret", ArchipelagoConnection.Password);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                UnityPlayer.Play(5);
                Same("filling the panel shows it again, which does not start another connection", connect, World.Calls);

                var panel = Mod(GarfieldKartClient.Disconnected);
                run = Start(proxy.Port, 3, role: "join");
                Same("a player who joins connects the same way", connect, World.Calls);

                panel = Mod(GarfieldKartClient.Connected);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Show(panel, false);
                UnityPlayer.Play(3);
                Same("the title screen while connected, the mod hides its panel: nothing", new[] { "Show(False, archipelago.gg, 38281, typed by hand, )" }, World.Calls);
                Same("nothing is waited for", 0, UnityPlayer.Coroutines);

                panel = Mod(GarfieldKartClient.Disconnected);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Show(panel, true);
                World.Static<GarfieldKartClient>.Value = GarfieldKartClient.Connected;
                UnityPlayer.Play(3);
                Same("connected by hand in the meantime: nothing", new[] { Typed }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the panel keeps what was typed", "archipelago.gg", ArchipelagoConnection.Host);

                Mod(GarfieldKartClient.Disconnected, connecting: true);
                run = Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { Typed }, World.Calls);

                panel = Mod(GarfieldKartClient.Disconnected);
                run = Start(proxy.Port, 3);
                Show(panel, true);
                UnityPlayer.Play(3);
                Same("back on the title screen after the connection was lost: connected again",
                    connect.Concat(new[] { filled, filled, "OnConnectPressed()" }).ToArray(), World.Calls);

                panel = Mod(GarfieldKartClient.Disconnected);
                ApConnectionPanel.instance = null;
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Show(panel, true);
                UnityPlayer.Play(5);
                Same("it waits until the mod has its panel", new[] { Typed }, World.Calls);
                ApConnectionPanel.instance = panel;
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                panel = Mod(GarfieldKartClient.Disconnected);
                ApConnectionPanel.instance = null;
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Show(panel, true);
                UnityPlayer.Play(25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                panel = Mod(GarfieldKartClient.Disconnected);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Show(panel, true);
                UnityEngine.Object.Destroy(panel);
                UnityPlayer.Play(25);
                Same("a panel that was destroyed with its screen counts as not there", new[] { Typed }, World.Calls);

                panel = Mod(GarfieldKartClient.Disconnected);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ApConnectionPanel.OnConnectPressed";
                Show(panel, true);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ApConnectionPanel.OnConnectPressed is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                panel = Mod(GarfieldKartClient.Disconnected);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ApConnectionPanel.Refresh";
                Show(panel, true);
                UnityPlayer.Play(3);
                Check("also when the panel cannot be filled", run.Log.Any(l => l.StartsWith("Error: Could not connect: InvalidOperationException: ApConnectionPanel.Refresh is broken.")), string.Join(" | ", run.Log));
                World.Broken = null;
                Show(panel, true);
                UnityPlayer.Play(3);
                Same("and the next time the panel is shown it connects", new[] { Typed, filled, filled, "OnConnectPressed()" }, World.Calls);
            }

            Mod(GarfieldKartClient.Disconnected);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { Typed }, World.Calls);
            Same("the panel keeps what was typed", "archipelago.gg", ArchipelagoConnection.Host);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            ApConnectionPanel.instance = null;
        }

        /// <summary>The game is started through Kastrel and the mod shows its panel on the title screen; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role));
            Show(ApConnectionPanel.instance, true);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod with its panel built, holding what the player typed the last time.</summary>
        static ApConnectionPanel Mod(GarfieldKartClient client, bool connecting = false)
        {
            World.Static<GarfieldKartClient>.Value = client;
            ArchipelagoConnection.Host = "archipelago.gg";
            ArchipelagoConnection.Port = "38281";
            ArchipelagoConnection.Slot = "typed by hand";
            ArchipelagoConnection.Password = "";
            return ApConnectionPanel.instance = new ApConnectionPanel { connecting = connecting };
        }

        /// <summary>The mod shows or hides its panel, as it does when the title screen opens.</summary>
        static void Show(ApConnectionPanel panel, bool show)
        {
            var m = typeof(ApConnectionPanel).GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic);
            try { m.Invoke(panel, new object[] { show }); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
        }
    }
}
