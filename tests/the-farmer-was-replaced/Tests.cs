// The The Farmer Was Replaced adapter, started like in the game: after a save is loaded, it does
// what the Submit button of the mod's settings window does.
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using com.seadoggie.TFWRArchipelago;
using com.seadoggie.TFWRArchipelago.Service;
using com.seadoggie.TFWRArchipelago.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class TheFarmerWasReplaced
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.TFWR.Adapter);
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Run()
        {
            Section("the-farmer-was-replaced: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[]
            {
                "com.seadoggie.TFWRArchipelago.Service.GameService:Load postfix Loaded",
                "com.seadoggie.TFWRArchipelago.UI.ArchipelagoSettingsGUI:OnGUI postfix Tick",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the save loading and the settings window", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a single player game: the role does not matter", patched, run.Patched);

            Section("the-farmer-was-replaced: connecting after a save is loaded");
            using (var proxy = new Proxy())
            {
                var load = "GameService.Load(Save0)";
                var connect = $"SaveChanges(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)";

                Mod(enabled: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var gui = Window("None");
                World.Unity(gui, "OnGUI");
                UnityPlayer.Play(3);
                Same("on the title screen, before any save: nothing, the mod would drop it at the load", new string[0], World.Calls);

                Load(gui, 1);
                Same("nothing in the first moment, so the save can finish loading", new[] { load }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the Submit button does, to the proxy over ws", new[] { load, connect }, World.Calls);
                Same("and the window shows it connecting", "Connecting", State(gui));
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                World.Unity(gui, "OnGUI");
                UnityPlayer.Play(3);
                Same("only once per load", new[] { load, connect }, World.Calls);

                State(gui, "Disconnected");
                Load(gui, 3);
                Same("the next load, which the mod disconnects on purpose: connected again", new[] { load, connect, load, connect }, World.Calls);

                run = Start(proxy.Port, "Connected", 3);
                Same("already connected: nothing", new[] { load }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Start(proxy.Port, "Connecting", 3);
                Same("still connecting: nothing either", new[] { load }, World.Calls);

                Start(proxy.Port, "ConnectionFailed", 3);
                Same("after a failed attempt it tries again", new[] { load, connect }, World.Calls);

                run = Start(proxy.Port, "None", 3, role: "join");
                Same("every player's game connects, whatever the role", new[] { load, connect }, World.Calls);

                Mod(enabled: false);
                run = Start(proxy.Port, "None", 3);
                Same("a save without Archipelago: nothing", new[] { load }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: This save is not an Archipelago save. Nothing to connect."), string.Join(" | ", run.Log));

                Mod(enabled: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                gui = Window("None");
                Load(gui, 0.5f);
                Load(gui, 3);
                Same("two loads close together (a new save): one connection, after the second",
                    new[] { load, load, connect }, World.Calls);
                Check("and the first says why it left it", run.Log.Contains("Info: Another save was loaded meanwhile. Connecting after that one."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                gui = Window("None");
                Load(gui, 0);
                UnityEngine.Object.Destroy(gui);
                UnityPlayer.Play(25);
                Same("a settings window that was destroyed: nothing", new[] { load }, World.Calls);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoSettingsGUI.SaveChanges";
                Load(Window("None"), 3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoSettingsGUI.SaveChanges is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = Start(World.ClosedPort(), "None", 3);
            Same("Kastrel not running: nothing", new[] { "GameService.Load(Save0)" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
        }

        /// <summary>The game is started through Kastrel and a save is loaded; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, string state, float seconds, string role = "host")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port, role));
            Load(Window(state), seconds);
            return run;
        }

        /// <summary>The mod loads a save (on a worker thread in the game), the settings window draws, then time passes.</summary>
        static void Load(ArchipelagoSettingsGUI gui, float seconds)
        {
            new GameService().Load("Save0");
            World.Unity(gui, "OnGUI");
            UnityPlayer.Play(seconds);
        }

        /// <summary>The mod's settings window, with what the player typed by hand.</summary>
        static ArchipelagoSettingsGUI Window(string state)
        {
            var gui = new ArchipelagoSettingsGUI();
            typeof(ArchipelagoSettingsGUI).GetField("_archUrl", Fields).SetValue(gui, "archipelago.gg");
            typeof(ArchipelagoSettingsGUI).GetField("_archPort", Fields).SetValue(gui, "1234");
            State(gui, state);
            return gui;
        }

        static string State(ArchipelagoSettingsGUI gui)
        {
            return typeof(ArchipelagoSettingsGUI).GetField("_state", Fields).GetValue(gui).ToString();
        }

        static void State(ArchipelagoSettingsGUI gui, string state)
        {
            var field = typeof(ArchipelagoSettingsGUI).GetField("_state", Fields);
            field.SetValue(gui, Enum.Parse(field.FieldType, state));
        }

        /// <summary>The mod as BepInEx made it, with or without an Archipelago save loaded.</summary>
        static void Mod(bool enabled)
        {
            var mod = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
            mod.Enabled = enabled;
            Instance(mod);
        }

        static void Instance(Plugin mod)
        {
            typeof(Plugin).GetProperty(nameof(Plugin.Instance)).SetValue(null, mod);
        }
    }
}
