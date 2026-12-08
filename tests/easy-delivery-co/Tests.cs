// The Easy Delivery Co. adapter (EasyDeliveryAP), started like in the game: when a save is opened
// from the title screen, it does what the connect button of the mod's box does, in place of the
// mod's own connection to the address stored in the save.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Archipelago.MultiClient.Net;
using BepInEx.Logging;
using EasyDeliveryAP;
using EasyDeliveryAP.Archipelago;
using static Kastrel.Connect.Tests.Checks;
using Plugin = EasyDeliveryAP.EasyDeliveryAP;

namespace Kastrel.Connect.Tests
{
    // not "EasyDeliveryAP": that would hide the mod's namespace in here
    static class EasyDeliveryGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.EasyDeliveryCo.Adapter);
        static readonly string[] Patch = { "EasyDeliveryAP.APData:SaveConnectionOrConnect prefix Before" };
        static readonly string[] TheModsOwn = { "SaveConnectionOrConnect()" };

        public static void Run()
        {
            Section("easy-delivery-co: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the moment the mod connects a save that was opened", Patch, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, every game connects", Patch, run.Patched);

            Section("easy-delivery-co: connecting when a save is opened");
            using (var proxy = new Proxy())
            {
                var connect = $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, secret)";

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Same("nothing before a save is opened", new string[0], World.Calls);
                APData.SaveConnectionOrConnect();
                Same("then it does what the connect button does, to the proxy over ws, and the mod does not connect to the save's address",
                    new[] { connect }, World.Calls);
                Same("the box shows the address", "ws://127.0.0.1:" + proxy.Port, ArchipelagoClient.ServerData.Uri);
                Same("the slot", "Mag", ArchipelagoClient.ServerData.SlotName);
                Same("the password", "secret", ArchipelagoClient.ServerData.Password);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Mod(connected: true);
                run = Open(proxy.Port);
                Same("already connected: the mod stores the connection in the save as usual", TheModsOwn, World.Calls);
                Same("and the box keeps its fields", "typed by hand", ArchipelagoClient.ServerData.Uri);
                Same("nothing is said, the mod comes by here after every login", 1, run.Log.Count);

                Mod(connecting: true);
                Open(proxy.Port);
                Same("still connecting: left to the mod too", TheModsOwn, World.Calls);
                Same("with its fields", "typed by hand", ArchipelagoClient.ServerData.Uri);

                Mod();
                Open(proxy.Port);
                Mod();
                APData.SaveConnectionOrConnect();
                Same("the connection was lost and a save is opened again: connected again", new[] { connect, connect }, World.Calls);

                Mod();
                Plugin.ArchipelagoClient = null;
                run = Open(proxy.Port);
                Same("the mod not up: it goes on as usual", TheModsOwn, World.Calls);
                Check("and the error is reported", run.Log.Any(l => l.StartsWith("Error: Could not connect: ") && l.EndsWith(". Connect in the game as usual.")), string.Join(" | ", run.Log));

                Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "ArchipelagoClient.Connect";
                APData.SaveConnectionOrConnect();
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoClient.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and the mod goes on as usual", TheModsOwn, World.Calls);
            }

            Mod();
            var stopped = Open(World.ClosedPort());
            Same("Kastrel not running: the mod connects to the save's address as usual", TheModsOwn, World.Calls);
            Same("the box keeps what was typed", "typed by hand", ArchipelagoClient.ServerData.Uri);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Plugin.ArchipelagoClient = null;
            Wait();
        }

        /// <summary>
        /// The kit's wait is compiled into this adapter like into every other, but this one connects
        /// in the moment itself and never waits. So its copy is run here directly.
        /// </summary>
        static void Wait()
        {
            Section("easy-delivery-co: the kit's wait, which this adapter does not use");
            var later = Adapter.Assembly.GetType("Kastrel.Connect.Kit.Later", true).GetMethod("Run", BindingFlags.Static | BindingFlags.Public);
            var lines = new List<string>();
            var log = new ManualLogSource("kit");
            log.LogEvent += (_, e) => lines.Add(e.Level + ": " + e.Data);
            Action<float, float, Func<bool>, Action> run = (delay, timeout, ready, action) => later.Invoke(null, new object[] { log, delay, timeout, ready, action });
            UnityPlayer.Reset();

            var up = false;
            var done = 0;
            run(1f, 5f, () => up, () => done++);
            UnityPlayer.Play(2);
            Same("it waits for its condition", 0, done);
            up = true;
            UnityPlayer.Play(0.5f);
            Same("and acts once it holds", 1, done);

            run(0f, 1f, () => { throw new InvalidOperationException("not yet"); }, () => done++);
            UnityPlayer.Play(3);
            Check("not forever, and it says what was in the way",
                lines.Contains("Warning: Gave up waiting for the game (InvalidOperationException: not yet). Connect in the game as usual."), string.Join(" | ", lines));
            Same("without acting", 1, done);

            run(0f, 1f, () => true, () => { throw new InvalidOperationException("no"); });
            UnityPlayer.Play(1);
            Check("an error while acting is reported",
                lines.Contains("Error: Could not connect: InvalidOperationException: no. Connect in the game as usual."), string.Join(" | ", lines));
            Same("nothing is left waiting", 0, UnityPlayer.Coroutines);
        }

        /// <summary>The game is started through Kastrel and a save is opened from the title screen.</summary>
        static AdapterRun Open(int port)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            APData.SaveConnectionOrConnect();
            return run;
        }

        /// <summary>The mod after its Awake, with what the player typed into its box.</summary>
        static void Mod(bool connected = false, bool connecting = false)
        {
            Plugin.ArchipelagoClient = new ArchipelagoClient { session = connected || connecting ? new ArchipelagoSession() : null };
            ArchipelagoClient.Authenticated = connected;
            ArchipelagoClient.ServerData = new ArchipelagoData { Uri = "typed by hand", SlotName = "Player1", Password = "" };
        }
    }
}
