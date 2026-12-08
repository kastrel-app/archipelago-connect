// The SUPERHOT adapter (SuperhotArchipelago), started like in the game: the mod connects by itself
// as it starts, with its saved settings, and the adapter has put Kastrel's there just before.
using System;
using System.Linq;
using SuperhotArchipelago.Core;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What UserData/MelonPreferences.cfg holds for the mod.</summary>
    static class SuperhotSettings
    {
        public static string Server, Slot, Password;
        public static bool Enabled;

        public static void Set(string server, string slot, string password, bool enabled)
        {
            Server = server;
            Slot = slot;
            Password = password;
            Enabled = enabled;
        }
    }

    static class Superhot
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.SUPERHOT.Adapter);
        const string Load = "SuperhotArchipelago.Core.Config:Load postfix AfterLoad";

        public static void Run()
        {
            Section("superhot: the game starts");
            SuperhotSettings.Set("archipelago.gg:38281", "Neo", "", true);
            var run = new MelonRun(Adapter, null, new Mod());
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Contains("Msg: Not started by Kastrel with Archipelago on. Nothing to do."), string.Join(" | ", run.Log));
            Same("the mod connects with what it saved", new[] { "Connect(archipelago.gg:38281, Neo, null)" }, World.Calls);

            Section("superhot: connecting as the mod starts");
            using (var proxy = new Proxy())
            {
                var connect = new[] { "Config.Save()", $"Connect(ws://127.0.0.1:{proxy.Port}, Mag, secret)" };

                SuperhotSettings.Set("archipelago.gg:38281", "Neo", "", true);
                run = new MelonRun(Adapter, AdapterRun.Connection(proxy.Port), new Mod());
                Same("the mod's settings, as soon as it has read them", new[] { Load }, run.Patched);
                Same("what the app's Connect does, with Kastrel's data, and the mod's own start connects to the proxy over ws", connect, World.Calls);
                run.Play(30);
                Same("and nothing more while the game runs", connect, World.Calls);
                Check("saved as the app saves them", SuperhotSettings.Server == "ws://127.0.0.1:" + proxy.Port && SuperhotSettings.Slot == "Mag" && SuperhotSettings.Password == "secret" && SuperhotSettings.Enabled);
                Check("and it says so", run.Log.Contains("Msg: Ready to connect through 127.0.0.1:" + proxy.Port + " as Mag.") && run.Log.Contains("Msg: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                SuperhotSettings.Set("", "", "", true);
                new MelonRun(Adapter, AdapterRun.Connection(proxy.Port), new Mod());
                Same("nothing saved yet: the same", connect, World.Calls);

                SuperhotSettings.Set("archipelago.gg:38281", "Neo", "", false);
                new MelonRun(Adapter, AdapterRun.Connection(proxy.Port), new Mod());
                Same("Archipelago mode switched off in the game: on again, as the app's Connect does", connect, World.Calls);

                new MelonRun(Adapter, AdapterRun.Connection(proxy.Port, role: "join"), new Mod());
                Same("a game for one player: the role does not matter", connect, World.Calls);

                run = new MelonRun(Adapter, AdapterRun.Connection(proxy.Port));
                World.Broken = "Config.Save";
                new Mod().OnInitializeMelon();
                Check("an error in the mod is reported with its own message, and the mod starts on",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Config.Save is broken. Connect in the game as usual.")
                    && World.Calls.Last().StartsWith("Connect("), string.Join(" | ", run.Log.Concat(World.Calls)));
            }

            SuperhotSettings.Set("archipelago.gg:38281", "Neo", "", true);
            var stopped = new MelonRun(Adapter, AdapterRun.Connection(World.ClosedPort()), new Mod());
            Same("Kastrel not running: nothing is patched", new string[0], stopped.Patched);
            Same("and the mod connects with what it saved", new[] { "Connect(archipelago.gg:38281, Neo, null)" }, World.Calls);
            Check("the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            MelonRun.Stop();
        }
    }
}
