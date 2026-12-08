// The Cuphead adapter (CupheadArchipelago), started like in the game: when the player starts a save
// slot with Archipelago on, the mod connects with that slot's AP data, and the adapter puts
// Kastrel's address and slot in first.
using System;
using System.Collections.Generic;
using System.Linq;
using Archipelago.MultiClient.Net;
using CupheadArchipelago.AP;
using CupheadArchipelago.AP.Data;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    // not "Cuphead": the game has a type of that name, and the mod's namespaces start with it
    static class CupheadGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.Cuphead.Adapter);

        public static void Run()
        {
            Section("cuphead: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[]
            {
                "CupheadArchipelago.AP.APClient:CreateAndStartArchipelagoSession prefix Before",
                "CupheadArchipelago.AP.APClient:SetupArchipelagoSession prefix Made",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("a second player: the same, every game connects", patched, run.Patched);

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("where the mod connects when a slot starts", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag when a save slot with Archipelago on starts."), string.Join(" | ", run.Log));

            Section("cuphead: starting a save slot");
            using (var proxy = new Proxy())
            {
                var p = proxy.Port;
                var through = new[] { $"CreateSession(ws://127.0.0.1:{p}/)", "SetupArchipelagoSession(1)", "TryConnectAndLogin(Mag, secret)" };

                Slots();
                run = new AdapterRun(Adapter, AdapterRun.Connection(p));
                Same("the mod makes its session with the proxy over ws and logs in as Kastrel's slot", through, StartSlot(1));
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + p + " as Mag."), string.Join(" | ", run.Log));
                Same("the slot keeps the address the player typed", "typed.example", APData.SData[1].address);
                Same("and its port", 12345, APData.SData[1].port);
                Same("the player is Kastrel's slot", "Mag", APData.SData[1].player);
                Same("the password Kastrel's", "secret", APData.SData[1].password);
                Same("the other slots are left alone", "typed.example", APData.SData[0].address);

                Same("back to the title, which the mod disconnects on purpose, and the slot again: through Kastrel again", through, StartSlot(1));
                Same("another slot the same way", $"CreateSession(ws://127.0.0.1:{p}/)", StartSlot(2).First());

                Slots();
                run = new AdapterRun(Adapter, AdapterRun.Connection(p).Replace(",\"password\":\"secret\"", ""));
                Same("no password from Kastrel: the slot's own one goes along, the proxy sets the real one",
                    new[] { $"CreateSession(ws://127.0.0.1:{p}/)", "SetupArchipelagoSession(0)", "TryConnectAndLogin(Mag, typed password)" }, StartSlot(0));
                Same("and the slot keeps it", "typed password", APData.SData[0].password);

                Slots();
                run = new AdapterRun(Adapter, AdapterRun.Connection(p));
                World.Static<CupheadClient>.Value.Connecting = true;
                Same("the mod is connecting already: it stops by itself, nothing changed", new[] { "Already trying to connect()" }, StartSlot(1));
                Check("and it says so", run.Log.Contains("Info: The mod is connecting already."), string.Join(" | ", run.Log));
                Same("the slot as typed", "Player", APData.SData[1].player);
                World.Static<CupheadClient>.Value.Connecting = false;

                Slots();
                run = new AdapterRun(Adapter, AdapterRun.Connection(p));
                World.Broken = "APClient.IsTryingSessionConnect";
                Same("an error in the mod: it connects as typed", Typed(1), StartSlot(1));
                Check("and the error is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: APClient.IsTryingSessionConnect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                World.Broken = null;

                Slots();
                run = new AdapterRun(Adapter, AdapterRun.Connection(p));
                failing = true;
                Check("the session cannot be made", Thrown(() => StartSlot(1)) is InvalidOperationException);
                Same("the slot holds Kastrel's address for now", $"ws://127.0.0.1:{p}", APData.SData[1].address);
                failing = false;
                Same("the next start puts the typed one back first, then connects through Kastrel",
                    new[] { $"CreateSession(ws://127.0.0.1:{p}/)", "SetupArchipelagoSession(2)", "TryConnectAndLogin(Mag, secret)" }, StartSlot(2));
                Same("slot 1 has its address again", "typed.example", APData.SData[1].address);
                Same("and its port", 12345, APData.SData[1].port);
            }

            Slots();
            var stopped = new AdapterRun(Adapter, AdapterRun.Connection(World.ClosedPort()));
            Same("Kastrel not running: the mod connects as typed", Typed(1), StartSlot(1));
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Same("the slot as typed", "Player", APData.SData[1].player);
            typeof(APData).GetProperty(nameof(APData.SData)).SetValue(null, null);
            Waiting();
        }

        /// <summary>
        /// The kit's Later. This adapter carries a copy like every adapter, but never waits: the mod
        /// connects when a slot starts, long after it is up. So its copy is tested here by name, the
        /// way Shared.cs tests each adapter's copy of Ref.
        /// </summary>
        static void Waiting()
        {
            Section("cuphead: the kit's Later, carried but not used by this adapter");
            var later = Adapter.Assembly.GetType("Kastrel.Connect.Kit.Later", true).GetMethod("Run");
            var said = new List<string>();
            var log = new BepInEx.Logging.ManualLogSource("Later");
            log.LogEvent += (_, e) => said.Add(e.Level + ": " + e.Data);
            void Later(float delay, float timeout, Func<bool> ready, Action action)
            {
                later.Invoke(null, new object[] { log, delay, timeout, ready, action });
            }

            new AdapterRun(Adapter, null);
            var up = false;
            var ran = 0;
            Later(1f, 5f, () => up, () => ran++);
            UnityPlayer.Play(2);
            Same("nothing while the condition does not hold", 0, ran);
            up = true;
            UnityPlayer.Play(0.5f);
            Same("then the action runs, once", 1, ran);

            up = false;
            Later(0f, 2f, () => up, () => ran++);
            UnityPlayer.Play(3);
            Check("not forever", ran == 1 && said.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", said));

            said.Clear();
            Later(0f, 2f, () => { throw new InvalidOperationException("not there yet"); }, () => ran++);
            UnityPlayer.Play(3);
            Check("a condition that keeps failing is named when it gives up",
                ran == 1 && said.Contains("Warning: Gave up waiting for the game (InvalidOperationException: not there yet). Connect in the game as usual."), string.Join(" | ", said));

            said.Clear();
            Later(0f, 2f, () => true, () => { throw new InvalidOperationException("the mod failed"); });
            Check("an action that fails is reported with its own message",
                said.Contains("Error: Could not connect: InvalidOperationException: the mod failed. Connect in the game as usual."), string.Join(" | ", said));
        }

        static bool failing;

        /// <summary>The player starts a save slot with Archipelago on: what the mod does on its worker thread.</summary>
        static System.Collections.Generic.List<string> StartSlot(int index)
        {
            World.Calls.Clear();
            APClient.CreateAndStartArchipelagoSession(index, CreateSession);
            return World.Calls.ToList();
        }

        /// <summary>The client library's CreateSession(hostname, port): how it makes a URL of the two (ArchipelagoSessionFactory.ParseUri).</summary>
        static ArchipelagoSession CreateSession(string hostname, int port)
        {
            if (failing) throw new InvalidOperationException("no session");
            var text = hostname;
            if (!text.StartsWith("ws://") && !text.StartsWith("wss://")) text = "unspecified://" + text;
            if (!text.Substring(text.IndexOf("://", StringComparison.Ordinal) + 3).Contains(":")) text += ":" + port;
            if (text.EndsWith(":")) text += port;
            World.Log("CreateSession", new Uri(text));
            return new ArchipelagoSession();
        }

        static string[] Typed(int index)
        {
            return new[] { "CreateSession(unspecified://typed.example:12345/)", "SetupArchipelagoSession(" + index + ")", "TryConnectAndLogin(Player, typed password)" };
        }

        /// <summary>Three save slots as the player set them up in the mod's menu.</summary>
        static void Slots()
        {
            var slots = Enumerable.Range(0, 3).Select(i => new APData { address = "typed.example", port = 12345, password = "typed password" }).ToArray();
            typeof(APData).GetProperty(nameof(APData.SData)).SetValue(null, slots);
            World.Static<CupheadClient>.Value = new CupheadClient();
        }
    }
}
