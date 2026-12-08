// The ATLYSS adapter (Atlyss Archipelago), started like in the game: a moment after a character
// came into the world, it fills in the mod's connection data and does what F5 does.
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using AtlyssArchipelagoWIP;
using BepInEx.Configuration;
using UnityEngine.UI;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the game is doing, as far as the stand-in of the mod looks.</summary>
    sealed class AtlyssWorld
    {
        /// <summary>A character is in the world and its chat is up: the mod would take F5 now.</summary>
        public bool CharacterLoaded;
        /// <summary>How often Unity called the mod's Update.</summary>
        public int Frames;
    }

    static class Atlyss
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ATLYSS.Adapter);
        static readonly string[] Patch = { "AtlyssArchipelagoWIP.AtlyssArchipelagoPlugin:Update postfix After" };
        const string GaveUp = "Warning: Gave up waiting for the game. Connect in the game as usual.";
        static AtlyssWorld Game { get { return World.Static<AtlyssWorld>.Value; } }

        public static void Run()
        {
            Section("atlyss: the game starts");
            Mod();
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's Update, where it reads F5", Patch, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("joining somebody's server: the same, every player's game connects for itself", Patch, run.Patched);

            Section("atlyss: connecting once a character is in the world");
            using (var proxy = new Proxy())
            {
                var connect = $"TryConnect(ws://127.0.0.1:{proxy.Port}, Mag, secret)";

                var mod = Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Play(mod, 30);
                Same("in the main menu: nothing, however long", new string[0], World.Calls);
                Same("and the config keeps what the player typed", "archipelago.gg:38281", mod.cfgServer.Value);
                Same("nothing waits either", 0, UnityPlayer.Coroutines);

                Game.CharacterLoaded = true;
                Play(mod, 1);
                Same("a character comes into the world: nothing in the first moment", new string[0], World.Calls);
                Play(mod, 2);
                Same("then it does what F5 does, to the proxy over ws, with the data from the config", new[] { connect }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Same("the password is out of the config again", "", mod.cfgPassword.Value);
                Check("and not in its file", !File.ReadAllText(mod.cfgPassword.ConfigFile.ConfigFilePath).Contains("secret"));

                mod.connecting = false;
                Play(mod, 30);
                Same("the mod could not log in, or lost the connection later: that is left to the mod and to F5", new[] { connect }, World.Calls);

                mod.connected = true;
                Menu(mod);
                Play(mod, 5);
                Game.CharacterLoaded = true;
                Play(mod, 3);
                Same("back from the main menu, where the mod disconnects on purpose: connected again", new[] { connect, connect }, World.Calls);

                mod = Mod(tab: true);
                run = Start(mod, proxy.Port, 3);
                Same("the settings tab was opened: the mod reads its fields, so they are filled in too", new[] { connect }, World.Calls);
                Same("the server field", "ws://127.0.0.1:" + proxy.Port, mod.apServer.text);
                Same("the slot field", "Mag", mod.apSlot.text);
                Same("the password field", "secret", mod.apPassword.text);

                mod = Mod(tab: true);
                UnityEngine.Object.Destroy(mod.apServer);
                UnityEngine.Object.Destroy(mod.apPassword);
                run = Start(mod, proxy.Port, 3);
                Same("fields that are gone are left alone, and the mod is back at its config", new[] { connect }, World.Calls);
                Same("the field that was destroyed", "typed by hand", mod.apServer.text);

                mod = Mod();
                mod.connected = true;
                run = Start(mod, proxy.Port, 3);
                Same("already connected: nothing", new string[0], World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the config stays", "archipelago.gg:38281", mod.cfgServer.Value);

                mod = Mod();
                mod.connecting = true;
                run = Start(mod, proxy.Port, 3);
                Same("still connecting, the player was quicker with F5: nothing either", new string[0], World.Calls);

                mod = Mod();
                run = Start(mod, proxy.Port, 1);
                Menu(mod);
                Play(mod, 25);
                Same("the character is gone again at once: nothing", new string[0], World.Calls);
                Check("and the wait ends", run.Log.Contains(GaveUp) && UnityPlayer.Coroutines == 0, string.Join(" | ", run.Log));
                Game.CharacterLoaded = true;
                Play(mod, 3);
                Same("the next one is connected", new[] { connect }, World.Calls);

                mod = Mod();
                run = Start(mod, proxy.Port, 1);
                Menu(mod);
                Play(mod, 1);
                Game.CharacterLoaded = true;
                Play(mod, 5);
                Same("out and in again within the wait: connected once", new[] { connect }, World.Calls);

                mod = Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                Game.CharacterLoaded = true;
                World.Broken = "AtlyssArchipelagoPlugin.TryConnect";
                Play(mod, 30);
                Same("an error in the mod is reported with its own message, once",
                    new[] { "Error: Could not connect: InvalidOperationException: AtlyssArchipelagoPlugin.TryConnect is broken. Connect in the game as usual." },
                    run.Log.Where(l => l.StartsWith("Error")));
                Same("the password does not stay in the config then either", "", mod.cfgPassword.Value);

                mod = Mod();
                run = new AdapterRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "AtlyssArchipelagoPlugin.CanConnectNow";
                Play(mod, 30);
                Same("so is one in the mod's own test for F5",
                    new[] { "Error: Could not connect: InvalidOperationException: AtlyssArchipelagoPlugin.CanConnectNow is broken. Connect in the game as usual." },
                    run.Log.Where(l => l.StartsWith("Error")));
                Check("and the mod's Update goes on, frame by frame", Game.Frames > 500, Game.Frames.ToString());
                World.Broken = null;
                Game.CharacterLoaded = true;
                Play(mod, 30);
                Same("after that nothing more is tried in this game", new string[0], World.Calls);

                mod = Mod();
                run = Start(mod, proxy.Port, 1);
                World.Broken = "AtlyssArchipelagoPlugin.CanConnectNow";
                Play(mod, 1);
                World.Broken = null;
                Play(mod, 5);
                Same("the same while it waits: nothing more either", new string[0], World.Calls);
                Same("said once", 1, run.Log.Count(l => l.StartsWith("Error")));

                mod = Mod();
                run = Start(mod, proxy.Port, 1);
                World.Broken = "AtlyssArchipelagoPlugin.CanConnectNow";
                Play(mod, 30);
                Check("and the wait ends with the reason",
                    run.Log.Contains("Warning: Gave up waiting for the game (InvalidOperationException: AtlyssArchipelagoPlugin.CanConnectNow is broken). Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var alone = Mod();
            var stopped = Start(alone, World.ClosedPort(), 3);
            Same("Kastrel not running: nothing", new string[0], World.Calls);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Same("the config keeps what the player typed", "archipelago.gg:38281", alone.cfgServer.Value);
            Play(alone, 30);
            Same("told once", 1, stopped.Log.Count(l => l.StartsWith("Warning")));

            alone = Mod();
            new AdapterRun(Adapter, null);
            Game.CharacterLoaded = true;
            Play(alone, 3);
            Same("not started by Kastrel: F5 stays the player's", new string[0], World.Calls);
        }

        /// <summary>The game is started through Kastrel and a character comes into the world; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(AtlyssArchipelagoPlugin mod, int port, float seconds)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Game.CharacterLoaded = true;
            Play(mod, seconds);
            return run;
        }

        /// <summary>Time passes, and Unity calls the mod's Update every frame.</summary>
        static void Play(AtlyssArchipelagoPlugin mod, float seconds)
        {
            for (var end = UnityPlayer.Clock + seconds; UnityPlayer.Clock < end;)
            {
                UnityPlayer.Play(UnityPlayer.Frame);
                World.Unity(mod, "Update");
            }
        }

        /// <summary>The player quits to the main menu: the character is gone, and the mod disconnects.</summary>
        static void Menu(AtlyssArchipelagoPlugin mod)
        {
            Game.CharacterLoaded = false;
            mod.connected = false;
            mod.connecting = false;
        }

        /// <summary>
        /// The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not
        /// run), in the main menu, with the config a player left behind. With <paramref name="tab"/>
        /// the Archipelago tab of the settings was opened, which makes the mod's input fields.
        /// </summary>
        static AtlyssArchipelagoPlugin Mod(bool tab = false)
        {
            World.Static<AtlyssWorld>.Value = new AtlyssWorld();
            var mod = (AtlyssArchipelagoPlugin)RuntimeHelpers.GetUninitializedObject(typeof(AtlyssArchipelagoPlugin));
            var path = Path.Combine(AppContext.BaseDirectory, "atlyss", "com.blitz.atlyss.ap.cfg");
            if (File.Exists(path)) File.Delete(path);
            var config = new ConfigFile(path, false);
            mod.cfgServer = config.Bind("Connection", "Server", "archipelago.gg:38281");
            mod.cfgSlot = config.Bind("Connection", "Slot", "Player");
            mod.cfgPassword = config.Bind("Connection", "Password", "");
            if (tab)
            {
                mod.apServer = new InputField { text = "typed by hand" };
                mod.apSlot = new InputField { text = "typed by hand" };
                mod.apPassword = new InputField { text = "typed by hand" };
            }
            return mod;
        }
    }
}
