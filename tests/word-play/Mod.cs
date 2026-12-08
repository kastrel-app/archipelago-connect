// Stand-ins for the types of the Archipelago mod for Word Play that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe word-play WPArchipelagoMod.Mod`). Their bodies do what the mod does on the title
// screen, as far as the adapter sees it, and record what the adapter did.
using System.Runtime.CompilerServices;
using Archipelago.MultiClient.Net;
using Kastrel.Connect.Tests;
using UnityEngine.SceneManagement;

namespace WPArchipelagoMod
{
    public enum SceneType
    {
        Title,
        Game
    }

    public class Mod : BepInEx.BaseUnityPlugin
    {
        internal static ArchipelagoSession Session;

        public static SceneType CurrentScene;

        private int attempt = 0;

        /// <summary>The mod's scene callback: skips the first two scene changes, then builds its panel on the title screen unless connected.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void SetUpTitleScreenUI(Scene ignoreMe, Scene s)
        {
            World.Log("SetUpTitleScreenUI", s.name);
            WordPlayScene.Clear();
            if (s.name == "Game")
            {
                CurrentScene = SceneType.Game;
                return;
            }
            CurrentScene = SceneType.Title;
            attempt++;
            if (attempt <= 2 || Session != null) return;
            WordPlayScene.BuildPanel();
        }

        /// <summary>The Connect button: reads the four fields and connects to Host + ":" + Port.</summary>
        public static void ConnectToMultiworld()
        {
            World.Use("Mod.ConnectToMultiworld");
            World.Log("ConnectToMultiworld", WordPlayScene.Text("Host") + ":" + WordPlayScene.Text("Port"), WordPlayScene.Text("Slot"), WordPlayScene.Text("Password"));
            Session = (ArchipelagoSession)RuntimeHelpers.GetUninitializedObject(typeof(ArchipelagoSession));
        }
    }
}

namespace UnityEngine.SceneManagement
{
    /// <summary>A scene, as Unity hands it to scene callbacks.</summary>
    [FromGame]
    public struct Scene
    {
        public string name { get; set; }
    }
}

namespace TMPro
{
    /// <summary>TextMesh Pro's text field (the game's Unity.TextMeshPro).</summary>
    [FromGame]
    public class TMP_InputField : UnityEngine.UI.Selectable
    {
        public string text { get; set; }
    }
}
