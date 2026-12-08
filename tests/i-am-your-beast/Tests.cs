// The I Am Your Beast adapter, started like in the game: when the mod's connect window first draws
// on the start screen, it does what the window's connect button does.
using System;
using System.Linq;
using System.Reflection;
using IAmYourBeastArchipelago.Archipelago;
using IAmYourBeastArchipelago.Helpers;
using UnityEngine;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the Archipelago server answers to the mod's login in these tests.</summary>
    sealed class BeastServer
    {
        public bool Accepts;
    }

    // not "IAmYourBeast": that is the adapter's namespace
    static class IAmYourBeastGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.IAmYourBeast.Adapter);

        public static void Run()
        {
            Section("i-am-your-beast: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var window = new[] { "IAmYourBeastArchipelago.Helpers.UIHelpers:OnGUI postfix After" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's connect window", window, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a single player game: the role does not matter", window, run.Patched);

            Section("i-am-your-beast: connecting from the start screen");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "UIHelpers.OnGUI()", $"AttemptConnect(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };

                Server(accepts: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                UnityPlayer.Play(5);
                Same("nothing before the start screen shows the window", new string[0], World.Calls);

                var ui = Window();
                World.Unity(ui, "OnGUI");
                UnityPlayer.Play(0.5f);
                Same("nothing in the first moment, so the start screen can finish loading", new[] { "UIHelpers.OnGUI()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Same("the window shows the address", $"ws://127.0.0.1:{proxy.Port}", Field(ui, "host"));
                Same("the slot", "Mag", Field(ui, "slotName"));
                Same("the password", "secret", Field(ui, "password"));
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("without a warning when the mod connected", !run.Log.Any(l => l.StartsWith("Warning")), string.Join(" | ", run.Log));

                World.Unity(ui, "OnGUI");
                World.Unity(ui, "OnGUI");
                UnityPlayer.Play(3);
                Same("the window draws on, several times a frame: still one connect", connect.Concat(new[] { "UIHelpers.OnGUI()", "UIHelpers.OnGUI()" }).ToArray(), World.Calls);

                // the mod logs in on the spot, on the game's own thread: there is no "still connecting"
                Server(accepts: true, connected: true);
                run = Start(proxy.Port, 3, out ui);
                Same("already connected: nothing", new[] { "UIHelpers.OnGUI()" }, World.Calls);
                Same("the window keeps what was typed", "typed by hand", Field(ui, "host"));
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Server(accepts: false);
                run = Start(proxy.Port, 3, out ui);
                Same("the server turns the login down: the mod tried", connect, World.Calls);
                Check("and the player is sent to the window", run.Log.Contains("Warning: The mod could not connect. Its window says why. Connect there as usual."), string.Join(" | ", run.Log));

                Server(accepts: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                ui = Window();
                World.Unity(ui, "OnGUI");
                UnityEngine.Object.Destroy(ui.gameObject);
                UnityPlayer.Play(25);
                Same("a window that is gone again: nothing", new[] { "UIHelpers.OnGUI()" }, World.Calls);
                Check("and not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Server(accepts: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "UIHelpers.AttemptConnect";
                World.Unity(Window(), "OnGUI");
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: UIHelpers.AttemptConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Server(accepts: true);
            UIHelpers stopped;
            run = Start(World.ClosedPort(), 3, out stopped);
            Same("Kastrel not running: nothing", new[] { "UIHelpers.OnGUI()" }, World.Calls);
            Same("the window keeps what was typed", "typed by hand", Field(stopped, "host"));
            Check("and the player is told to connect by hand", run.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", run.Log));
            ArchipelagoManager.IsConnected = false;
        }

        /// <summary>The game is started through Kastrel and the start screen shows the window; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, out UIHelpers ui)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            ui = Window();
            World.Unity(ui, "OnGUI");
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod's connect window as it makes it on the start screen, with something typed in.</summary>
        static UIHelpers Window()
        {
            var ui = new GameObject("APConnectWindow").AddComponent<UIHelpers>();
            typeof(UIHelpers).GetField("host", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, "typed by hand");
            return ui;
        }

        static string Field(UIHelpers ui, string name)
        {
            return (string)typeof(UIHelpers).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
        }

        static void Server(bool accepts, bool connected = false)
        {
            World.Static<BeastServer>.Value = new BeastServer { Accepts = accepts };
            ArchipelagoManager.IsConnected = connected;
        }
    }
}
