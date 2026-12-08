// The Word Play adapter, started like in the game: when the mod has built its Archipelago panel on
// the title screen, it fills in the panel's fields and does what its Connect button does.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using TMPro;
using UnityEngine.SceneManagement;
using WPArchipelagoMod;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>
    /// The title screen's objects by path, in place of Unity's GameObject.Find, which the stand-in
    /// of Unity does not have. The adapter finds it under the name UnityEngine.GameObject (see Run).
    /// </summary>
    sealed class WordPlayObject
    {
        readonly TMP_InputField field;

        WordPlayObject(TMP_InputField field)
        {
            this.field = field;
        }

        public static object Find(string name)
        {
            WordPlayObject found;
            return WordPlayScene.Objects.TryGetValue(name, out found) ? found : null;
        }

        public object GetComponent(Type type)
        {
            return type.IsInstanceOfType(field) ? field : null;
        }

        internal static WordPlayObject Of(TMP_InputField field)
        {
            return new WordPlayObject(field);
        }
    }

    /// <summary>What the mod puts on the title screen: its panel with four fields.</summary>
    static class WordPlayScene
    {
        public const string Panel = "Canvas - Main/Title Screen/Archipelago Panel/Options/";
        public static readonly Dictionary<string, WordPlayObject> Objects = new Dictionary<string, WordPlayObject>();
        static readonly Dictionary<string, TMP_InputField> fields = new Dictionary<string, TMP_InputField>();

        /// <summary>A new scene: the old one's objects are gone.</summary>
        public static void Clear()
        {
            Objects.Clear();
            fields.Clear();
        }

        public static void BuildPanel()
        {
            foreach (var name in new[] { "Host", "Port", "Password", "Slot" })
            {
                var field = new UnityEngine.GameObject(name).AddComponent<TMP_InputField>();
                field.text = name == "Host" ? "archipelago.gg" : "";
                fields[name] = field;
                Objects[Panel + name] = WordPlayObject.Of(field);
            }
        }

        public static string Text(string name)
        {
            return fields[name].text;
        }
    }

    // not "WordPlay": that would hide the adapter's namespace Kastrel.Connect.WordPlay in here
    static class WordPlayGame
    {
        static readonly Type Adapter = typeof(Kastrel.Connect.WordPlay.Adapter);

        public static void Run()
        {
            // the adapter's own copy of the kit looks GameObject up by name; here that is the scene above
            var types = (Dictionary<string, Type>)Adapter.Assembly.GetType("Kastrel.Connect.Kit.Ref")
                .GetField("types", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            types["UnityEngine.GameObject"] = typeof(WordPlayObject);

            Section("word-play: the game starts");
            var run = new AdapterRun(Adapter, null);
            Same("not started by Kastrel: nothing is patched", new string[0], run.Patched);
            Check("and it says so", run.Log.Any(l => l.Contains("Nothing to do")), string.Join(" | ", run.Log));

            var patched = new[] { "WPArchipelagoMod.Mod:SetUpTitleScreenUI postfix After" };
            run = new AdapterRun(Adapter, AdapterRun.Connection(5000));
            Same("started by Kastrel: the mod's scene callback", patched, run.Patched);
            Check("and it says where it connects", run.Log.Contains("Info: Ready to connect through 127.0.0.1:5000 as Mag."), string.Join(" | ", run.Log));

            run = new AdapterRun(Adapter, AdapterRun.Connection(5000, role: "join"));
            Same("the role does not matter, the game has one player", patched, run.Patched);


            Section("word-play: connecting from the title screen");
            using (var proxy = new Proxy())
            {
                var connect = $"ConnectToMultiworld(ws://127.0.0.1:{proxy.Port}, Mag, secret)";

                run = Start(proxy.Port);
                Same("the first two scene changes: the mod builds nothing, so nothing waits", 0, UnityPlayer.Coroutines);
                Title();
                UnityPlayer.Play(0.2f);
                Same("nothing in the first moment, so the title screen can finish loading", new[] { "SetUpTitleScreenUI(Title)" }, World.Calls);
                UnityPlayer.Play(1);
                Same("then it fills in the panel and does what the Connect button does, to the proxy over ws",
                    new[] { "SetUpTitleScreenUI(Title)", connect }, World.Calls);
                Same("the fields show what was used", new[] { "ws://127.0.0.1", proxy.Port.ToString(), "secret", "Mag" },
                    new[] { "Host", "Port", "Password", "Slot" }.Select(WordPlayScene.Text));
                Check("and it says so", run.Log.Contains("Info: Connecting to 127.0.0.1:" + proxy.Port + " as Mag."), string.Join(" | ", run.Log));

                World.Calls.Clear();
                mod.SetUpTitleScreenUI(default(Scene), new Scene { name = "Game" });
                Same("in the game itself: nothing waits", 0, UnityPlayer.Coroutines);
                Title();
                UnityPlayer.Play(2);
                Same("back on the title screen, still connected: nothing", new[] { "SetUpTitleScreenUI(Game)", "SetUpTitleScreenUI(Title)" }, World.Calls);
                Check("and it says so", run.Log.Contains("Info: The mod is connected already."), string.Join(" | ", run.Log));

                Start(proxy.Port);
                Title();
                Mod.Session = Session();
                UnityPlayer.Play(2);
                Same("the player pressed Connect first and it is still connecting: nothing", new[] { "SetUpTitleScreenUI(Title)" }, World.Calls);

                Start(proxy.Port);
                Title();
                UnityPlayer.Play(2);
                Mod.Session = null;
                World.Calls.Clear();
                Title();
                UnityPlayer.Play(2);
                Same("the connection failed and the title screen loads again: it connects again",
                    new[] { "SetUpTitleScreenUI(Title)", connect }, World.Calls);

                Start(proxy.Port);
                Title();
                WordPlayScene.Clear();
                UnityPlayer.Play(1);
                Same("it waits until the panel is there", new[] { "SetUpTitleScreenUI(Title)" }, World.Calls);
                WordPlayScene.BuildPanel();
                UnityPlayer.Play(0.5f);
                Same("and connects then", new[] { "SetUpTitleScreenUI(Title)", connect }, World.Calls);

                run = Start(proxy.Port);
                Title();
                WordPlayScene.Clear();
                UnityPlayer.Play(10);
                Check("not forever", run.Log.Contains("Warning: Gave up waiting for the game. Connect in the game as usual."), string.Join(" | ", run.Log));

                run = Start(proxy.Port);
                World.Broken = "Mod.ConnectToMultiworld";
                Title();
                UnityPlayer.Play(2);
                Check("an error in the mod is reported with its own message",
                    run.Log.Contains("Error: Could not connect: InvalidOperationException: Mod.ConnectToMultiworld is broken. Connect in the game as usual."), string.Join(" | ", run.Log));
            }

            var stopped = Start(World.ClosedPort());
            Title();
            UnityPlayer.Play(2);
            Same("Kastrel not running: nothing", new[] { "SetUpTitleScreenUI(Title)" }, World.Calls);
            Same("the panel keeps what it had", "archipelago.gg", WordPlayScene.Text("Host"));
            Check("and the player is told to connect by hand", stopped.Log.Contains("Warning: Kastrel is not running. Connect in the game as usual."), string.Join(" | ", stopped.Log));
            Mod.Session = null;
        }

        /// <summary>The mod as BepInEx made it (its constructor needs BepInEx's loader, which the tests do not run).</summary>
        static Mod mod;

        /// <summary>
        /// The game is started through Kastrel, not connected, and goes through the two scene
        /// changes the mod skips. Calls from then on are recorded.
        /// </summary>
        static AdapterRun Start(int port)
        {
            var run = new AdapterRun(Adapter, AdapterRun.Connection(port));
            Mod.Session = null;
            WordPlayScene.Clear();
            mod = (Mod)RuntimeHelpers.GetUninitializedObject(typeof(Mod));
            mod.SetUpTitleScreenUI(default(Scene), new Scene { name = "Splash" });
            mod.SetUpTitleScreenUI(default(Scene), new Scene { name = "Title" });
            World.Calls.Clear();
            return run;
        }

        /// <summary>The title screen loads.</summary>
        static void Title()
        {
            mod.SetUpTitleScreenUI(default(Scene), new Scene { name = "Title" });
        }

        static ArchipelagoSession Session()
        {
            return (ArchipelagoSession)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoSession));
        }
    }
}
