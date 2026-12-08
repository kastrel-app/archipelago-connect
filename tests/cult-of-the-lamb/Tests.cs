// The Cult of the Lamb adapter, started like in the game: once a save is loaded, it does what the
// connect button of the mod's panel does, and again after every return to the main menu.
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Archipelago.CultOfTheLamb;
using Archipelago.CultOfTheLamb.Patches;
using Archipelago.CultOfTheLamb.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "CultOfTheLamb": that is the adapter's namespace and part of the mod's
    static class CultGame
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        const string Menu = "MenuDisconnectPatch.Postfix()";
        static readonly Type Adapter = typeof(Kastrel.Connect.CultOfTheLamb.Adapter);

        public static void Run()
        {
            Section("cult-of-the-lamb: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Same("and nothing waits", 0, UnityPlayer.Coroutines);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("every game connects, whatever the role: the mod's callback for the main menu",
                new[] { "Archipelago.CultOfTheLamb.Patches.MenuDisconnectPatch:Postfix postfix Wait" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("cult-of-the-lamb: connecting once a save is loaded");
            using (var proxy = new Proxy())
            {
                var connect = $"Connect(ws://127.0.0.1, {proxy.Port}, Mag, secret)";

                Mod();
                run = Start(proxy.Port);
                UnityPlayer.Play(600);
                Same("nothing in the main menu, however long the player stays there", new[] { Menu }, World.Calls);
                Save(true);
                UnityPlayer.Play(1.5f);
                Same("nothing right after loading a save, so the scene can finish loading", new[] { Menu }, World.Calls);
                UnityPlayer.Play(1.5f);
                Same("then it does what the connect button does, to the proxy over ws", new[] { Menu, connect }, World.Calls);
                Same("the panel shows the server, with ws and without the port", "ws://127.0.0.1", Typed("server"));
                Same("the port, as the panel's text", proxy.Port.ToString(), Typed("port"));
                Same("the slot", "Mag", Typed("slot"));
                Same("the password", "secret", Typed("password"));
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                UnityPlayer.Play(60);
                Same("once for a loaded save", new[] { Menu, connect }, World.Calls);
                Same("and nothing waits any more", 0, UnityPlayer.Coroutines);

                World.Static<CultState>.Value.Connected = true;
                MainMenu();
                Same("back in the main menu the mod closes its session", false, World.Static<CultState>.Value.Connected);
                UnityPlayer.Play(30);
                Save(true);
                UnityPlayer.Play(3);
                Same("with the next save it is connected again", new[] { Menu, connect, Menu, connect }, World.Calls);

                Mod();
                run = Start(proxy.Port);
                MainMenu();
                Save(true);
                UnityPlayer.Play(3);
                Same("the main menu opened twice: still one connection", new[] { Menu, Menu, connect }, World.Calls);

                Mod();
                run = Start(proxy.Port);
                Save(true);
                UnityPlayer.Play(1);
                Save(false);
                UnityPlayer.Play(5);
                Save(true);
                UnityPlayer.Play(1.5f);
                Same("a save that was only there for a moment does not count", new[] { Menu }, World.Calls);
                UnityPlayer.Play(1.5f);
                Same("the next one does", new[] { Menu, connect }, World.Calls);

                Mod();
                run = Start(proxy.Port);
                Save(true);
                World.Static<CultState>.Value.Connected = true;
                UnityPlayer.Play(3);
                Same("already connected: nothing", new[] { Menu }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the panel keeps what was typed", "typed by hand", Typed("server"));

                Mod(connecting: true);
                run = Start(proxy.Port);
                Save(true);
                UnityPlayer.Play(3);
                Same("still connecting: nothing either", new[] { Menu }, World.Calls);

                Instance(null);
                run = Start(proxy.Port);
                Save(true);
                UnityPlayer.Play(30);
                Same("it waits until the mod is up", new[] { Menu }, World.Calls);
                Mod();
                UnityPlayer.Play(3);
                Same("and connects then", new[] { Menu, connect }, World.Calls);

                Mod();
                Set(ArchipelagoPlugin.Instance, "AP", null);
                run = Start(proxy.Port);
                Save(true);
                UnityPlayer.Play(30);
                Same("a mod that failed to start has no client: nothing", new[] { Menu }, World.Calls);

                Mod();
                run = Start(proxy.Port);
                World.Broken = "SaveSlot.IsLoaded";
                Save(true);
                UnityPlayer.Play(30);
                Same("the mod failing to say whether a save is loaded: it keeps waiting", new[] { Menu }, World.Calls);
                World.Broken = null;
                UnityPlayer.Play(3);
                Same("and connects when it can tell", new[] { Menu, connect }, World.Calls);

                Mod();
                run = Start(proxy.Port);
                World.Broken = "ArchipelagoConsoleCommand.Connect";
                Save(true);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoConsoleCommand.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                World.Broken = null;
                MainMenu();
                Save(true);
                UnityPlayer.Play(3);
                Same("after the next main menu it tries again", new[] { Menu, Menu, connect }, World.Calls);
            }

            Mod();
            var stopped = Start(World.ClosedPort());
            Save(true);
            UnityPlayer.Play(3);
            Same("Kastrel not running: nothing", new[] { Menu }, World.Calls);
            Same("the panel keeps what was typed", "typed by hand", Typed("server"));
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
            Save(false);
        }

        /// <summary>The game is started through Kastrel and its main menu opens.</summary>
        static AdapterRun Start(int port)
        {
            Save(false);
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            MainMenu();
            return run;
        }

        /// <summary>The main menu opens, which unloads any save: the game calls the mod's postfix.</summary>
        static void MainMenu()
        {
            Save(false);
            typeof(MenuDisconnectPatch).GetMethod("Postfix", Members).Invoke(null, null);
        }

        /// <summary>The player loads a save, or the game unloads it.</summary>
        static void Save(bool loaded)
        {
            World.Static<CultState>.Value.Loaded = loaded;
        }

        /// <summary>
        /// The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do
        /// not run), not connected, with its client and its panel as the player left it.
        /// </summary>
        static void Mod(bool connecting = false)
        {
            var mod = (ArchipelagoPlugin)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoPlugin));
            var client = new ArchipelagoClient();
            Set(client, "Connecting", connecting);
            var panel = new ArchipelagoConnectPanel();
            Set(panel, "server", "typed by hand");
            Set(panel, "port", "38281");
            Set(panel, "slot", "");
            Set(panel, "password", "");
            Set(mod, "AP", client);
            Set(mod, "connectPanel", panel);
            Instance(mod);
            World.Static<CultState>.Value.Connected = false;
        }

        static void Instance(ArchipelagoPlugin mod)
        {
            typeof(ArchipelagoPlugin).GetProperty(nameof(ArchipelagoPlugin.Instance), Members).SetValue(null, mod);
        }

        /// <summary>What a field of the mod's panel holds.</summary>
        static string Typed(string field)
        {
            var panel = typeof(ArchipelagoPlugin).GetField("connectPanel", Members).GetValue(ArchipelagoPlugin.Instance);
            return (string)typeof(ArchipelagoConnectPanel).GetField(field, Members).GetValue(panel);
        }

        static void Set(object target, string member, object value)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Members);
            if (property != null) property.SetValue(target, value);
            else type.GetField(member, Members).SetValue(target, value);
        }
    }
}
