// The Content Warning adapter, started like in the game: when the mod has built its panel in the
// main menu, it does what the panel's connect button does, with the data from Kastrel in the
// mod's settings.
using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using ContentWarningArchipelago.Core;
using ContentWarningArchipelago.UI;
using UnityEngine;
using static Kastrel.Connect.Tests.Checks;
using Plugin = ContentWarningArchipelago.Plugin;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the stand-in of the mod's client keeps without a field of its own.</summary>
    sealed class ContentWarningState
    {
        public bool Connected;
    }

    // not "ContentWarningArchipelago": that would hide the mod's namespace in here
    static class ContentWarningGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ContentWarning.Adapter);
        const string Patch = "ContentWarningArchipelago.UI.APConnectionPanelUI:Awake postfix After";
        const string Typed = "archipelago.gg:38281 Old old";

        /// <summary>The mod's settings file, as BepInEx keeps it in the profile.</summary>
        static string ConfigPath { get { return Path.Combine(AppContext.BaseDirectory, "content-warning", "automagic.cw-archipelago.cfg"); } }

        public static void Run()
        {
            Section("content-warning: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's panel", new[] { Patch }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's game: the same, every player's game connects", new[] { Patch }, run.Patched);

            Section("content-warning: connecting when the mod's panel is there");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "APConnectionPanelUI.Awake()", $"PopulateFromConfig(ws://127.0.0.1:{proxy.Port}, Mag, secret)", $"Connect(ws://127.0.0.1, {proxy.Port}, secret, Mag)" };
                var used = $"ws://127.0.0.1:{proxy.Port} Mag secret";

                Mod();
                run = Start(proxy.Port);
                Same("it does what the connect button does at once, to the proxy over ws, and the panel shows it", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("the settings hold what the button connects with", used, Settings());
                var saved = File.ReadAllText(ConfigPath);
                Check("and are saved, as if typed into the panel", saved.Contains("Address = ws://127.0.0.1") && saved.Contains("Port = " + proxy.Port) && saved.Contains("Slot = Mag"), saved);

                Mod();
                Start(proxy.Port, role: "join");
                Same("a player who joins connects the same way", connect, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port);
                Same("already connected: nothing", new[] { "APConnectionPanelUI.Awake()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the settings stay as they were", Typed, Settings());

                Mod(connecting: true);
                Start(proxy.Port);
                Same("still connecting: nothing either", new[] { "APConnectionPanelUI.Awake()" }, World.Calls);

                Mod();
                Start(proxy.Port);
                Menu();
                Same("back in the main menu and not connected: connected again", connect.Concat(connect).ToArray(), World.Calls);
                World.Static<ContentWarningState>.Value.Connected = true;
                Menu();
                Same("back in the main menu with the connection still up: nothing",
                    connect.Concat(connect).Concat(new[] { "APConnectionPanelUI.Awake()" }).ToArray(), World.Calls);

                Mod(up: false);
                Start(proxy.Port);
                UnityPlayer.Play(1);
                Same("it waits until the mod made its client", new[] { "APConnectionPanelUI.Awake()" }, World.Calls);
                Plugin.connection = new ArchipelagoClient();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Mod(up: false);
                run = Start(proxy.Port);
                UnityPlayer.Play(25);
                Same("without the mod's client: nothing", new[] { "APConnectionPanelUI.Awake()" }, World.Calls);
                Check("and it does not wait forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(up: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var gone = Menu();
                UnityEngine.Object.Destroy(gone.gameObject);
                Plugin.connection = new ArchipelagoClient();
                UnityPlayer.Play(0.5f);
                Same("the menu left meanwhile: it connects without the panel", new[] { connect[0], connect[2] }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "Plugin.Connect";
                Menu();
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Plugin.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort());
            Same("Kastrel not running: nothing", new[] { "APConnectionPanelUI.Awake()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Same("with the settings as they were", Typed, Settings());
            Plugin.connection = null;
        }

        /// <summary>The game is started through Kastrel, and the mod builds its panel in the main menu.</summary>
        static AdapterRun Start(int port, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role));
            Menu();
            return run;
        }

        /// <summary>The main menu opened three seconds ago: the mod adds its panel to it.</summary>
        static APConnectionPanelUI Menu()
        {
            var panel = new GameObject("AP_ConnectionPanel").AddComponent<APConnectionPanelUI>();
            World.Unity(panel, "Awake");
            return panel;
        }

        /// <summary>The mod after its Awake and, with <paramref name="up"/>, its Start, with settings a player typed earlier.</summary>
        static void Mod(bool connected = false, bool connecting = false, bool up = true)
        {
            World.Static<ContentWarningState>.Value = new ContentWarningState { Connected = connected };
            Plugin.connection = up ? new ArchipelagoClient() : null;
            typeof(Plugin).GetProperty(nameof(Plugin.isConnecting)).SetValue(null, connecting);
            if (File.Exists(ConfigPath)) File.Delete(ConfigPath);
            var config = new APConfig(new ConfigFile(ConfigPath, false));
            config.slot.Value = "Old";
            config.password.Value = "old";
            typeof(Plugin).GetProperty(nameof(Plugin.APConfig)).SetValue(null, config);
        }

        /// <summary>The settings the way the panel shows them: "address:port slot password".</summary>
        static string Settings()
        {
            var c = Plugin.APConfig;
            return c.address.Value + ":" + c.port.Value + " " + c.slot.Value + " " + c.password.Value;
        }
    }
}
