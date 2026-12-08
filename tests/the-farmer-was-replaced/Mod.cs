// Stand-ins for the types of the Archipelago mod for The Farmer Was Replaced that its adapter uses,
// with the mod's own names and signatures (checked against the newest version by the build; see
// `describe the-farmer-was-replaced com.seadoggie.TFWRArchipelago.UI.ArchipelagoSettingsGUI`).
// Their bodies record what the adapter did.
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace com.seadoggie.TFWRArchipelago
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static Plugin Instance { get; private set; }

        public bool Enabled { get; set; }
    }
}

namespace com.seadoggie.TFWRArchipelago.Service
{
    public class GameService
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Load(string fileName)
        {
            World.Log("GameService.Load", fileName);
        }
    }
}

namespace com.seadoggie.TFWRArchipelago.UI
{
    public abstract class BaseGUI : UnityEngine.MonoBehaviour
    {
        public abstract bool IsMouseOverWindow();
    }

    public class ArchipelagoSettingsGUI : BaseGUI
    {
        private enum Status
        {
            None,
            Connecting,
            ConnectionFailed,
            Connected,
            Disconnected
        }

        private string _archUrl = "";

        private string _archPort = "";

        private string _archUsername = "";

        private string _archPassword = "";

        // the tests read it by reflection, like the adapter
#pragma warning disable CS0414
        private Status _state;
#pragma warning restore CS0414

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OnGUI()
        {
        }

        public override bool IsMouseOverWindow()
        {
            return false;
        }

        private void SaveChanges()
        {
            World.Use("ArchipelagoSettingsGUI.SaveChanges");
            _state = Status.Connecting;
            World.Log("SaveChanges", _archUrl, _archPort, _archUsername, _archPassword);
        }
    }
}
