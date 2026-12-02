// The R.E.P.O. adapter: when the main menu is up, it does what the mod's connect button does.
using System;
using System.Linq;
using RepoAP;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class Repo
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.REPO.Adapter);

        public static void Run()
        {
            Section("repo: what the adapter patches");
            var none = new AdapterRun(Adapter, null);
            Same("the methods it patches", new[] { "MainMenuOpen:Start" }, none.PatchTargets());
            foreach (var t in none.PatchTargets()) Check(t + " exists", AdapterRun.Resolves(t));

            Section("repo: connecting from the main menu");
            using (var proxy = new Proxy())
            {
                Menu(connected: false);
                var run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("does what the connect button does", new[] { $"TryConnect(127.0.0.1, {proxy.Port}, secret, Mag)", "BuildConnectingPopUp()" }, World.Calls);
                Same("the menu shows the address", "127.0.0.1", Plugin.apAddress);
                Same("the port, as the menu's text", proxy.Port.ToString(), Plugin.apPort);
                Same("the slot", "Mag", Plugin.apSlot);
                Same("the password", "secret", Plugin.apPassword);
                Check("and says so", run.Log.Any(l => l.Contains("Connecting to 127.0.0.1:" + proxy.Port + " as Mag")));

                Menu(connected: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                run.Call("Connect");
                Same("already connected: nothing", 0, World.Calls.Count);
                Same("the menu keeps its fields", "typed by hand", Plugin.apAddress);
            }

            Menu(connected: false);
            var gone = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            gone.Call("Connect");
            Same("Kastrel not running: nothing", 0, World.Calls.Count);
            Same("the menu keeps what was typed", "typed by hand", Plugin.apAddress);
            Check("and the player is told to connect by hand", gone.Log.Any(l => l.StartsWith("Warning") && l.Contains("Connect in the game as usual")));
        }

        static void Menu(bool connected)
        {
            Plugin.connection = new ArchipelagoConnection { connected = connected };
            Plugin.apAddress = "typed by hand";
            Plugin.apPort = "38281";
            Plugin.apPassword = "";
            Plugin.apSlot = "";
        }
    }
}
