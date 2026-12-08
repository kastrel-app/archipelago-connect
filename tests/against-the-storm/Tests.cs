// The Against the Storm adapter, started like in the game: on the world map, when the mod first
// looks a biome up, and a moment after a settlement started, it does what ap.connect does.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using Ryguy9999.ATS.ATSForAP;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the mod remembers for the game profile (PlayerPrefs ap.url.* and ap.slotName.*).</summary>
    sealed class AtsProfile
    {
        public string Url = "";
        public string Slot = "";
    }

    static class AgainstTheStorm
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ATS.Adapter);
        const string Biome = "HasReceivedBiome(Royal Woodlands)";
        const string Refused = "Warning: The mod refused: this game profile remembers another address or slot. Connect in the game as usual.";
        const string NotRunning = "Warning: Kastrel is not running. Connect in the game as usual.";

        public static void Run()
        {
            Section("against-the-storm: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patches = new[]
            {
                "Ryguy9999.ATS.ATSForAP.ArchipelagoService:EnterGame postfix InSettlement",
                "Ryguy9999.ATS.ATSForAP.ArchipelagoService:HasReceivedBiome prefix OnWorldMap",
                "Ryguy9999.ATS.ATSForAP.ArchipelagoService:InitializeAPConnection prefix Peek",
            };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's biome check, its settlement start and its connect command", patches, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game has one player", patches, run.Patched);

            using (var proxy = new Proxy())
            {
                var connect = $"InitializeAPConnection(ws://127.0.0.1:{proxy.Port}, Mag, secret)";
                var attempt = $"AttemptInitializeAPConnection(ws://127.0.0.1:{proxy.Port}, Mag, secret)";
                var connecting = "Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag.";

                Section("against-the-storm: connecting on the world map");
                run = Start(proxy.Port);
                UnityPlayer.Play(3);
                Same("nothing before the world map", new string[0], World.Calls);
                var open = ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                Same("when the mod first looks a biome up, it does what ap.connect does, to the proxy over ws, and the mod looks then",
                    new[] { connect, Biome }, World.Calls);
                Check("the mod's answer is its own", open);
                Check("it says so", run.Log.Contains(connecting), string.Join(" | ", run.Log));
                Check("the mod is connected", ArchipelagoService.session != null);
                Same("and remembers Kastrel's address for the game profile", "ws://127.0.0.1:" + proxy.Port + " Mag", Saved);
                ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                Same("the next look is only the mod's", new[] { connect, Biome, Biome }, World.Calls);
                Settlement();
                Same("the settlement that follows is connected already", new[] { connect, Biome, Biome, "EnterGame()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Section("against-the-storm: connecting in a settlement");
                run = Start(proxy.Port);
                ArchipelagoService.EnterGame();
                Same("a settlement loaded from the main menu: nothing in the first moment, the mod sets it up", new[] { "EnterGame()" }, World.Calls);
                UnityPlayer.Play(1.5f);
                Same("then it connects, like a player who follows the mod's reminder", new[] { "EnterGame()", connect }, World.Calls);
                Check("it says so", run.Log.Contains(connecting), string.Join(" | ", run.Log));

                ArchipelagoService.session = null;
                Settlement();
                Same("the connection broke and the mod forgot it: the next settlement connects again",
                    new[] { "EnterGame()", connect, "EnterGame()", connect }, World.Calls);

                run = Start(proxy.Port);
                var own = ArchipelagoService.session = new ArchipelagoSession();
                Settlement();
                ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                Same("the player connected by hand: nothing", new[] { "EnterGame()", Biome }, World.Calls);
                Check("the session stays the player's", ReferenceEquals(own, ArchipelagoService.session));

                Section("against-the-storm: what the game profile remembers");
                run = Start(proxy.Port, url: "archipelago.gg:38281", slot: "Mag");
                Settlement();
                Same("the same slot at the real address, typed earlier: connected through Kastrel all the same", new[] { "EnterGame()", connect }, World.Calls);
                Same("and the profile remembers the proxy now", "ws://127.0.0.1:" + proxy.Port + " Mag", Saved);

                run = Start(proxy.Port, url: "archipelago.gg:38281", slot: "Other");
                Settlement();
                ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                Same("another slot: the profile is left alone", new[] { "EnterGame()", Biome }, World.Calls);
                Check("and the player is told to connect by hand",
                    run.Log.Contains("Warning: This game profile belongs to the slot Other, not Mag. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("what it remembers stays", "archipelago.gg:38281 Other", Saved);
                Check("the mod is not connected", ArchipelagoService.session == null);

                run = Start(proxy.Port);
                World.Broken = "ArchipelagoService.InitializeAPConnectionShortcut";
                Settlement();
                Same("what the profile remembers cannot be seen: ap.connect with the mod's own check", new[] { "EnterGame()", attempt, connect }, World.Calls);
                Check("which connects a new profile", ArchipelagoService.session != null && !run.Log.Contains(Refused), string.Join(" | ", run.Log));

                run = Start(proxy.Port, url: "archipelago.gg:38281", slot: "Mag");
                World.Broken = "ArchipelagoService.InitializeAPConnectionShortcut";
                Settlement();
                Same("and refuses one that remembers something else", new[] { "EnterGame()", attempt }, World.Calls);
                Check("the player is told", run.Log.Contains(Refused), string.Join(" | ", run.Log));

                run = Start(proxy.Port, url: "archipelago.gg:38281", slot: "Other");
                var typed = ArchipelagoService.InitializeAPConnectionShortcut();
                while (typed.MoveNext()) { }
                Same("the player's own ap.c is not held back", new[] { "InitializeAPConnection(archipelago.gg:38281, Other, null)" }, World.Calls);

                Section("against-the-storm: when it does not work");
                run = Start(proxy.Port);
                World.Broken = "ArchipelagoService.login";
                ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: ArchipelagoService.login is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("the session the failed login left behind is dropped, as ap.disconnect does", new[] { connect, "DisconnectFromGame()", Biome }, World.Calls);
                Check("so the mod knows it is not connected", ArchipelagoService.session == null);
                ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                Same("no second try on the same world map", 1, World.Calls.Count(c => c == connect));
                World.Broken = null;
                Settlement();
                Same("the settlement tries again", 2, World.Calls.Count(c => c == connect));
                Check("and connects", ArchipelagoService.session != null);

                run = Start(proxy.Port);
                Plugin.Instance = null;
                ArchipelagoService.EnterGame();
                UnityPlayer.Play(5);
                Same("it waits until the mod is up", new[] { "EnterGame()" }, World.Calls);
                Up();
                UnityPlayer.Play(0.5f);
                Same("and connects then", new[] { "EnterGame()", connect }, World.Calls);

                run = Start(proxy.Port);
                UnityEngine.Object.Destroy(Plugin.Instance);
                ArchipelagoService.HasReceivedBiome("Royal Woodlands");
                UnityPlayer.Play(25);
                Same("a mod object that was destroyed counts as not there", new[] { Biome }, World.Calls);
                Check("it does not wait forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            run = Start(World.ClosedPort());
            ArchipelagoService.HasReceivedBiome("Royal Woodlands");
            ArchipelagoService.HasReceivedBiome("Royal Woodlands");
            Same("Kastrel not running: nothing", new[] { Biome, Biome }, World.Calls);
            Same("and the player is told once to connect by hand", 1, run.Log.Count(l => l == NotRunning));
            Settlement();
            Same("again when a settlement starts", 2, run.Log.Count(l => l == NotRunning));
            ArchipelagoService.HasReceivedBiome("Royal Woodlands");
            Same("and once on the world map after it", 3, run.Log.Count(l => l == NotRunning));
            Mod();
            Plugin.Instance = null;
        }

        /// <summary>The game is started through Kastrel, with what the mod remembers for the game profile.</summary>
        static AdapterRun Start(int port, string url = "", string slot = "")
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Mod(url, slot);
            return run;
        }

        /// <summary>A settlement starts or is loaded, and a few seconds pass.</summary>
        static void Settlement()
        {
            ArchipelagoService.EnterGame();
            UnityPlayer.Play(3);
        }

        /// <summary>The mod as it is when the game starts: loaded, not connected.</summary>
        static void Mod(string url = "", string slot = "")
        {
            Up();
            ArchipelagoService.session = null;
            World.Static<AtsProfile>.Value = new AtsProfile { Url = url, Slot = slot };
        }

        /// <summary>The mod's plugin as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static void Up()
        {
            Plugin.Instance = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
        }

        static string Saved { get { return World.Static<AtsProfile>.Value.Url + " " + World.Static<AtsProfile>.Value.Slot; } }
    }
}
