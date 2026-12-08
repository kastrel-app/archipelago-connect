// The Valheim adapter, started like in the game: when the mod's window sees the main menu, it
// fills the window's fields with the data from Kastrel and does what its connect button does.
using System;
using System.Linq;
using System.Reflection;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "Valheim": that would hide the adapter's namespace Kastrel.Connect.Valheim in here
    static class ValheimGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Valheim.Adapter);
        static AdapterRun last;

        public static void Run()
        {
            Section("valheim: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's window", new[] { "ArchipelagoUI:Update postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's world: the same, every player connects", new[] { "ArchipelagoUI:Update postfix After" }, run.Patched);

            Section("valheim: connecting from the main menu");
            using (var proxy = new Proxy())
            {
                var connect = new[]
                {
                    $"SaveInputs(True, ws://127.0.0.1, {proxy.Port}, Mag, secret)",
                    $"StartConnect(ws://127.0.0.1, {proxy.Port}, Mag, secret)",
                };

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var ui = Window();
                Frame(ui);
                UnityPlayer.Play(3);
                Same("before the main menu: nothing", new string[0], World.Calls);
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                UnityPlayer.Play(0.5f);
                Same("nothing in the first moment, so the menu can finish loading", new string[0], World.Calls);
                UnityPlayer.Play(1);
                Same("then it fills the window and does what the connect button does, to the proxy over ws", connect, World.Calls);
                Same("the window shows the address", "ws://127.0.0.1", Get(ui, "_host"));
                Same("the port", proxy.Port, Get(ui, "_port"));
                Same("the slot", "Mag", Get(ui, "_slot"));
                Same("the password", "secret", Get(ui, "_password"));
                Same("and Randomized? is on, or the mod sends no checks", true, Get(ui, "_randomized"));
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Frame(ui);
                Frame(ui);
                UnityPlayer.Play(3);
                Same("while the menu stays open: only once", connect, World.Calls);

                Set(ui, "_inMainMenu", false);
                Frame(ui);
                Set(ui, "_status", "Archipelago connection lost. Reconnect to send checks.");
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                UnityPlayer.Play(3);
                Same("back in the main menu after the connection was lost: connected again", connect.Concat(connect).ToArray(), World.Calls);

                ui = Window();
                Set(ui, "_status", "Connected");
                Start(ui, proxy.Port, 3);
                Same("already connected: nothing", new string[0], World.Calls);
                Same("the window keeps what was typed", "typed by hand", Get(ui, "_host"));
                Check("and it says so", last.Log.Contains("Info: The mod is connected already."), string.Join(" | ", last.Log));

                ui = Window();
                Set(ui, "_connecting", true);
                Start(ui, proxy.Port, 3);
                Same("still connecting: nothing either", new string[0], World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                ui = Window();
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                UnityPlayer.Play(3);
                Same("a player who joins someone's world connects too", connect, World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Window();
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                Set(ui, "_inMainMenu", false);
                UnityPlayer.Play(5);
                Same("the menu left at once: it waits for it", new string[0], World.Calls);
                Set(ui, "_inMainMenu", true);
                UnityPlayer.Play(0.5f);
                Same("and connects when it is back", connect, World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Window();
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                Set(ui, "_inMainMenu", false);
                UnityPlayer.Play(25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing is done", new string[0], World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Window();
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                UnityEngine.Object.Destroy(ui);
                UnityPlayer.Play(25);
                Same("a window that was destroyed counts as not there", new string[0], World.Calls);

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoUI.StartConnect";
                ui = Window();
                Set(ui, "_inMainMenu", true);
                Frame(ui);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoUI.StartConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = Start(Window(), World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Same("the window keeps what was typed", "typed by hand", Get(stopped, "_host"));
            Same("and Randomized? as it was", false, Get(stopped, "_randomized"));
            Check("and the player is told to connect by hand", last.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", last.Log));
        }

        /// <summary>A game started through Kastrel; the mod's window sees the main menu, then <paramref name="seconds"/> pass.</summary>
        static ArchipelagoUI Start(ArchipelagoUI ui, int port, float seconds)
        {
            last = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Set(ui, "_inMainMenu", true);
            Frame(ui);
            UnityPlayer.Play(seconds);
            return ui;
        }

        /// <summary>The mod's window as its Init filled it from the settings.</summary>
        static ArchipelagoUI Window()
        {
            var ui = new ArchipelagoUI();
            Set(ui, "_host", "typed by hand");
            Set(ui, "_port", 38281);
            Set(ui, "_slot", "Player");
            Set(ui, "_password", "");
            Set(ui, "_status", "Not connected");
            return ui;
        }

        /// <summary>One frame: Unity calls the window's Update, after which the adapter's postfix runs.</summary>
        static void Frame(ArchipelagoUI ui)
        {
            World.Unity(ui, "Update");
        }

        static FieldInfo Field(string name)
        {
            return typeof(ArchipelagoUI).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException("ArchipelagoUI." + name);
        }

        static void Set(ArchipelagoUI ui, string field, object value)
        {
            Field(field).SetValue(ui, value);
        }

        static object Get(ArchipelagoUI ui, string field)
        {
            return Field(field).GetValue(ui);
        }
    }
}
