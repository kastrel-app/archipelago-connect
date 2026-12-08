// The Very Very Valet adapter (Parkipelago), started like in the game: when the mod's connect
// screen shows, it does what that screen's "Connect!" button does.
using System;
using System.Linq;
using System.Reflection;
using VeryVeryValetAPClient;
using VeryVeryValetAPClient.Hooks;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class VeryVeryValet
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.VeryVeryValet.Adapter);
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static void Run()
        {
            Section("very-very-valet: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[] { "VeryVeryValetAPClient.Hooks.ScreenUI_SaveSelect_Patches:OnScreenShow postfix After" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's connect screen", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("couch co-op is one game: the role does not matter", patched, run.Patched);

            Section("very-very-valet: connecting from the connect screen");
            using (var proxy = new Proxy())
            {
                var shown = "OnScreenShow(True)";
                var connect = new[] { shown, $"CreateSession(ws://127.0.0.1:{proxy.Port}, Mag, secret)", "Connect()" };

                var mod = Mod();
                var screen = Screen();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Show(screen, true);
                UnityPlayer.Play(0.5f);
                Same("nothing in the first moment, so the screen can finish showing", new[] { shown }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                LogIn(mod);
                Same("logged in: the mod's save slot", connect.Concat(new[] { "SetActiveSlot(1)" }), World.Calls);
                World.Static<ValetState>.Value.SlotLoaded();
                Same("and once it is loaded, on into the game", connect.Concat(new[] { "SetActiveSlot(1)", "_finishSelect(0)" }), World.Calls);

                Mod();
                Start(proxy.Port, false, 3);
                Same("the screen going away: nothing", new[] { "OnScreenShow(False)" }, World.Calls);

                Mod(connected: true);
                run = Start(proxy.Port, true, 3);
                Same("already connected: nothing", new[] { shown }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected or connecting already."), string.Join(" | ", run.Log));

                mod = Mod();
                Server(mod, "archipelago.gg:38281");
                Start(proxy.Port, true, 3);
                Same("still connecting: nothing either", new[] { shown }, World.Calls);

                mod = Mod();
                Start(proxy.Port, true, 3);
                mod.connectionFinished = true;
                Show(Screen(), true);
                UnityPlayer.Play(3);
                Same("the login failed and the screen shows again: connected again", connect.Concat(connect), World.Calls);
                LogIn(mod);
                Same("and logged in this time, it goes on once, not once per attempt", connect.Concat(connect).Concat(new[] { "SetActiveSlot(1)" }), World.Calls);
                LogIn(mod);
                Same("a later login of the mod's own is left to the mod", connect.Concat(connect).Concat(new[] { "SetActiveSlot(1)" }), World.Calls);

                PluginMain.ArchipelagoHandler = null;
                Start(proxy.Port, true, 5);
                Same("it waits until the mod is up", new[] { shown }, World.Calls);
                Mod();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                PluginMain.ArchipelagoHandler = null;
                run = Start(proxy.Port, true, 25);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                UnityEngine.Object.Destroy(Mod());
                Start(proxy.Port, true, 25);
                Same("a mod object that was destroyed counts as not there", new[] { shown }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoHandler.Connect";
                Show(Screen(), true);
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoHandler.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                mod = Mod();
                run = Start(proxy.Port, true, 3);
                World.Broken = "PlayerSave.SetActiveSlot";
                LogIn(mod);
                Check("an error of the game after the login is reported",
                    run.Log.Contains("Error: Connected, but could not go on: InvalidOperationException: PlayerSave.SetActiveSlot is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                mod = Mod();
                run = Start(proxy.Port, true, 3);
                World.Broken = "ScreenUI_SaveSelect._finishSelect";
                LogIn(mod);
                World.Static<ValetState>.Value.SlotLoaded();
                Check("and so is one once the save is loaded",
                    run.Log.Contains("Error: Connected, but could not go on: InvalidOperationException: ScreenUI_SaveSelect._finishSelect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            Mod();
            var stopped = Start(World.ClosedPort(), true, 3);
            Same("Kastrel not running: nothing", new[] { "OnScreenShow(True)" }, World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            PluginMain.ArchipelagoHandler = null;
        }

        /// <summary>The game is started through Kastrel and the mod's connect screen shows (or hides); then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, bool doShow, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Show(Screen(), doShow);
            UnityPlayer.Play(seconds);
            return run;
        }

        static ScreenUI_SaveSelect Screen()
        {
            return new ScreenUI_SaveSelect();
        }

        /// <summary>The game's ScreenShow ran, and with it the mod's postfix on it.</summary>
        static void Show(ScreenUI_SaveSelect screen, bool doShow)
        {
            var show = typeof(ScreenUI_SaveSelect_Patches).GetMethod("OnScreenShow", Any);
            try { show.Invoke(null, new object[] { screen, doShow }); }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
        }

        /// <summary>The mod as its Awake left it, not connected. Made without a game object, so a new game (AdapterRun) keeps it.</summary>
        static ArchipelagoHandler Mod(bool connected = false)
        {
            World.Static<ValetState>.Value = new ValetState { Connected = connected };
            var mod = new ArchipelagoHandler();
            PluginMain.ArchipelagoHandler = mod;
            return mod;
        }

        static void Server(ArchipelagoHandler mod, string server)
        {
            typeof(ArchipelagoHandler).GetProperty("Server", Any).SetValue(mod, server);
        }

        /// <summary>The login succeeded: the mod raises OnConnected.</summary>
        static void LogIn(ArchipelagoHandler mod)
        {
            ((Action)typeof(ArchipelagoHandler).GetField("OnConnected", Any).GetValue(mod))?.Invoke();
        }
    }
}
