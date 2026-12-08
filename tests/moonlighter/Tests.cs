// The Moonlighter adapter, started like in the game: when the mod opens its connection window, it
// does what the window's Connect button does.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using MoonlighterAPMod.Archipelago;
using MoonlighterAPMod.Mod;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the mod knows about its connection: whether it stands, and the login that is under way.</summary>
    sealed class MoonlighterMod
    {
        public bool Connected;
        public TaskCompletionSource<bool> Login = new TaskCompletionSource<bool>();
    }

    // not "MoonlighterAPMod": that would hide the mod's namespace in here
    static class MoonlighterGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Moonlighter.Adapter);

        public static void Run()
        {
            Section("moonlighter: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));
            Window();
            UnityPlayer.Play(3);
            Same("and the window opens as ever", new[] { "ConnectionUI.Show()" }, World.Calls);

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's connection window", new[] { "MoonlighterAPMod.Mod.ConnectionUI:Show postfix After" }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, Moonlighter is played alone", new[] { "MoonlighterAPMod.Mod.ConnectionUI:Show postfix After" }, run.Patched);

            Section("moonlighter: connecting when the window opens");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "ConnectionUI.Show()", $"Connect(ws://127.0.0.1:{proxy.Port}, {proxy.Port}, Mag, secret)" };

                var mod = Mod();
                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the menu can finish loading", new[] { "ConnectionUI.Show()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the Connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Window();
                UnityPlayer.Play(3);
                Same("the window again while the mod logs in: nothing", connect.Append("ConnectionUI.Show()").ToArray(), World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is still connecting."), string.Join(" | ", run.Log));

                mod.Connected = true;
                mod.Login.SetResult(true);
                Window();
                UnityPlayer.Play(3);
                Same("the window again once connected (back in the main menu, or F1): nothing",
                    connect.Append("ConnectionUI.Show()").Append("ConnectionUI.Show()").ToArray(), World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                mod.Connected = false;
                mod.Login = new TaskCompletionSource<bool>();
                Window();
                UnityPlayer.Play(3);
                Same("the connection was lost: the next time the window opens it connects again",
                    connect.Append("ConnectionUI.Show()").Append("ConnectionUI.Show()").Concat(connect).ToArray(), World.Calls);

                mod.Login.SetException(new InvalidOperationException("the mod's login failed"));
                mod.Login = new TaskCompletionSource<bool>();
                World.Calls.Clear();
                Window();
                UnityPlayer.Play(3);
                Same("a login that failed is over too: it connects again", connect, World.Calls);
                mod.Login.SetResult(true);

                Mod(connected: true);
                run = Start(proxy.Port, 3);
                Same("connected by hand before the window opened: nothing", new[] { "ConnectionUI.Show()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod();
                Client(null);
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { "ConnectionUI.Show()" }, World.Calls);
                Client(New<ArchipelagoClient>());
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);
                World.Static<MoonlighterMod>.Value.Login.SetResult(true);

                Mod();
                Client(null);
                run = Start(proxy.Port, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                UnityEngine.Object.Destroy(MoonlighterAPMod.MoonlighterAPMod.client);
                Start(proxy.Port, 25);
                Same("a mod object that was destroyed counts as not there", new[] { "ConnectionUI.Show()" }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.Connect";
                Window();
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.IsClientConnected";
                Window();
                UnityPlayer.Play(3);
                Same("so is one in telling whether it is connected, and nothing is called", new[] { "ConnectionUI.Show()" }, World.Calls);
                Check("with its own message", run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.IsClientConnected is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "ConnectionUI.Show()" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Client(null);
        }

        /// <summary>The game is started through Kastrel and the mod opens its window, as it does in the main menu; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Window();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod opens its connection window: its patch of the main menu does, and F1.</summary>
        static void Window()
        {
            New<ConnectionUI>().Show();
        }

        /// <summary>The mod after its Awake: the client is there, connected or not, no login under way.</summary>
        static MoonlighterMod Mod(bool connected = false)
        {
            Client(New<ArchipelagoClient>());
            return World.Static<MoonlighterMod>.Value = new MoonlighterMod { Connected = connected };
        }

        static void Client(ArchipelagoClient client)
        {
            MoonlighterAPMod.MoonlighterAPMod.client = client;
        }

        /// <summary>A component as Unity made it (it cannot be made with new outside a game object).</summary>
        static T New<T>() where T : UnityEngine.MonoBehaviour
        {
            return (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        }
    }
}
