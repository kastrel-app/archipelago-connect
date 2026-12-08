// The Risk of Rain 2 adapter, started like in the game: when the mod has built its connect panel
// in the lobby, it does what the panel's "Connect To AP" button does.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.RiskOfRain2;
using Archipelago.RiskOfRain2.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Riskofrain2
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.RiskOfRain2.Adapter);

        /// <summary>The client library's socket, as far as the adapter looks at it.</summary>
        sealed class Socket : IArchipelagoSocketHelper
        {
            public bool Connected { get; set; }
        }

        public static void Run()
        {
            Section("riskofrain2: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's game: nothing either, the host connects", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Joining another player's game")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("the host's game: the mod's connect button being built",
                new[] { "Archipelago.RiskOfRain2.UI.ArchipelagoConnectButtonController:CreateButton postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            Section("riskofrain2: connecting from the lobby");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "CreateButton()", $"OnClick_ConnectToArchipelagoWithButton(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };
                var nothing = new[] { "CreateButton()" };

                Mod();
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the lobby can finish loading", nothing, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod(Session(connected: true));
                run = Start(proxy.Port, 3);
                Same("already connected: nothing, the button would disconnect", nothing, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the panel keeps what was typed", "typed by hand", ArchipelagoPlugin.apServerUri);

                Mod(Session(connected: false));
                Start(proxy.Port, 3);
                Same("a session that was closed is not a connection", connect, World.Calls);

                var mod = Mod();
                mod.AP.reconnecting = true;
                run = Start(proxy.Port, 5);
                Same("while the mod tries to get a lost connection back: nothing", nothing, World.Calls);
                mod.AP.session = Session(connected: true);
                mod.AP.reconnecting = false;
                UnityPlayer.Play(0.5f);
                Same("it got it back: nothing left to do", nothing, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                mod = Mod();
                mod.AP.reconnecting = true;
                Start(proxy.Port, 5);
                mod.AP.reconnecting = false;
                UnityPlayer.Play(0.5f);
                Same("it gave up: connected from here", connect, World.Calls);

                Mod();
                Start(proxy.Port, 3);
                Lobby();
                UnityPlayer.Play(3);
                Same("the next lobby after a run, which the mod disconnects on purpose: connected again",
                    connect.Concat(connect).ToArray(), World.Calls);

                Instance(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", nothing, World.Calls);
                Mod();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Instance(null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game (NullReferenceException: target is null). Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityEngine.Object.Destroy(Lobby().ConnectPanel);
                UnityPlayer.Play(25);
                Same("a lobby that was left right away: nothing", nothing, World.Calls);
                Check("and it stops waiting for it", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoPlugin.OnClick_ConnectToArchipelagoWithButton";
                Lobby();
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoPlugin.OnClick_ConnectToArchipelagoWithButton is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "CreateButton()" }, World.Calls);
            Same("the panel keeps what was typed", "typed by hand", ArchipelagoPlugin.apServerUri);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
        }

        /// <summary>The host's game is started through Kastrel and a lobby opens; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Lobby();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>What the mod does when a lobby opens for its host or in single player: the button, then the panel is noted.</summary>
        static ArchipelagoConnectButtonController Lobby()
        {
            var controller = new ArchipelagoConnectButtonController();
            World.Unity(controller, "CreateButton");
            controller.ConnectPanel = new UnityEngine.GameObject("Panel");
            return controller;
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static ArchipelagoPlugin Mod(ArchipelagoSession session = null)
        {
            var mod = (ArchipelagoPlugin)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoPlugin));
            mod.AP = new ArchipelagoClient { session = session };
            ArchipelagoPlugin.apServerUri = "typed by hand";
            ArchipelagoPlugin.apServerPort = 38281;
            ArchipelagoPlugin.apSlotName = "";
            ArchipelagoPlugin.apPassword = "";
            Instance(mod);
            return mod;
        }

        static void Instance(ArchipelagoPlugin mod)
        {
            typeof(ArchipelagoPlugin).GetProperty(nameof(ArchipelagoPlugin.Instance)).SetValue(null, mod);
        }

        static ArchipelagoSession Session(bool connected)
        {
            var session = new ArchipelagoSession();
            typeof(ArchipelagoSession).GetProperty(nameof(ArchipelagoSession.Socket)).SetValue(session, new Socket { Connected = connected });
            return session;
        }
    }
}
