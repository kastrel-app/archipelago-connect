// The Hollow Knight: Silksong adapter (Silksong Archipelago Randomizer), started like in the game:
// a moment after the start it fills the fields of the mod's F3 window and does what its Connect
// button does.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using SilksongRandomizer;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class HollowKnightSilksong
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Silksong.Adapter);

        public static void Run()
        {
            Section("hollow-knight-silksong: the game starts");
            var mod = Mod();
            var run = Start(null, 3);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Same("and nothing is done", new string[0], World.Calls);
            Same("the window keeps what was typed", "typed by hand", mod.connectionHost);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            Section("hollow-knight-silksong: connecting after the start");
            using (var proxy = new Proxy())
            {
                var connect = new[] { $"TryConnectFromGui(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)" };

                mod = Mod();
                run = Start(AdapterRun.Connection(proxy.Port), 0.5f);
                Same("the mod's own methods do the work: nothing is patched", new string[0], run.Patched);
                Check("it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("nothing in the first moment, so the game can start", new string[0], World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the Connect button does, to the proxy over ws", connect, World.Calls);
                Same("the window shows the address", "ws://127.0.0.1:" + proxy.Port, mod.connectionHost);
                Same("the port, as the window's text", proxy.Port.ToString(), mod.connectionPort);
                Same("the slot", "Mag", mod.connectionSlot);
                Same("the password", "secret", mod.connectionPassword);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("without a warning", !run.Log.Any(l => l.StartsWith("Warning") || l.StartsWith("Error")), string.Join(" | ", run.Log));
                UnityPlayer.Play(30);
                Same("once: after a lost connection the mod connects again by itself", connect, World.Calls);

                Mod();
                Start(AdapterRun.Connection(proxy.Port, role: "join"), 3);
                Same("the role does not matter, the game has one player", connect, World.Calls);

                Mod();
                Session(connected: false);
                Start(AdapterRun.Connection(proxy.Port), 3);
                Same("the mod has made its session but it is not connected: it connects", connect, World.Calls);

                mod = Mod();
                Session(connected: true);
                run = Start(AdapterRun.Connection(proxy.Port), 3);
                Same("already connected: nothing", new string[0], World.Calls);
                Same("the window keeps its fields", "typed by hand", mod.connectionHost);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(connecting: true);
                run = Start(AdapterRun.Connection(proxy.Port), 3);
                Same("still connecting: nothing either", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Instance(null);
                Session(null);
                Start(AdapterRun.Connection(proxy.Port), 5);
                Same("it waits until the mod is up", new string[0], World.Calls);
                Mod();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Instance(null);
                run = Start(AdapterRun.Connection(proxy.Port), 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                UnityEngine.Object.Destroy(Mod());
                run = Start(AdapterRun.Connection(proxy.Port), 25);
                Same("a mod object that was destroyed counts as not there", new string[0], World.Calls);
                Check("and it gives up as well", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                mod = Mod();
                run = Start(AdapterRun.Connection(proxy.Port).Replace("\"slot\":\"Mag\"", "\"slot\":\"\""), 3);
                Same("no slot from Kastrel: the button is pressed all the same", new[] { $"TryConnectFromGui(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, , secret)" }, World.Calls);
                Check("and what the mod answered is passed on",
                    run.Log.Contains("Warning: The mod did not connect: Enter your slot name. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "RandomizerPlugin.TryConnectFromGui";
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: RandomizerPlugin.TryConnectFromGui is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            mod = Mod();
            var stopped = Start(AdapterRun.Connection(World.ClosedPort()), 3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Same("the window keeps what was typed", "typed by hand", mod.connectionHost);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Instance(null);
            Session(null);
        }

        /// <summary>The game is started with Kastrel's file (or none); then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(string connection, float seconds)
        {
            var run = new AdapterRun(Adapter, connection);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>
        /// The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not
        /// run), with something typed into its window and no session yet, as in its first five seconds.
        /// </summary>
        static RandomizerPlugin Mod(bool connecting = false)
        {
            var mod = (RandomizerPlugin)RuntimeHelpers.GetUninitializedObject(typeof(RandomizerPlugin));
            mod.isConnecting = connecting;
            mod.connectionHost = "typed by hand";
            mod.connectionPort = "38281";
            mod.connectionSlot = "";
            mod.connectionPassword = "";
            mod.connectionStatus = "";
            Instance(mod);
            Session(null);
            return mod;
        }

        static void Instance(RandomizerPlugin mod)
        {
            typeof(RandomizerPlugin).GetProperty(nameof(RandomizerPlugin.Instance)).SetValue(null, mod);
        }

        /// <summary>The mod's session object: none yet (null), there but not connected, or connected.</summary>
        static void Session(bool? connected)
        {
            typeof(SilksongRandomizer.Archipelago).GetProperty(nameof(SilksongRandomizer.Archipelago.Instance)).SetValue(null, connected == null ? null : new SilksongRandomizer.Archipelago());
            World.Static<bool>.Value = connected == true;
        }
    }
}
