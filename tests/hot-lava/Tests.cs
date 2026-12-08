// The Hot Lava adapter, started like in the game: when the mod builds its Archipelago menu (main
// menu or pause menu), it does what that menu's connect button does.
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BepInEx.Configuration;
using HotLavaArchipelagoPlugin;
using HotLavaArchipelagoPlugin.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "HotLava": that is the adapter's namespace
    static class HotLavaGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.HotLava.Adapter);

        public static void Run()
        {
            Section("hot-lava: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[]
            {
                "HotLavaArchipelagoPlugin.UI.ModsMenuFactory:InstallArchipelagoButton postfix After",
                "HotLavaArchipelagoPlugin.UI.ModsMenuFactory:InstallModsButton postfix After",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: where the mod builds its Archipelago menu", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining another player's game: the same, every player connects for themselves", patched, run.Patched);

            Section("hot-lava: connecting when the menu is built");
            using (var proxy = new Proxy())
            {
                var main = "InstallArchipelagoButton()";
                var pause = "InstallModsButton()";
                var connect = $"ConnectDirect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)";

                Mod();
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the menu can finish building", new[] { main }, World.Calls);
                UnityPlayer.Play(1);
                Wait();
                Same("then it does what the connect button does, to the proxy over ws", new[] { main, connect }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("the mod is connected", World.Static<HotLavaMod>.Value.Connected);
                World.Static<HotLavaMod>.Value.Connected = false;
                Build(pause, 3);
                Same("once connected it leaves the mod alone, also after the player pressed Disconnect", new[] { main, connect, pause }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                Build(pause, 3);
                Same("a player who joined someone's game connects too, from the pause menu", new[] { pause, connect }, World.Calls);

                Mod();
                new AdapterRun(Adapter, Connection(proxy.Port, ""));
                Build(main, 3);
                Same("no password: null, like the button", new[] { main, $"ConnectDirect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, null)" }, World.Calls);

                Mod().Connected = true;
                run = Start(proxy.Port, 3);
                Same("already connected (by hand): nothing", new[] { main }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                World.Static<HotLavaMod>.Value.Connected = false;
                Build(pause, 3);
                Same("and it stays out after that", new[] { main, pause }, World.Calls);

                Mod().Hang = new TaskCompletionSource<bool>();
                run = Start(proxy.Port, 3);
                Build(pause, 3);
                Same("still connecting: not twice", new[] { main, connect, pause }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is still connecting."), string.Join(" | ", run.Log));
                var mod = World.Static<HotLavaMod>.Value;
                mod.Hang.SetResult(true);
                mod.Hang = null;
                Wait();
                Build(pause, 3);
                Same("the connection failed: the next menu tries again", new[] { main, connect, pause, pause, connect }, World.Calls);

                Mod().Succeeds = false;
                Start(proxy.Port, 3);
                Build(pause, 3);
                Same("the mod could not connect (it says why itself): tried again with the next menu", new[] { main, connect, pause, connect }, World.Calls);

                Mod();
                Plugin.ConfigArchipelagoHost = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { main }, World.Calls);
                Plugin.ConfigArchipelagoHost = Config();
                UnityPlayer.Play(0.5f);
                Wait();
                Same("and connects then", new[] { main, connect }, World.Calls);

                Mod();
                Plugin.ConfigArchipelagoHost = null;
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "Multiworld.ConnectDirect";
                Build(main, 3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Multiworld.ConnectDirect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "Multiworld.Connected";
                Build(main, 3);
                Check("also when it fails before connecting",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Multiworld.Connected is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "InstallArchipelagoButton()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
        }

        /// <summary>The game is started through Kastrel and the main menu is built; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Build("InstallArchipelagoButton()", seconds);
            return run;
        }

        /// <summary>The mod builds its Archipelago menu, in the main menu or a pause menu; then <paramref name="seconds"/> pass.</summary>
        static void Build(string menu, float seconds)
        {
            if (menu.StartsWith("InstallModsButton")) ModsMenuFactory.InstallModsButton(null);
            else ModsMenuFactory.InstallArchipelagoButton(null);
            UnityPlayer.Play(seconds);
            Wait();
        }

        /// <summary>Until the adapter's connection attempt on the worker thread is over.</summary>
        static void Wait()
        {
            var pending = (Task)Adapter.GetField("pending", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            if (pending != null && !pending.IsCompleted) pending.Wait(2000);
        }

        /// <summary>The mod as it is after its Awake: settings bound, not connected.</summary>
        static HotLavaMod Mod()
        {
            Plugin.ConfigArchipelagoHost = Config();
            return World.Static<HotLavaMod>.Value = new HotLavaMod();
        }

        static ConfigEntry<string> Config()
        {
            return (ConfigEntry<string>)RuntimeHelpers.GetUninitializedObject(typeof(ConfigEntry<string>));
        }

        static string Connection(int port, string password)
        {
            return "{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + port + ",\"slot\":\"Mag\",\"password\":\"" + password + "\",\"game\":\"Hot Lava\",\"role\":\"host\"}";
        }
    }
}
