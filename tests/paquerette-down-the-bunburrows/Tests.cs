// The Paquerette Down the Bunburrows adapter (Bunject Archipelago), started like in the game: when
// the mod's page in the Bunject window is drawn on the title screen, it fills in the page and does
// what its Connect button does, once per game start.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Bunject.Archipelago;
using Bunject.Archipelago.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class PaqueretteDownTheBunburrows
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Bunject_Archipelago.Adapter);
        const string Draw = "DrawMenuOptions()";

        public static void Run()
        {
            Section("paquerette-down-the-bunburrows: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's page", new[] { "Bunject.Archipelago.UI.ArchipelagoMenu:DrawMenuOptions postfix Drawn" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects", 1, run.Patched.Count());

            Section("paquerette-down-the-bunburrows: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var connect = new[] { Draw, Draw, Draw, "OnConnect()" };

                Mod(connected: false);
                var menu = Menu();
                run = Start(proxy.Port, menu, 0.5f);
                Same("nothing in the first moment, so the title screen can finish", new[] { Draw, Draw, Draw }, World.Calls);
                Same("the page keeps its fields meanwhile", null, menu.Uri);
                UnityPlayer.Play(1);
                Same("then it does what the Connect button does, once", connect, World.Calls);
                Same("with the proxy's address over ws, which the mod hands on as it is", "ws://127.0.0.1:" + proxy.Port, menu.Uri);
                Same("the slot", "Mag", menu.SlotName);
                Same("the password", "secret", menu.Password);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Draws(menu);
                UnityPlayer.Play(3);
                Same("back on the title screen after quitting to the main menu: the player stays there",
                    connect.Concat(new[] { Draw, Draw, Draw }).ToArray(), World.Calls);

                Mod(connected: true);
                menu = Menu();
                run = Start(proxy.Port, menu, 3);
                Same("already connected: nothing", new[] { Draw, Draw, Draw }, World.Calls);
                Same("the page keeps its fields", null, menu.Uri);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Instance(null);
                menu = Menu();
                Start(proxy.Port, menu, 5);
                Same("it waits until the mod is up", new[] { Draw, Draw, Draw }, World.Calls);
                Mod(connected: false);
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Instance(null);
                run = Start(proxy.Port, Menu(), 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(connected: false);
                run = Start(proxy.Port, Menu(), 0);
                World.Broken = "OnConnect";
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: OnConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(connected: false);
            var page = Menu();
            var stopped = Start(World.ClosedPort(), page, 3);
            Same("Kastrel not running: nothing", new[] { Draw, Draw, Draw }, World.Calls);
            Same("the page keeps its fields", null, page.Uri);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
        }

        /// <summary>The game is started through Kastrel and the page is drawn; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, ArchipelagoMenu menu, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Draws(menu);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>IMGUI draws the page several times in a frame (layout, repaint).</summary>
        static void Draws(ArchipelagoMenu menu)
        {
            menu.DrawMenuOptions();
            menu.DrawMenuOptions();
            menu.DrawMenuOptions();
        }

        /// <summary>The page as the mod's Awake makes it: its Connect button starts the mod's TryConnect.</summary>
        static ArchipelagoMenu Menu()
        {
            return new ArchipelagoMenu(() =>
            {
                World.Use("OnConnect");
                World.Log("OnConnect");
            });
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static void Mod(bool connected)
        {
            var mod = (ArchipelagoPlugin)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoPlugin));
            mod.ArchipelagoClient = connected ? new Bunject.Archipelago.Archipelago.ArchipelagoClient() : null;
            Instance(mod);
        }

        static void Instance(ArchipelagoPlugin mod)
        {
            typeof(ArchipelagoPlugin).GetProperty(nameof(ArchipelagoPlugin.Instance)).SetValue(null, mod);
        }
    }
}
