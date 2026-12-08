// The Enter the Gungeon adapter (ArchipelaGun), started like in the game: when the player picks up
// the Archipelagun at the start of a run, it does what the connect command in the Archipelagun's
// menu does.
using System;
using System.Linq;
using System.Reflection;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Helpers;
using ArchiGungeon;
using ArchiGungeon.ArchipelagoServer;
using ArchiGungeon.GungeonEventHandlers;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "EnterTheGungeon": that is the adapter's own namespace
    static class Gungeon
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.EnterTheGungeon.Adapter);
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>The client library's socket, as far as the adapter looks at it.</summary>
        sealed class Socket : IArchipelagoSocketHelper
        {
            public bool Connected { get; set; }
        }

        public static void Run()
        {
            Section("enter-the-gungeon: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            const string patched = "ArchiGungeon.GungeonEventHandlers.GungeonPlayerEventListener:OnArchipelagunPickup postfix After";
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: picking up the Archipelagun", new[] { patched }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a second player is in the same game, so the role does not matter", new[] { patched }, run.Patched);

            Section("enter-the-gungeon: connecting when the Archipelagun is picked up");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "OnArchipelagunPickup()", $"ArchipelagoConnect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)" };

                Mod(init: true, session: null);
                run = Start(proxy.Port, 0.5f);
                Same("nothing in the first moment, so the mod finishes its own pickup", new[] { "OnArchipelagunPickup()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect command does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod(init: true, session: null);
                new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                Pickup();
                UnityPlayer.Play(2);
                Same("with the join role just the same", connect, World.Calls);

                Mod(init: true, session: Session(connected: true));
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { "OnArchipelagunPickup()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                // the mod logs in synchronously; the library counts a socket that is still opening as connected
                Mod(init: true, session: Session(connected: true));
                Start(proxy.Port, 3);
                Same("still connecting: nothing either", new[] { "OnArchipelagunPickup()" }, World.Calls);

                Mod(init: true, session: Session(connected: false));
                Start(proxy.Port, 3);
                Same("a session whose socket was closed: connected again", connect, World.Calls);

                Mod(init: true, session: null);
                run = Start(proxy.Port, 3);
                SetSession(Session(connected: false));
                Pickup();
                UnityPlayer.Play(3);
                Same("the next run, after the server dropped the mod: connected again",
                    connect.Concat(connect).ToArray(), World.Calls);

                Mod(init: false, session: null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { "OnArchipelagunPickup()" }, World.Calls);
                SetInit(true);
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Mod(init: false, session: null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing was called", new[] { "OnArchipelagunPickup()" }, World.Calls);

                Mod(init: true, session: null);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "SessionHandler.ArchipelagoConnect";
                Pickup();
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: SessionHandler.ArchipelagoConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(init: true, session: null);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "OnArchipelagunPickup()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Mod(init: false, session: null);
        }

        /// <summary>The game is started through Kastrel and the player picks up the Archipelagun; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Pickup();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The Archipelagun's pickup, which calls the mod's handler through its OnPickup event.</summary>
        static void Pickup()
        {
            var m = typeof(GungeonPlayerEventListener).GetMethod("OnArchipelagunPickup", Statics);
            try { m.Invoke(null, null); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
        }

        static void Mod(bool init, ArchipelagoSession session)
        {
            SetInit(init);
            SetSession(session);
        }

        static void SetInit(bool init)
        {
            typeof(ArchipelaGunPlugin).GetField("isInit", Statics).SetValue(null, init);
        }

        static void SetSession(ArchipelagoSession session)
        {
            typeof(SessionHandler).GetProperty(nameof(SessionHandler.Session), Statics).SetValue(null, session);
        }

        static ArchipelagoSession Session(bool connected)
        {
            var session = new ArchipelagoSession();
            typeof(ArchipelagoSession).GetProperty(nameof(ArchipelagoSession.Socket)).SetValue(session, new Socket { Connected = connected });
            return session;
        }
    }
}
