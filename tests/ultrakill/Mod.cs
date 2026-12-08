// Stand-ins for the types of the Archipelago mod for ULTRAKILL that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe ultrakill ArchipelagoULTRAKILL.Core`). Their bodies record what the adapter did.
// What the game would know (the scene, the save file) is kept in World.Static<UltrakillSave>.
using System.Collections;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;
using UnityEngine;

namespace ArchipelagoULTRAKILL
{
    public class Core : BepInEx.BaseUnityPlugin
    {
        public static Multiworld mw;
        public static Data data;

        public static bool? TestMode { get; internal set; }

        public static bool DataExists()
        {
            World.Use("Core.DataExists");
            return World.Static<UltrakillSave>.Value.Randomized;
        }
    }

    public class Data
    {
        public string host_name;
        public string slot_name;
        public string password;
    }

    public class Multiworld : MonoBehaviour
    {
        public static bool Authenticated;

        public IEnumerator Connect()
        {
            World.Use("Multiworld.Connect");
            World.Log("Connect", Core.data.host_name, Core.data.slot_name, Core.data.password);
            yield break;
        }

        public static bool ConnectBK()
        {
            World.Log("ConnectBK", Core.data.host_name, Core.data.slot_name, Core.data.password);
            return true;
        }
    }

    public class UIManager : MonoBehaviour
    {
        public static GameObject menuIcon;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CreateMenuUI()
        {
            World.Log("CreateMenuUI");
        }
    }
}

namespace ArchipelagoULTRAKILL.Config
{
    public static class PlayerConfig
    {
        public static PluginConfig.API.Fields.BoolField hintMode;
    }
}

// PluginConfigurator, the options menu the mod builds its pages with (another mod, not downloaded
// by the build, so not compared either).
namespace PluginConfig.API
{
    [FromGame]
    public abstract class ConfigField
    {
    }
}

namespace PluginConfig.API.Fields
{
    [FromGame]
    public class BoolField : ConfigField
    {
        public bool value { get; set; }
    }
}

/// <summary>ULTRAKILL's base for its one-of-a-kind objects (the game's Assembly-CSharp).</summary>
[FromGame]
public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoSingleton<T>
{
}

/// <summary>ULTRAKILL's scene loader; the mod asks it which scene is up.</summary>
[FromGame]
public class SceneHelper : MonoSingleton<SceneHelper>
{
    public static string CurrentScene { get { return World.Static<UltrakillSave>.Value.Scene; } }
}

/// <summary>ULTRAKILL's save files.</summary>
[FromGame]
public static class GameProgressSaver
{
    public static bool GetTutorial()
    {
        World.Use("GameProgressSaver.GetTutorial");
        return World.Static<UltrakillSave>.Value.Tutorial;
    }

    public static bool GetIntro()
    {
        return World.Static<UltrakillSave>.Value.Intro;
    }
}
