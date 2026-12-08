// The Bomb Rush Cyberfunk adapter, started like in the game: when the player clicks the
// Archipelago button next to a save and the mod opens its menu, it does what the menu's check
// mark does.
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Archipelago.BRC;
using Archipelago.BRC.Components;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What the multiworld answers to a login. The mod's own types have no place for it.</summary>
    enum BrcServer
    {
        Accepts,
        Refuses
    }

    static class BombRushCyberfunk
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.BRC.Adapter);

        public static void Run()
        {
            var patched = new[] { "Archipelago.BRC.UIManager:ShowMenu postfix After" };

            Section("bomb-rush-cyberfunk: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's menu", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter: the game is single-player, every game connects", patched, run.Patched);

            Section("bomb-rush-cyberfunk: connecting from the mod's menu");
            using (var proxy = new Proxy())
            {
                string Connect(int save) { return $"Connect({save}, Mag, ws://127.0.0.1:{proxy.Port}, secret)"; }

                var mod = Mod();
                run = Start(proxy.Port);
                Same("nothing before the player picked a save", new string[0], World.Calls);
                Click(mod, 1, APSlotButton.SlotState.NoData);
                Same("nothing in the first moment, so the menu is drawn first", new[] { "ShowMenu(1)" }, World.Calls);
                UnityPlayer.Play(0.5f);
                Same("then it does what the check mark does, for that save, to the proxy over ws", new[] { "ShowMenu(1)", Connect(1) }, World.Calls);
                Check("and says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));
                Check("without a warning", !run.Log.Any(l => !l.StartsWith("Info")), string.Join(" | ", run.Log));

                mod = Mod();
                Start(proxy.Port);
                Click(mod, 0, APSlotButton.SlotState.YesData);
                UnityPlayer.Play(0.5f);
                Same("a save that has randomizer data already: the same, for that save", new[] { "ShowMenu(0)", Connect(0) }, World.Calls);

                mod = Mod();
                mod.Multiworld.Authenticated = true;
                run = Start(proxy.Port);
                Click(mod, 1, APSlotButton.SlotState.Connected);
                UnityPlayer.Play(0.5f);
                Same("already connected: nothing", new[] { "ShowMenu(1)" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                mod = Mod();
                run = Start(proxy.Port);
                Click(mod, 2, APSlotButton.SlotState.Vanilla);
                UnityPlayer.Play(0.5f);
                Same("a save made without Archipelago, for which the mod opens no menu: nothing", new[] { "ShowMenu(2)" }, World.Calls);
                Check("and nothing to say", !run.Log.Any(l => l.Contains("Connecting")), string.Join(" | ", run.Log));

                mod = Mod();
                World.Static<BrcServer>.Value = BrcServer.Refuses;
                run = Start(proxy.Port);
                Click(mod, 0, APSlotButton.SlotState.NoData);
                UnityPlayer.Play(0.5f);
                Same("a login the multiworld refuses is tried once", new[] { "ShowMenu(0)", Connect(0) }, World.Calls);
                Check("and the player is pointed to the mod's menu", run.Log.Contains("Warning: The mod could not connect. Its menu shows the reason."), string.Join(" | ", run.Log));
                Click(mod, 2, APSlotButton.SlotState.Vanilla);
                UnityPlayer.Play(0.5f);
                Same("a save made without Archipelago is not connected in place of the one before", new[] { "ShowMenu(0)", Connect(0), "ShowMenu(2)" }, World.Calls);
                World.Static<BrcServer>.Value = BrcServer.Accepts;
                Click(mod, 0, APSlotButton.SlotState.Disconnected);
                UnityPlayer.Play(0.5f);
                Same("the next click on the save tries again", new[] { "ShowMenu(0)", Connect(0), "ShowMenu(2)", "ShowMenu(0)", Connect(0) }, World.Calls);

                mod = Mod();
                Start(proxy.Port);
                Click(mod, 1, APSlotButton.SlotState.NoData);
                UnityPlayer.Play(0.5f);
                // quit to the main menu: the mod disconnects and forgets the save
                mod.Multiworld.Authenticated = false;
                mod.UIManager.connectingSlot = -1;
                Click(mod, 1, APSlotButton.SlotState.YesData);
                UnityPlayer.Play(0.5f);
                Same("back in the main menu after playing, where the mod disconnects on purpose: connected again with the next click",
                    new[] { "ShowMenu(1)", Connect(1), "ShowMenu(1)", Connect(1) }, World.Calls);

                mod = Mod();
                Core.Instance = null;
                Start(proxy.Port);
                Click(mod, 1, APSlotButton.SlotState.NoData);
                UnityPlayer.Play(2);
                Same("it waits until the mod is up", new[] { "ShowMenu(1)" }, World.Calls);
                Core.Instance = mod;
                UnityPlayer.Play(0.5f);
                Same("and connects then", new[] { "ShowMenu(1)", Connect(1) }, World.Calls);

                mod = Mod();
                Core.Instance = null;
                run = Start(proxy.Port);
                Click(mod, 1, APSlotButton.SlotState.NoData);
                UnityPlayer.Play(10);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                mod = Mod();
                UnityEngine.Object.Destroy(mod);
                Start(proxy.Port);
                Click(mod, 1, APSlotButton.SlotState.NoData);
                UnityPlayer.Play(10);
                Same("a mod object that was destroyed counts as not there", new[] { "ShowMenu(1)" }, World.Calls);

                mod = Mod();
                run = Start(proxy.Port);
                World.Broken = "Multiworld.Connect";
                Click(mod, 1, APSlotButton.SlotState.NoData);
                UnityPlayer.Play(0.5f);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Multiworld.Connect is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var offline = Mod();
            var stopped = Start(World.ClosedPort());
            Click(offline, 1, APSlotButton.SlotState.NoData);
            UnityPlayer.Play(0.5f);
            Same("Kastrel not running: nothing", new[] { "ShowMenu(1)" }, World.Calls);
            Same("the menu keeps its save", 1, offline.UIManager.connectingSlot);
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Core.Instance = null;
        }

        /// <summary>The game is started through Kastrel and the main menu with its saves is up.</summary>
        static AdapterRun Start(int port)
        {
            return new AdapterRun(Adapter, AdapterRun.Connection(port));
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run), not connected.</summary>
        static Core Mod()
        {
            var mod = (Core)RuntimeHelpers.GetUninitializedObject(typeof(Core));
            mod.UIManager = new UIManager { connectingSlot = -1 };
            mod.Multiworld = new Multiworld();
            Core.Instance = mod;
            World.Static<BrcServer>.Value = BrcServer.Accepts;
            return mod;
        }

        /// <summary>The player clicks the Archipelago button next to a save.</summary>
        static void Click(Core mod, int save, APSlotButton.SlotState state)
        {
            var button = new APSlotButton { slot = save };
            typeof(APSlotButton).GetField("currentState", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(button, state);
            mod.UIManager.ShowMenu(button);
        }
    }
}
