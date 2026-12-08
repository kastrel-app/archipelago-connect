// The Schedule I adapter (Narcopelago), started like in the game: when the main menu has loaded,
// it does what the Connect button of the mod's panel there does.
using System;
using System.Linq;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Helpers;
using Narcopelago;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class ScheduleI
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ScheduleI.Adapter);

        /// <summary>The client library's socket, as far as the adapter looks at it.</summary>
        sealed class Socket : IArchipelagoSocketHelper
        {
            public bool Connected { get; set; }
        }

        public static void Run()
        {
            Section("schedule-i: the game starts");
            var run = new MelonRun(Adapter, null, new Core());
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Contains("Msg: Not started by Kastrel with Archipelago on. Nothing to do."), string.Join(" | ", run.Log));

            run = new MelonRun(Adapter, AdapterRun.Connection(5000, role: "join"), new Core());
            Same("every player connects, also one who joins: the mod's scene callback", new[] { "Narcopelago.Core:OnSceneWasLoaded postfix AfterScene" }, run.Patched);

            run = new MelonRun(Adapter, AdapterRun.Connection(5000), new Core());
            Same("and the host's", new[] { "Narcopelago.Core:OnSceneWasLoaded postfix AfterScene" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Msg: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("schedule-i: connecting from the main menu");
            using (var proxy = new Proxy())
            {
                var menu = "Core.OnSceneWasLoaded(Menu)";
                var connect = new[] { menu, $"HandleConnect(ws://127.0.0.1, {proxy.Port}, Mag, secret)" };

                Session(null);
                run = Start(proxy.Port);
                run.Scene("Menu");
                run.Play(1);
                Same("nothing in the first moment, so the menu can finish loading", new[] { menu }, World.Calls);
                run.Play(1);
                Same("then what the panel's Connect button calls, to the proxy over ws", connect, World.Calls);
                Check("and it says so", run.Log.Contains("Msg: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                World.Calls.Clear();
                run.Scene("Main");
                run.Play(3);
                Same("other scenes: nothing", new[] { "Core.OnSceneWasLoaded(Main)" }, World.Calls);

                Session(true);
                run = Start(proxy.Port);
                run.Scene("Menu");
                run.Play(3);
                Same("already connected: nothing", new[] { menu }, World.Calls);
                Check("and it says so", run.Log.Contains("Msg: The mod is connected already."), string.Join(" | ", run.Log));

                Session(false);
                run = Start(proxy.Port);
                run.Scene("Menu");
                run.Play(3);
                Same("the connection dropped in a game and the mod went back to the menu: connected again", connect, World.Calls);

                Session(null);
                run = Start(proxy.Port);
                run.Scene("Menu");
                run.Play(3);
                World.Calls.Clear();
                run.Scene("Menu");
                run.Play(3);
                Same("still connecting: nothing", new[] { menu }, World.Calls);
                Check("and it says so", run.Log.Contains("Msg: The mod is still connecting."), string.Join(" | ", run.Log));
                run.Play(15);
                World.Calls.Clear();
                run.Scene("Menu");
                run.Play(3);
                Same("once that attempt is over without a session, the next menu tries again", connect, World.Calls);

                run = Start(proxy.Port);
                run.Scene("Menu");
                run.Play(0.5);
                run.Scene("Menu");
                run.Play(3);
                Same("the menu twice in a row: one call", new[] { menu, menu, connect[1] }, World.Calls);

                // the mod's own start has not made its settings yet
                run = new MelonRun(Adapter, AdapterRun.Connection(proxy.Port));
                Settings(null);
                new Core().OnSceneWasLoaded(1, "Menu");
                run.Play(5);
                Same("it waits until the mod is up", new[] { menu }, World.Calls);
                NarcopelagoConfig.Initalize();
                run.Play(0.5);
                Same("and connects then", connect, World.Calls);

                Settings(null);
                run = new MelonRun(Adapter, AdapterRun.Connection(proxy.Port));
                new Core().OnSceneWasLoaded(1, "Menu");
                run.Play(25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing is called", new[] { menu }, World.Calls);

                run = Start(proxy.Port);
                World.Broken = "ConnectionHandler.HandleConnect";
                run.Scene("Menu");
                run.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ConnectionHandler.HandleConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = Start(World.ClosedPort());
            stopped.Scene("Menu");
            stopped.Play(3);
            Same("Kastrel not running: nothing", new[] { "Core.OnSceneWasLoaded(Menu)" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            MelonRun.Stop();
        }

        /// <summary>A game started through Kastrel, with the mod's melon started before the adapter.</summary>
        static MelonRun Start(int port)
        {
            return new MelonRun(Adapter, AdapterRun.Connection(port), new Core());
        }

        /// <summary>The session the mod keeps: none, or one whose socket is open or closed.</summary>
        static void Session(bool? connected)
        {
            ArchipelagoSession session = null;
            if (connected != null)
            {
                session = new ArchipelagoSession();
                typeof(ArchipelagoSession).GetProperty(nameof(ArchipelagoSession.Socket)).SetValue(session, new Socket { Connected = connected.Value });
            }
            typeof(Narcopelago.ConnectionHandler).GetProperty(nameof(Narcopelago.ConnectionHandler.CurrentSession)).SetValue(null, session);
        }

        static void Settings(MelonLoader.MelonPreferences_Category category)
        {
            typeof(NarcopelagoConfig).GetProperty(nameof(NarcopelagoConfig.Category)).SetValue(null, category);
        }
    }
}
