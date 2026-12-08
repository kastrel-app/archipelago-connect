// The Return of the Obra Dinn adapter (ObraDinnArchipelago), started like in the game: "Start" on
// the title screen opens the mod's list of saves, its "New Connection" button opens the connect
// page, and there the adapter fills in the page and connects the way the connect button does.
using System;
using System.Linq;
using ObraDinnArchipelago.Archipelago;
using ObraDinnArchipelago.Components;
using UnityEngine.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "ObraDinnArchipelago": that would hide the mod's namespace in here
    static class ObraDinnGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ObraDinn.Adapter);

        public static void Run()
        {
            Section("return-of-the-obra-dinn: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[]
            {
                "ObraDinnArchipelago.Components.ConnectionsPanel:OnEnable postfix Listed",
                "ObraDinnArchipelago.Components.NewConnectionPanel:OnEnable postfix Opened",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the list of saves and the connect page", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game has one player", patched, run.Patched);

            Section("return-of-the-obra-dinn: connecting from the New Connection page");
            using (var proxy = new Proxy())
            {
                var opened = new[] { "ConnectionsPanel.OnEnable()", "NewConnectionPanel.OnEnable()" };
                var connect = $"ConnectAsync(127.0.0.1, {proxy.Port}, Mag, secret)";

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var page = Open(Saves());
                Same("the page opened: it connects as the button does, host and port apart", opened.Concat(new[] { connect }), World.Calls);
                Same("the page shows the address as the button would split it", "127.0.0.1:" + proxy.Port, page._addressInput.text);
                Same("the slot", "Mag", page._slotInput.text);
                Same("the password", "secret", page._passwordInput.text);
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"));
                Open(Saves());
                Same("the same with any role", opened.Concat(new[] { connect }), World.Calls);

                Mod(connected: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                page = Open(Saves());
                Same("already connected: nothing", opened, World.Calls);
                Same("the page keeps its defaults", "localhost:8399", page._addressInput.text);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Mod(connecting: true);
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Open(Saves());
                Same("still connecting: nothing either", opened, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                page = Open(Saves(Save("Mag", "secret")));
                Same("a save with the same slot and password: no second save without asking", opened, World.Calls);
                Same("but the page is filled in for the button", "127.0.0.1:" + proxy.Port, page._addressInput.text);
                Same("the slot too", "Mag", page._slotInput.text);
                Check("and the player is told", run.Log.Contains("Info: A save for Mag exists already. Pick it, or press Connect for a new one."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Open(Saves(Save("Mag", ""), Save("Other", "secret")));
                Same("saves of other slots or passwords do not count", opened.Concat(new[] { connect }), World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                var saves = Saves();
                page = Open(saves);
                Mod();
                World.Unity(page, "OnEnable");
                Same("back on the page after quitting, which the mod disconnects on purpose: connected again",
                    opened.Concat(new[] { connect, "NewConnectionPanel.OnEnable()", connect }), World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.ConnectAsync";
                saves = Saves();
                page = Page();
                Same("an error in the mod does not get into the mod's own method", null, Thrown(() => World.Unity(page, "OnEnable")));
                Check("it is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.ConnectAsync is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                page = Page();
                World.Unity(page, "OnEnable");
                UnityPlayer.Play(1);
                Same("the list of saves not seen yet: it waits", new[] { "NewConnectionPanel.OnEnable()" }, World.Calls);
                Saves();
                UnityPlayer.Play(0.5f);
                Same("and connects once it is", new[] { "NewConnectionPanel.OnEnable()", "ConnectionsPanel.OnEnable()", connect }, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Unity(Page(), "OnEnable");
                UnityPlayer.Play(6);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("nothing is left waiting", 0, UnityPlayer.Coroutines);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Saves();
                page = Page();
                UnityEngine.Object.Destroy(page);
                World.Unity(page, "OnEnable");
                UnityPlayer.Play(6);
                Same("a page that was destroyed counts as not there", opened, World.Calls);

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Saves();
                page = Page();
                UnityEngine.Object.Destroy(page._addressInput);
                World.Unity(page, "OnEnable");
                UnityPlayer.Play(6);
                Same("so is a page whose fields were destroyed", opened, World.Calls);
            }

            Mod();
            var stopped = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            var untouched = Open(Saves());
            Same("Kastrel not running: nothing", new[] { "ConnectionsPanel.OnEnable()", "NewConnectionPanel.OnEnable()" }, World.Calls);
            Same("the page keeps the mod's defaults", "localhost:8399", untouched._addressInput.text);
            Same("the slot too", "Slot", untouched._slotInput.text);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Mod();
        }

        /// <summary>"Start" on the title screen: the mod's list of saves opens.</summary>
        static ConnectionsPanel Saves(params ArchipelagoFile[] files)
        {
            var saves = new ConnectionsPanel();
            for (int i = 0; i < files.Length; i++) saves.dataList.Add(new DateTime(2026, 1, 1).AddDays(i), files[i]);
            World.Unity(saves, "OnEnable");
            return saves;
        }

        /// <summary>"New Connection" in that list: the connect page opens.</summary>
        static NewConnectionPanel Open(ConnectionsPanel saves)
        {
            var page = Page();
            World.Unity(page, "OnEnable");
            return page;
        }

        static NewConnectionPanel Page()
        {
            return new NewConnectionPanel
            {
                _addressInput = new InputField(),
                _slotInput = new InputField(),
                _passwordInput = new InputField(),
            };
        }

        static ArchipelagoFile Save(string slot, string password)
        {
            return new ArchipelagoFile("save.json", new ArchipelagoData { slotName = slot, password = password });
        }

        static void Mod(bool connected = false, bool connecting = false)
        {
            ArchipelagoClient._isConnected = connected;
            ArchipelagoClient._isConnecting = connecting;
        }
    }
}
