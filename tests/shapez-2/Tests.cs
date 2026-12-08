// The shapez 2 adapter (2hapezipelago), started like in the game: the mod has tried its own
// connection in its Awake, then the adapter connects it with what Kastrel set, through the mod's
// settings, and puts the player's settings back.
using System;
using System.IO;
using System.Linq;
using Archipelago.MultiClient.Net;
using BepInEx.Configuration;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Shapez2
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Shapez2.Adapter);
        static string ConfigPath { get { return Path.Combine(AppContext.BaseDirectory, "shapez-2-test.cfg"); } }
        const string Typed = "Old,,,archipelago.gg:38281,,,pw;;;Other,,,localhost:38281,,,";

        public static void Run()
        {
            Section("shapez-2: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            UnityPlayer.Play(1);
            Same("not started by Kastrel: nothing", new string[0], World.Calls);
            Same("and nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            Section("shapez-2: connecting right after the mod's own try");
            using (var proxy = new Proxy())
            {
                var connect = new[] { $"Connect(Mag,,,ws://127.0.0.1:{proxy.Port},,,secret, 0)" };
                var file = Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Check("it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("at once it does what the mod does when the game starts, to the proxy over ws, with all three fields", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("the mod is connected, no warning", ConnectionHandler.Success != null && !run.Log.Any(l => l.StartsWith("Warning")), string.Join(" | ", run.Log));
                Same("the player's entries are back", Typed, ConfigHandler.ConnectionsList.Value);
                Same("and the active one", -1, ConfigHandler.ActiveSlot.Value);
                Same("the settings file was not written while the mod connected", file, World.Static<Shapez2Login>.Value.OnDisk);
                Same("nor after", file, File.ReadAllText(ConfigPath));
                Check("and saves on change again", ConfigHandler.ConnectionsList.ConfigFile.SaveOnConfigSet);
                Same("nothing is patched", new string[0], run.Patched);
                UnityPlayer.Play(5);
                Same("and it connects only once", connect, World.Calls);

                Mod();
                new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                Same("every game connects, the mod has no host or lobby: the role does not matter", connect, World.Calls);

                Mod(succeeds: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Same("the login fails", connect, World.Calls);
                Check("which the mod does not log, so the adapter does",
                    run.Log.Contains("Warning: The mod could not log in. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("the player's entries are back", Typed, ConfigHandler.ConnectionsList.Value);

                Mod(connected: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityPlayer.Play(3);
                Same("the player's own entry connected already: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(up: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityPlayer.Play(5);
                Same("it waits until the mod made its settings", new string[0], World.Calls);
                Mod(keepCalls: true);
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Mod(up: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityPlayer.Play(25);
                Same("not forever", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(up: false);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ConnectionHandler.Connect";
                file = Mod(keepCalls: true);
                UnityPlayer.Play(1);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ConnectionHandler.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and the player's entries are back", Typed, ConfigHandler.ConnectionsList.Value);
                Same("the active one too", -1, ConfigHandler.ActiveSlot.Value);
                Same("the file was not written while the mod connected", file, World.Static<Shapez2Login>.Value.OnDisk);
                Same("and is as it was", file, File.ReadAllText(ConfigPath));
            }

            Mod();
            var stopped = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            UnityPlayer.Play(3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Same("the settings stay as they were", Typed, ConfigHandler.ConnectionsList.Value);
        }

        /// <summary>
        /// The mod after its Awake: its settings with what a player typed earlier (none with
        /// <paramref name="up"/> false), and its own try at connecting done. Returns the settings file.
        /// </summary>
        static string Mod(bool connected = false, bool succeeds = true, bool up = true, bool keepCalls = false)
        {
            World.Static<Shapez2Login>.Value = new Shapez2Login { Succeeds = succeeds };
            ConnectionHandler.Success = connected ? new LoginSuccessful() : null;
            if (!keepCalls) World.Calls.Clear();
            ConfigHandler.ConnectionsList = null;
            ConfigHandler.ActiveSlot = null;
            if (File.Exists(ConfigPath)) File.Delete(ConfigPath);
            if (!up) return null;
            var config = new ConfigFile(ConfigPath, false);
            ConfigHandler.ConnectionsList = config.Bind("General", "ConnectionList", "", "");
            ConfigHandler.ActiveSlot = config.Bind("General", "ActiveSlot", -1, "");
            ConfigHandler.ConnectionsList.Value = Typed;
            ConfigHandler.ActiveSlot.Value = -1;
            return File.ReadAllText(ConfigPath);
        }
    }
}
