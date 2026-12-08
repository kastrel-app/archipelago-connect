// The TCG Card Shop Simulator adapter (TCG_AP_Client), started like in the game: when the title
// screen has loaded and the mod's connect button could be pressed, it does what that button does.
using System;
using System.Linq;
using ApClient;
using ApClient.Archipelago;
using ApClient.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class TcgCardShopSimulator
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.TCG.Adapter);

        static TcgState State { get { return World.Static<TcgState>.Value; } }

        public static void Run()
        {
            Section("tcg-card-shop-simulator: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[] { "ApClient.Util:SetTitleInteractable postfix After" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the title screen", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a single-player game: the role does not matter", patched, run.Patched);

            Section("tcg-card-shop-simulator: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var title = "SetTitleInteractable(False)";
                var connect = $"ConnectAsync(ws://127.0.0.1:{proxy.Port}, secret, Mag)";
                var connected = new[] { title, connect, "SetState(Connected, False)" };

                Mod(result: true);
                run = Start(proxy.Port, 1);
                Same("nothing in the first moments, so the title screen can finish loading", new[] { title }, World.Calls);
                UnityPlayer.Play(1.5f);
                Same("then it does what the connect button does, to the proxy over ws", connected, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag.") && run.Log.Contains("Info: Connected."), string.Join(" | ", run.Log));

                Mod(result: true);
                State.Connected = true;
                run = Start(proxy.Port, 3);
                Same("already connected: nothing", new[] { title }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(result: true);
                State.Button = false;
                Start(proxy.Port, 3);
                Same("the connect button is off (wrong mod version, wrong assets): nothing either", new[] { title }, World.Calls);

                Mod(result: true);
                run = Start(proxy.Port, 3);
                State.Connected = false;
                State.Button = true;
                Util.SetTitleInteractable(false);
                UnityPlayer.Play(3);
                Same("back on the title screen after quitting, where the mod disconnects on purpose: connected again",
                    connected.Concat(connected).ToArray(), World.Calls);

                Mod(result: null);
                run = Start(proxy.Port, 3);
                Util.SetTitleInteractable(false);
                UnityPlayer.Play(3);
                Same("still connecting when the title screen loads again: no second try", new[] { title, connect, title }, World.Calls);
                State.Result.SetResult(true);
                UnityPlayer.Play(0.5f);
                Same("and the menu shows it once the mod is done", new[] { title, connect, title, "SetState(Connected, False)" }, World.Calls);

                Mod(result: false);
                run = Start(proxy.Port, 3);
                Same("the server said no: the menu says so and lets the player try", new[] { title, connect, "SetState(Connection Failed, True)" }, World.Calls);
                Check("and the log tells the player", run.Log.Contains("Warning: The connection failed. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(result: null);
                run = Start(proxy.Port, 3);
                ConnectionMenu.SetState("AP Requires Mod v0.5.13", false);
                State.Result.SetResult(false);
                UnityPlayer.Play(0.5f);
                Same("the room needs another mod version: the mod's message stays",
                    new[] { title, connect, "SetState(AP Requires Mod v0.5.13, False)" }, World.Calls);

                Mod(result: null);
                run = Start(proxy.Port, 3);
                State.Result.SetException(new NullReferenceException("no login result"));
                UnityPlayer.Play(0.5f);
                Same("the mod failed on the way: the menu stays as the mod left it", new[] { title, connect }, World.Calls);
                Check("and the error is reported with its own message",
                    run.Log.Contains("Error: Could not connect: NullReferenceException: no login result. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(result: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "Plugin.ConnectAsync";
                Util.SetTitleInteractable(false);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Plugin.ConnectAsync is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod(result: true);
                Plugin.ArchipelagoHandler = null;
                Start(proxy.Port, 5);
                Same("it waits until the mod is up", new[] { title }, World.Calls);
                Plugin.ArchipelagoHandler = new ArchipelagoHandler();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connected, World.Calls);

                Mod(result: true);
                ConnectionMenu._instance = null;
                Start(proxy.Port, 5);
                Same("its window as well", new[] { title }, World.Calls);
                ConnectionMenu._instance = new ConnectionMenu();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connected, World.Calls);

                Mod(result: true);
                UnityEngine.Object.Destroy(Plugin.ArchipelagoHandler);
                run = Start(proxy.Port, 25);
                Same("a mod object that was destroyed counts as not there", new[] { title }, World.Calls);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod(result: true);
            var stopped = Start(World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new[] { "SetTitleInteractable(False)" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Plugin.ArchipelagoHandler = null;
            ConnectionMenu._instance = null;
        }

        /// <summary>The game is started through Kastrel and the title screen loads; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Util.SetTitleInteractable(false);
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod up on the title screen, not connected; its connect gives <paramref name="result"/>, or is still going (null).</summary>
        static void Mod(bool? result)
        {
            World.Static<TcgState>.Value = new TcgState();
            if (result.HasValue) State.Result.SetResult(result.Value);
            Plugin.ArchipelagoHandler = new ArchipelagoHandler();
            ConnectionMenu._instance = new ConnectionMenu();
            ConnectionMenu.state = "Not Connected";
        }
    }
}
