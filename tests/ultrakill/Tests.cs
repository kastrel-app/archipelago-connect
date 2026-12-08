// The ULTRAKILL adapter, started like in the game: when the mod has built its part of the main
// menu, it does what the CONNECT button on the mod's PLAYER SETTINGS page does.
using System;
using System.Linq;
using ArchipelagoULTRAKILL;
using ArchipelagoULTRAKILL.Config;
using PluginConfig.API.Fields;
using UnityEngine;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the game knows and the stand-ins have no member for: the scene and the save file in use.</summary>
    sealed class UltrakillSave
    {
        public string Scene = "Main Menu";
        /// <summary>The save file has the mod's archipelago.json.</summary>
        public bool Randomized;
        public bool Tutorial;
        public bool Intro;
    }

    static class Ultrakill
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.ULTRAKILL.Adapter);
        const string Patch = "ArchipelagoULTRAKILL.UIManager:CreateMenuUI postfix After";

        public static void Run()
        {
            Section("ultrakill: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's main menu", new[] { Patch }, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game has one player", new[] { Patch }, run.Patched);

            Section("ultrakill: connecting from the main menu");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "CreateMenuUI()", $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };

                run = Start(proxy.Port, 1);
                Same("nothing in the first moment, so the menu can finish loading", new[] { "CreateMenuUI()" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then, on a new save file, it does what the connect button does, to the proxy over ws", connect, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                Start(proxy.Port, 3, () => Menu(randomized: true, tutorial: true, intro: true));
                Same("a save file of the randomizer: the same", connect, World.Calls);
                Same("the address the menu had is replaced", "ws://127.0.0.1:" + proxy.Port, Core.data.host_name);

                run = new AdapterRun(Adapter, "{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + proxy.Port + ",\"slot\":\"Mag\",\"game\":\"ULTRAKILL\",\"role\":\"host\"}");
                Menu();
                UIManager.CreateMenuUI();
                UnityPlayer.Play(3);
                Same("no password: none, as the button leaves it", new[] { "CreateMenuUI()", $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, null)" }, World.Calls);

                run = Start(proxy.Port, 3, () => Menu(connected: true));
                Same("already connected: nothing", new[] { "CreateMenuUI()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));
                Same("the save file keeps its address", "typed by hand", Core.data.host_name);

                run = Start(proxy.Port, 3);
                UIManager.CreateMenuUI();
                UnityPlayer.Play(3);
                Same("the main menu again after another save file was picked, where the mod disconnects on purpose: connected again",
                    connect.Concat(connect).ToArray(), World.Calls);

                Section("ultrakill: what the connect button refuses");
                run = Start(proxy.Port, 3, () => Menu(randomized: true, tutorial: true, test: true));
                Same("a save file in test mode: nothing", new[] { "CreateMenuUI()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: This save file is in the mod's test mode. Nothing to do."), string.Join(" | ", run.Log));

                Start(proxy.Port, 3, () => Menu(test: null));
                Same("test mode still open for a new save file: connected", connect, World.Calls);

                run = Start(proxy.Port, 3, () => Menu(scene: "Level 0-1"));
                Same("in a level by now: nothing", new[] { "CreateMenuUI()" }, World.Calls);
                Check("and it says so", run.Log.Any(l => l.StartsWith("Info: Not in the main menu any more.")), string.Join(" | ", run.Log));

                const string played = "Warning: This save file was played without Archipelago. Select a new save file and it connects.";
                run = Start(proxy.Port, 3, () => Menu(tutorial: true));
                Same("a save file played without the randomizer: nothing, connecting would overwrite it", new[] { "CreateMenuUI()" }, World.Calls);
                Check("and the player is told what to do", run.Log.Contains(played), string.Join(" | ", run.Log));
                Same("and its data is left alone", "typed by hand", Core.data.host_name);

                run = Start(proxy.Port, 3, () => Menu(intro: true));
                Same("one that only saw the intro: nothing either", new[] { "CreateMenuUI()" }, World.Calls);
                Check("with the same message", run.Log.Contains(played), string.Join(" | ", run.Log));

                Start(proxy.Port, 3, () => Menu(tutorial: true, hint: true));
                Same("hint mode, set in the mod's menu: connected the way the button does then, whatever the save file",
                    new[] { "CreateMenuUI()", $"ConnectBK(ws://127.0.0.1:{proxy.Port}, Mag, secret)" }, World.Calls);

                run = Start(proxy.Port, 3, () => Menu(randomized: true, tutorial: true, hint: true));
                Same("hint mode on a save file of the randomizer: nothing", new[] { "CreateMenuUI()" }, World.Calls);
                Check("and it says so", run.Log.Contains("Warning: Hint mode is on, but this save file has randomizer data. Connect in the game as usual."), string.Join(" | ", run.Log));

                Section("ultrakill: the mod is not ready, or fails");
                Start(proxy.Port, 5, () => { Menu(); Core.mw = null; });
                Same("it waits until the mod made its object", new[] { "CreateMenuUI()" }, World.Calls);
                Core.mw = new GameObject("Archipelago").AddComponent<Multiworld>();
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                Start(proxy.Port, 5, () => { Menu(); UIManager.menuIcon = null; });
                Same("and until its logo is in the menu", new[] { "CreateMenuUI()" }, World.Calls);
                UIManager.menuIcon = new GameObject("Archipelago Logo");
                UnityPlayer.Play(0.5f);
                Same("and connects then", connect, World.Calls);

                run = Start(proxy.Port, 25, () => { Menu(); Core.mw = null; });
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("and nothing was done", new[] { "CreateMenuUI()" }, World.Calls);

                run = Start(proxy.Port, 25, () => { Menu(); UnityEngine.Object.Destroy(UIManager.menuIcon); });
                Same("a logo of a menu that is gone counts as not there", new[] { "CreateMenuUI()" }, World.Calls);

                run = Start(proxy.Port, 0, () => { Menu(); World.Broken = "Multiworld.Connect"; });
                UnityPlayer.Play(3);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Multiworld.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = Start(proxy.Port, 0, () => { Menu(); World.Broken = "GameProgressSaver.GetTutorial"; });
                UnityPlayer.Play(3);
                Check("and so is one in the game", run.Log.Contains("Error: Could not connect: InvalidOperationException: GameProgressSaver.GetTutorial is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
                Same("before anything was changed", "typed by hand", Core.data.host_name);
            }

            var stopped = Start(World.ClosedPort(), 3, () => Menu(tutorial: true));
            Same("Kastrel not running: nothing", new[] { "CreateMenuUI()" }, World.Calls);
            Same("with one message only, to connect by hand", new[] { "Warning: Kastrel is not running. Connect in the game as usual." }, stopped.Log.Where(l => l.StartsWith("Warning")));
            Same("the save file keeps its address", "typed by hand", Core.data.host_name);
            Core.mw = null;
            UIManager.menuIcon = null;
        }

        /// <summary>The game is started through Kastrel and the mod builds its main menu; then <paramref name="seconds"/> pass.</summary>
        static AdapterRun Start(int port, float seconds, Action menu = null)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            (menu ?? (() => Menu()))();
            UIManager.CreateMenuUI();
            UnityPlayer.Play(seconds);
            return run;
        }

        /// <summary>The mod and the game as they are when the main menu has loaded; without arguments, on a new save file.</summary>
        static void Menu(bool connected = false, bool randomized = false, bool tutorial = false, bool intro = false, bool hint = false, bool? test = false, string scene = "Main Menu")
        {
            World.Static<UltrakillSave>.Value = new UltrakillSave { Scene = scene, Randomized = randomized, Tutorial = tutorial, Intro = intro };
            Core.mw = new GameObject("Archipelago").AddComponent<Multiworld>();
            Core.data = new Data { host_name = "typed by hand", slot_name = "V1", password = "" };
            Core.TestMode = test;
            Multiworld.Authenticated = connected;
            UIManager.menuIcon = new GameObject("Archipelago Logo");
            PlayerConfig.hintMode = new BoolField { value = hint };
        }
    }
}
